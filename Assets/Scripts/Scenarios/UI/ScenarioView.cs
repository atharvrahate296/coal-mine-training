using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CoalMineVR.Scenarios.Environments;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// Shows a scenario in 3D. Listens to the ScenarioManagerBase events and calls its methods; it
    /// holds no scenario logic. The trainee stands at one fixed station per phase, like in Scenario 2:
    /// the panel closes, the camera glides to the next station, and the panel opens there. After an
    /// answer the panel closes for a moment, so that the trainee sees how the mine reacts.
    /// </summary>
    public sealed class ScenarioView : MonoBehaviour
    {
        private const float CloseSeconds = 0.22f;
        private const float OpenSeconds = 0.32f;
        private const float MinGlideSeconds = 0.9f;
        private const float GlideMetresPerSecond = 2.5f;
        private const float PressSeconds = 0.14f;
        private const float ResultSeconds = 1.1f;

        // The eye sits in front of and above the neck, so turning the head shifts it a little and the
        // depth layers of the panel move against each other.
        private static readonly Vector3 NeckToEye = new Vector3(0f, 0.08f, 0.10f);

        private ScenarioManagerBase manager;
        private Action exit, retry;
        private Camera cam;
        private ScenarioUiRig rig;
        private ScenarioEnvironment environment;
        private ScenarioInput input;
        private ScenarioOverlay overlay;
        private readonly List<Object> sceneAssets = new List<Object>();

        private readonly Queue<IEnumerator> steps = new Queue<IEnumerator>();
        private bool running;
        private int station;
        private Vector3 eyeFrom, eyeTo;
        private float glide = 1f, glideSeconds = MinGlideSeconds;
        private bool rigTravels;
        private int lastWidth, lastHeight;

        /// <summary>Call right after adding the manager, before its Start loads the definition.</summary>
        /// <param name="mine">The mine around the panel. The view owns it from here on.</param>
        public void Bind(ScenarioManagerBase scenarioManager, ScenarioEnvironment mine, Action onExit, Action onRetry, bool useGyro, float lookSensitivity)
        {
            manager = scenarioManager;
            environment = mine;
            exit = onExit;
            retry = onRetry;

            SetUpCamera();
            BuildRig();
            overlay = new ScenarioOverlay(transform, onExit, () => input.Recenter());
            input = new ScenarioInput(cam, overlay.Contains, useGyro, lookSensitivity);
            input.Selected += OnSelected;

            manager.DefinitionLoaded += OnDefinitionLoaded;
            manager.LoadFailed += OnLoadFailed;
            manager.PhaseStarted += OnPhaseStarted;
            manager.CheckShown += OnCheckShown;
            manager.FeedbackShown += OnFeedbackShown;
            manager.Finished += OnFinished;
        }

        private void BuildRig()
        {
            rig = new ScenarioUiRig(transform, false, false);
            rig.SetOpen(0f);
            lastWidth = 0;
            FitScreen();
            eyeFrom = eyeTo = environment.Station(0);
            rig.PlaceAt(eyeTo, 0f);
        }

        private void OnDestroy()
        {
            StopAllCoroutines();
            if (manager != null)
            {
                manager.DefinitionLoaded -= OnDefinitionLoaded;
                manager.LoadFailed -= OnLoadFailed;
                manager.PhaseStarted -= OnPhaseStarted;
                manager.CheckShown -= OnCheckShown;
                manager.FeedbackShown -= OnFeedbackShown;
                manager.Finished -= OnFinished;
            }
            if (input != null) input.Dispose();
            if (overlay != null) overlay.Dispose();
            if (rig != null) rig.Dispose();
            if (environment != null) environment.Dispose();
            foreach (Object asset in sceneAssets) ScenarioUiKit.Release(asset);
            sceneAssets.Clear();
        }

        public void ShowToast(string message, float seconds)
        {
            overlay.ShowToast(message, seconds);
        }

        // ------------------------------------------------------------------
        //  Camera
        // ------------------------------------------------------------------
        private void SetUpCamera()
        {
            cam = Camera.main; // the bootstrap makes sure there is one
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = ScenarioUiRig.FieldOfView;

            // The environment sets the haze and ambient light in every frame.
            foreach (GameObject item in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Light light in item.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional) light.enabled = false;
            CmvrCaveKit.ApplyUndergroundReflections(sceneAssets, new Color(0.40f, 0.36f, 0.30f), new Color(0.03f, 0.03f, 0.035f), 0.8f);
        }

        private void FitScreen()
        {
            if (Screen.width == lastWidth && Screen.height == lastHeight) return;
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            rig.SetAspect((float)lastWidth / Mathf.Max(1, lastHeight));
        }

        private void Update()
        {
            if (rig == null) return;
            float deltaTime = Time.unscaledDeltaTime;
            FitScreen();
            input.Tick(deltaTime, !running && rig.Open >= 1f);
            rig.Tick(deltaTime);
            overlay.Tick();
        }

        private void LateUpdate()
        {
            if (rig == null) return;
            float deltaTime = Time.unscaledDeltaTime;
            glide = Mathf.Min(1f, glide + deltaTime / glideSeconds);
            Vector3 body = Vector3.Lerp(eyeFrom, eyeTo, Mathf.SmoothStep(0f, 1f, glide));
            Quaternion look = Quaternion.Euler(input.Pitch, input.Yaw, 0f);
            cam.transform.SetPositionAndRotation(body + look * NeckToEye - NeckToEye, look);

            if (rigTravels) rig.PlaceAt(body, 0f); // hidden, but its lights light the way
            environment.Tick(deltaTime, cam);
            environment.ApplyAtmosphere(cam);
        }

        // ------------------------------------------------------------------
        //  Manager events
        // ------------------------------------------------------------------
        private void OnDefinitionLoaded(ScenarioDefinition definition)
        {
            Enqueue(ShowScreen(0, ScenarioStory.Intro, () => rig.ShowIntro(definition)));
        }

        private void OnLoadFailed(string error)
        {
            Enqueue(ShowScreen(0, null, () => rig.ShowLoadError(error)));
        }

        private void OnPhaseStarted(ScenarioPhase phase, int index)
        {
            Enqueue(ShowScreen(index + 1, phase.id, () => rig.ShowInstruction(manager.Definition, index)));
        }

        private void OnCheckShown(ScenarioCheck check)
        {
            int index = manager.PhaseIndex;
            Enqueue(ShowScreen(index + 1, null, () => rig.ShowQuestion(manager.Definition, index, check, manager.OptionsInDisplayOrder(check))));
        }

        private void OnFeedbackShown(ScenarioAnswerFeedback feedback)
        {
            int index = manager.PhaseIndex;
            Enqueue(ShowAnswerResult(feedback));
            Enqueue(ShowReaction(feedback));
            Enqueue(ShowScreen(index + 1, null, () => rig.ShowFeedback(manager.Definition, index, feedback)));
        }

        private void OnFinished(ScenarioReport report)
        {
            Enqueue(ShowScreen(manager.Definition.phases.Count + 1, ScenarioStory.Results, () => rig.ShowResults(manager.Definition, report)));
        }

        // ------------------------------------------------------------------
        //  Buttons
        // ------------------------------------------------------------------
        private void OnSelected(ScenarioButton3D button)
        {
            if (!running) Enqueue(Press(button));
        }

        private IEnumerator Press(ScenarioButton3D button)
        {
            button.SetState(ScenarioButtonState.Pressed);
            yield return Wait(PressSeconds);

            switch (button.Action)
            {
                case ScenarioAction.Start: manager.BeginScenario(); break;
                case ScenarioAction.Continue: manager.Continue(); break;
                case ScenarioAction.Answer: manager.AnswerCheck(manager.CurrentCheck.id, button.Value); break;
                case ScenarioAction.Retry: retry(); break;
                case ScenarioAction.Menu: exit(); break;
                case ScenarioAction.Quality:
                    Enqueue(SwitchQuality());
                    Enqueue(ShowScreen(0, ScenarioStory.Intro, () => rig.ShowIntro(manager.Definition)));
                    break;
            }

            // Nothing followed, for example because the menu scene is missing: allow another try.
            if (steps.Count == 0) button.SetState(ScenarioButtonState.Idle);
        }

        // ------------------------------------------------------------------
        //  Steps, played one after the other. Selecting is off while they play.
        // ------------------------------------------------------------------
        private void Enqueue(IEnumerator step)
        {
            steps.Enqueue(step);
            if (running) return;
            running = true;
            StartCoroutine(PlaySteps());
        }

        private IEnumerator PlaySteps()
        {
            while (steps.Count > 0) yield return steps.Dequeue();
            running = false;
        }

        /// <param name="phaseToEnter">Phase whose start the mine shows now, or null to leave the mine as it is.</param>
        private IEnumerator ShowScreen(int targetStation, string phaseToEnter, Action build)
        {
            if (rig.Open > 0f) yield return Fade(1f, 0f, CloseSeconds);
            float wait = phaseToEnter != null ? environment.EnterPhase(phaseToEnter) : 0f;

            if (targetStation != station)
            {
                station = targetStation;
                eyeFrom = eyeTo;
                eyeTo = environment.Station(station);
                glideSeconds = Mathf.Max(MinGlideSeconds, (eyeTo - eyeFrom).magnitude / GlideMetresPerSecond);
                glide = 0f;
                rigTravels = true;
                input.Recenter();
                wait = Mathf.Max(wait, glideSeconds * 0.9f); // the panel opens while the camera comes to rest
            }
            yield return Wait(wait);

            rigTravels = false;
            rig.PlaceAt(eyeTo, 0f);
            build();
            input.SetTargets(rig.Panel.Buttons);
            yield return Fade(0f, 1f, OpenSeconds);
            Physics.SyncTransforms(); // the button colliders moved with the panel
        }

        private IEnumerator ShowAnswerResult(ScenarioAnswerFeedback feedback)
        {
            IReadOnlyList<ScenarioButton3D> buttons = rig.Panel.Buttons;
            for (int i = 0; i < buttons.Count; i++)
            {
                bool chosen = buttons[i].Value == feedback.chosenOptionId;
                buttons[i].SetState(!chosen ? ScenarioButtonState.Disabled
                                  : feedback.correct ? ScenarioButtonState.Correct
                                  : feedback.criticalError ? ScenarioButtonState.Critical
                                  : ScenarioButtonState.Incorrect);
            }
            yield return Wait(ResultSeconds);
        }

        // The panel makes room for the mine. Afterwards the feedback screen explains the correct action.
        private IEnumerator ShowReaction(ScenarioAnswerFeedback feedback)
        {
            yield return Fade(1f, 0f, CloseSeconds);
            input.Recenter();
            yield return Wait(environment.React(feedback.correct, feedback.criticalError));
        }

        // Only offered before the drill starts. The mine and the panel are built again; the session goes on.
        private IEnumerator SwitchQuality()
        {
            yield return Fade(1f, 0f, CloseSeconds);
            ScenarioQuality.Level = ScenarioQuality.IsLow ? DetailLevel.High : DetailLevel.Low;
            rig.Dispose();
            environment.Dispose();
            environment = ScenarioEnvironment.Create(manager.DefinitionId, transform);
            BuildRig();
            input.SetTargets(rig.Panel.Buttons);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                rig.SetOpen(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, time / seconds)));
                yield return null;
            }
            rig.SetOpen(to);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime) yield return null;
        }
    }
}

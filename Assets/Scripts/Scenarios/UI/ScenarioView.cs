using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// Shows a scenario in 3D. Listens to the ScenarioManagerBase events and calls its methods; it
    /// holds no scenario logic. The trainee stands at one fixed station per phase, like in Scenario 2:
    /// the panel closes, the camera glides to the next station, and the panel opens there.
    /// </summary>
    public sealed class ScenarioView : MonoBehaviour
    {
        private const float CloseSeconds = 0.22f;
        private const float OpenSeconds = 0.32f;
        private const float GlideSeconds = 0.9f;
        private const float PressSeconds = 0.14f;
        private const float ResultSeconds = 1.1f;
        private const float StationSpacing = 3f;

        // The eye sits in front of and above the neck, so turning the head shifts it a little and the
        // depth layers of the panel move against each other.
        private static readonly Vector3 NeckToEye = new Vector3(0f, 0.08f, 0.10f);

        private ScenarioManagerBase manager;
        private Action exit, retry;
        private Camera cam;
        private ScenarioUiRig rig;
        private ScenarioInput input;
        private ScenarioOverlay overlay;
        private readonly List<Object> sceneAssets = new List<Object>();

        private readonly Queue<IEnumerator> steps = new Queue<IEnumerator>();
        private bool running;
        private int station;
        private Vector3 eyeFrom, eyeTo;
        private float yawFrom, yawTo, glide = 1f;
        private int lastWidth, lastHeight;

        /// <summary>Call right after adding the manager, before its Start loads the definition.</summary>
        public void Bind(ScenarioManagerBase scenarioManager, Action onExit, Action onRetry, bool useGyro, float lookSensitivity)
        {
            manager = scenarioManager;
            exit = onExit;
            retry = onRetry;

            SetUpCamera();
            rig = new ScenarioUiRig(transform);
            rig.SetOpen(0f);
            overlay = new ScenarioOverlay(transform, onExit, () => input.Recenter());
            input = new ScenarioInput(cam, overlay.Contains, useGyro, lookSensitivity);
            input.Selected += OnSelected;
            FitScreen();

            StationPose(0, out eyeTo, out yawTo);
            eyeFrom = eyeTo;
            yawFrom = yawTo;
            rig.PlaceAt(eyeTo, yawTo);

            manager.DefinitionLoaded += OnDefinitionLoaded;
            manager.LoadFailed += OnLoadFailed;
            manager.PhaseStarted += OnPhaseStarted;
            manager.CheckShown += OnCheckShown;
            manager.FeedbackShown += OnFeedbackShown;
            manager.Finished += OnFinished;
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
            foreach (Object asset in sceneAssets) ScenarioUiKit.Release(asset);
            sceneAssets.Clear();
        }

        public void ShowToast(string message, float seconds)
        {
            overlay.ShowToast(message, seconds);
        }

        // ------------------------------------------------------------------
        //  Stations and camera
        // ------------------------------------------------------------------
        /// <summary>
        /// Station 0 is the intro, 1 to n the phases, n + 1 the results. A straight row for now; M4 can
        /// move them to suit each environment.
        /// </summary>
        private static void StationPose(int index, out Vector3 eye, out float yaw)
        {
            eye = new Vector3(0f, ScenarioUiRig.EyeHeight, index * StationSpacing);
            yaw = 0f;
        }

        private void SetUpCamera()
        {
            cam = Camera.main; // the bootstrap makes sure there is one
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = ScenarioUiRig.Background;
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = ScenarioUiRig.FieldOfView;

            // Same underground light as Scenario 2.
            foreach (GameObject item in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Light light in item.GetComponentsInChildren<Light>(true))
                    if (light.type == LightType.Directional) light.enabled = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.15f, 0.17f);
            RenderSettings.ambientEquatorColor = new Color(0.115f, 0.12f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.055f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ScenarioUiRig.Background;
            RenderSettings.fogDensity = 0.06f;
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
            glide = Mathf.Min(1f, glide + Time.unscaledDeltaTime / GlideSeconds);
            float eased = Mathf.SmoothStep(0f, 1f, glide);
            Quaternion body = Quaternion.Euler(0f, Mathf.LerpAngle(yawFrom, yawTo, eased), 0f);
            Quaternion look = Quaternion.Euler(input.Pitch, input.Yaw, 0f);
            Vector3 eye = Vector3.Lerp(eyeFrom, eyeTo, eased) + body * (look * NeckToEye - NeckToEye);
            cam.transform.SetPositionAndRotation(eye, body * look);
        }

        // ------------------------------------------------------------------
        //  Manager events
        // ------------------------------------------------------------------
        private void OnDefinitionLoaded(ScenarioDefinition definition)
        {
            Enqueue(ShowScreen(0, () => rig.ShowIntro(definition)));
        }

        private void OnLoadFailed(string error)
        {
            Enqueue(ShowScreen(0, () => rig.ShowLoadError(error)));
        }

        private void OnPhaseStarted(ScenarioPhase phase, int index)
        {
            Enqueue(ShowScreen(index + 1, () => rig.ShowInstruction(manager.Definition, index)));
        }

        private void OnCheckShown(ScenarioCheck check)
        {
            int index = manager.PhaseIndex;
            Enqueue(ShowScreen(index + 1, () => rig.ShowQuestion(manager.Definition, index, check, manager.OptionsInDisplayOrder(check))));
        }

        private void OnFeedbackShown(ScenarioAnswerFeedback feedback)
        {
            int index = manager.PhaseIndex;
            Enqueue(ShowAnswerResult(feedback));
            Enqueue(ShowScreen(index + 1, () => rig.ShowFeedback(manager.Definition, index, feedback)));
        }

        private void OnFinished(ScenarioReport report)
        {
            Enqueue(ShowScreen(manager.Definition.phases.Count + 1, () => rig.ShowResults(manager.Definition, report)));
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

        private IEnumerator ShowScreen(int targetStation, Action build)
        {
            if (rig.Open > 0f) yield return Fade(1f, 0f, CloseSeconds);

            if (targetStation != station)
            {
                station = targetStation;
                eyeFrom = eyeTo;
                yawFrom = yawTo;
                StationPose(station, out eyeTo, out yawTo);
                glide = 0f;
                input.Recenter();
                yield return Wait(GlideSeconds * 0.6f); // the panel opens while the camera slows down
            }

            rig.PlaceAt(eyeTo, yawTo);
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

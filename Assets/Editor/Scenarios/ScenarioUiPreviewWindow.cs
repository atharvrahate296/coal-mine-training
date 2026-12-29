using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CoalMineVR.Scenarios;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Shows every screen of the 3D scenario UI with sample answers, without Play. It uses the same
    /// ScenarioUiRig as the game, in a private preview scene, so the open scene is not changed.
    /// </summary>
    public sealed class ScenarioUiPreviewWindow : EditorWindow
    {
        private const string Tag = "[ScenarioUiPreview] ";

        private enum Screen { Intro, Instruction, Question, FeedbackCorrect, FeedbackIncorrect, CriticalWarning, ResultsPass, ResultsFail }

        internal static readonly string[] ScenarioIds = { "vent_failure", "electrical_fault", "rescue_team" };
        internal static readonly string[] ShapeNames = { "Phone portrait (9:19.5)", "Phone portrait (9:16)", "Landscape (16:9)" };
        internal static readonly float[] ShapeAspects = { 9f / 19.5f, 9f / 16f, 16f / 9f };

        private PreviewRenderUtility preview;
        private ScenarioUiRig rig;
        private string error;

        private int scenario, phase, shape;
        private Screen screen = Screen.Intro;
        private ScenarioButtonState buttonState = ScenarioButtonState.Idle;
        private int attempt = 1;
        private bool turnModel = true;
        private float yaw, pitch;
        private double lastTime;

        [MenuItem("CoalMineVR/VR/Scenarios/Preview UI Screens")]
        public static void Open()
        {
            ScenarioUiPreviewWindow window = GetWindow<ScenarioUiPreviewWindow>("Scenario UI");
            window.minSize = new Vector2(420f, 640f);
            window.Show();
        }

        private void OnEnable()
        {
            lastTime = EditorApplication.timeSinceStartup;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            CleanUp();
        }

        // Unity discards unsaved materials and meshes at these moments, so build them again.
        private void OnPlayModeChanged(PlayModeStateChange change) => CleanUp();
        private void OnSceneOpened(Scene scene, OpenSceneMode mode) => CleanUp();

        private void CleanUp()
        {
            if (rig != null) rig.Dispose();
            rig = null;
            if (preview != null) preview.Cleanup();
            preview = null;
        }

        private void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - lastTime < 0.033) return;
            if (rig != null && turnModel)
            {
                rig.Tick((float)Math.Min(now - lastTime, 0.1));
                Repaint();
            }
            lastTime = now;
        }

        // ------------------------------------------------------------------
        //  Window
        // ------------------------------------------------------------------
        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            scenario = EditorGUILayout.Popup("Scenario", scenario, ScenarioIds);
            screen = (Screen)EditorGUILayout.EnumPopup("Screen", screen);
            phase = EditorGUILayout.IntSlider("Phase", phase + 1, 1, 5) - 1;
            shape = EditorGUILayout.Popup("Shape", shape, ShapeNames);
            if (screen == Screen.Question)
            {
                buttonState = (ScenarioButtonState)EditorGUILayout.EnumPopup("Second button", buttonState);
                attempt = EditorGUILayout.IntSlider(new GUIContent("Attempt", "Changes the order of the answers"), attempt, 1, 20);
            }
            bool changed = EditorGUI.EndChangeCheck();

            EditorGUILayout.BeginHorizontal();
            turnModel = GUILayout.Toggle(turnModel, "Animate", "Button");
            if (GUILayout.Button("Reset view")) yaw = pitch = 0f;
            if (GUILayout.Button("Check all text")) CheckAllText();
            EditorGUILayout.EndHorizontal();

            if (rig == null || rig.Root == null)
            {
                CleanUp();
                Create();
                changed = true;
            }
            if (changed) error = ShowSelected(rig, screen, scenario, phase);
            if (error != null)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                return;
            }

            Rect area = GUILayoutUtility.GetRect(100f, 4000f, 100f, 4000f);
            Look(area);
            if (Event.current.type == EventType.Repaint) Draw(area);
        }

        private void Create()
        {
            preview = new PreviewRenderUtility();
            foreach (Light light in preview.lights) light.enabled = false; // the rig brings its own
            preview.ambientColor = new Color(0.115f, 0.12f, 0.13f);
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = ScenarioUiRig.Background;
            preview.camera.nearClipPlane = 0.05f;
            preview.camera.farClipPlane = 60f;
            preview.camera.fieldOfView = ScenarioUiRig.FieldOfView;

            rig = new ScenarioUiRig(null, true);
            preview.AddSingleGO(rig.Root);
            rig.PlaceAt(new Vector3(0f, ScenarioUiRig.EyeHeight, 0f), 0f);
        }

        // Drag to look around, as on the phone.
        private void Look(Rect area)
        {
            Event current = Event.current;
            if (current.type != EventType.MouseDrag || !area.Contains(current.mousePosition)) return;
            yaw = Mathf.Clamp(yaw - current.delta.x * 0.15f, -110f, 110f);
            pitch = Mathf.Clamp(pitch - current.delta.y * 0.15f, -40f, 40f);
            current.Use();
            Repaint();
        }

        private void Draw(Rect area)
        {
            float aspect = ShapeAspects[shape];
            float width = Mathf.Min(area.width, area.height * aspect);
            Rect frame = new Rect(area.center.x - width * 0.5f, area.center.y - width / aspect * 0.5f, width, width / aspect);
            if (frame.width < 2f || frame.height < 2f) return;

            rig.SetAspect(aspect);
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 neckToEye = new Vector3(0f, 0.08f, 0.10f);
            preview.BeginPreview(frame, GUIStyle.none);
            preview.camera.fieldOfView = ScenarioUiRig.FieldOfView;
            preview.camera.transform.SetPositionAndRotation(
                new Vector3(0f, ScenarioUiRig.EyeHeight, 0f) + look * neckToEye - neckToEye, look);
            preview.Render(true, false);
            GUI.DrawTexture(frame, preview.EndPreview(), ScaleMode.StretchToFill, false);
        }

        // ------------------------------------------------------------------
        //  Sample content
        // ------------------------------------------------------------------
        /// <summary>Returns an error message, or null.</summary>
        private string ShowSelected(ScenarioUiRig target, Screen which, int scenarioIndex, int phaseIndex)
        {
            ScenarioDefinitionLoader.LoadResult loaded = ScenarioDefinitionLoader.Load(ScenarioIds[scenarioIndex]);
            if (!loaded.Success) return "Could not load " + ScenarioIds[scenarioIndex] + ": " + string.Join(" | ", loaded.errors);
            ScenarioDefinition definition = loaded.definition;
            phaseIndex = Mathf.Clamp(phaseIndex, 0, definition.phases.Count - 1);
            if (which == Screen.CriticalWarning && !CheckOf(definition, phaseIndex).critical)
                phaseIndex = definition.phases.FindIndex(item => CheckOf(definition, definition.phases.IndexOf(item)).critical);
            ScenarioCheck check = CheckOf(definition, phaseIndex);

            switch (which)
            {
                case Screen.Intro: target.ShowIntro(definition); break;
                case Screen.Instruction: target.ShowInstruction(definition, phaseIndex); break;
                case Screen.Question:
                    target.ShowQuestion(definition, phaseIndex, check, ScenarioOptionShuffle.Order(check, definition.id + "|preview|" + attempt));
                    target.Panel.Buttons[1].SetState(buttonState);
                    break;
                case Screen.FeedbackCorrect: target.ShowFeedback(definition, phaseIndex, SampleFeedback(check, true, false)); break;
                case Screen.FeedbackIncorrect: target.ShowFeedback(definition, phaseIndex, SampleFeedback(check, false, false)); break;
                case Screen.CriticalWarning: target.ShowFeedback(definition, phaseIndex, SampleFeedback(check, false, true)); break;
                case Screen.ResultsPass: target.ShowResults(definition, SampleReport(definition, item => true)); break;
                case Screen.ResultsFail: target.ShowResults(definition, SampleReport(definition, item => !item.critical)); break;
            }
            target.Snap();
            return null;
        }

        internal static ScenarioCheck CheckOf(ScenarioDefinition definition, int phaseIndex)
        {
            return definition.checks.Find(check => check.id == definition.phases[phaseIndex].checkIds[0]);
        }

        internal static ScenarioAnswerFeedback SampleFeedback(ScenarioCheck check, bool correct, bool critical)
        {
            return new ScenarioAnswerFeedback
            {
                check = check,
                chosenOptionId = correct ? check.correctOptionId : WrongOption(check),
                correct = correct,
                criticalError = critical,
                pointsEarned = correct ? check.points : 0,
                text = correct ? check.feedbackCorrect : check.feedbackIncorrect
            };
        }

        private static string WrongOption(ScenarioCheck check)
        {
            return check.options.Find(option => option.id != check.correctOptionId).id;
        }

        internal static ScenarioReport SampleReport(ScenarioDefinition definition, Predicate<ScenarioCheck> answeredCorrectly)
        {
            ScenarioSessionState state = new ScenarioSessionState();
            state.Begin();
            foreach (ScenarioCheck check in definition.checks)
                state.RecordAnswer(check.id, answeredCorrectly(check) ? check.correctOptionId : WrongOption(check), 1f);
            state.Complete();
            return ScenarioReport.Build(definition, "preview", state, 187f);
        }

        // ------------------------------------------------------------------
        //  Text fit
        // ------------------------------------------------------------------
        private void CheckAllText()
        {
            if (rig == null) return;
            int screens = 0, problems = 0;
            float smallest = 1f, tallest = 0f;

            for (int s = 0; s < ScenarioIds.Length; s++)
            {
                foreach (Screen which in Enum.GetValues(typeof(Screen)))
                {
                    bool perPhase = which != Screen.Intro && which != Screen.ResultsPass && which != Screen.ResultsFail;
                    for (int p = 0; p < (perPhase ? 5 : 1); p++)
                    {
                        string loadError = ShowSelected(rig, which, s, p);
                        List<string> found = loadError != null ? new List<string> { loadError } : rig.Panel.FindLayoutProblems();
                        foreach (string problem in found) Debug.LogError(Tag + ScenarioIds[s] + " / " + which + " / phase " + (p + 1) + ": " + problem);
                        problems += found.Count;
                        screens++;
                        smallest = Mathf.Min(smallest, rig.Panel.TextScale);
                        tallest = Mathf.Max(tallest, rig.Panel.Height);
                    }
                }
            }

            string summary = Tag + "Checked " + screens + " screens: " + problems + " problems. Smallest text scale " + smallest.ToString("0.00") +
                             ", tallest panel " + tallest.ToString("0.00") + " m of " + ScenarioPanel3D.MaxHeight.ToString("0.00") + " m.";
            if (problems == 0) Debug.Log(summary);
            else Debug.LogError(summary);
            error = ShowSelected(rig, screen, scenario, phase);
        }
    }
}

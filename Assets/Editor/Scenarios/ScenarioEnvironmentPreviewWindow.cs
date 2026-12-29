using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CoalMineVR.Scenarios;
using CoalMineVR.Scenarios.Environments;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Shows the mine environments at every viewpoint and after every kind of answer, without Play. It
    /// uses the same ScenarioEnvironment and ScenarioUiRig as the game, in a private preview scene.
    /// </summary>
    public sealed class ScenarioEnvironmentPreviewWindow : EditorWindow
    {
        private PreviewRenderUtility preview;
        private ScenarioEnvironment environment;
        private ScenarioUiRig rig;
        private ScenarioDefinition definition;
        private string error;

        private int scenario, builtScenario, station, shape;
        private DetailLevel quality, builtQuality;
        private StoryMoment moment;
        private bool showPanel, animate = true;
        private float yaw, pitch;
        private double lastTime;

        [MenuItem("CoalMineVR/VR/Scenarios/Preview Environments")]
        public static void Open()
        {
            ScenarioEnvironmentPreviewWindow window = GetWindow<ScenarioEnvironmentPreviewWindow>("Mine Environments");
            window.minSize = new Vector2(420f, 640f);
            window.Show();
        }

        private void OnEnable()
        {
            lastTime = EditorApplication.timeSinceStartup;
            quality = ScenarioQuality.Level;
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
            if (environment != null) environment.Dispose();
            environment = null;
            if (preview != null) preview.Cleanup();
            preview = null;
        }

        private void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now - lastTime < 0.033) return;
            if (environment != null && animate)
            {
                float deltaTime = (float)Math.Min(now - lastTime, 0.1);
                PlaceCamera();
                environment.Tick(deltaTime, preview.camera);
                rig.Tick(deltaTime);
                Repaint();
            }
            lastTime = now;
        }

        // ------------------------------------------------------------------
        //  Window
        // ------------------------------------------------------------------
        private void OnGUI()
        {
            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Stop Play to use this preview.", MessageType.Info);
                return;
            }

            scenario = EditorGUILayout.Popup("Scenario", scenario, ScenarioUiPreviewWindow.ScenarioIds);
            quality = (DetailLevel)EditorGUILayout.EnumPopup(new GUIContent("Quality", "Only for this window"), quality);
            if (environment == null || environment.Root == null || builtScenario != scenario || builtQuality != quality)
            {
                CleanUp();
                Create();
                if (error == null) ShowStory();
            }
            if (error != null)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                return;
            }

            EditorGUI.BeginChangeCheck();
            station = EditorGUILayout.Popup("Viewpoint", station, StationNames());
            using (new EditorGUI.DisabledScope(!IsPhase)) moment = (StoryMoment)EditorGUILayout.EnumPopup("Answer", moment);
            shape = EditorGUILayout.Popup("Shape", shape, ScenarioUiPreviewWindow.ShapeNames);
            showPanel = EditorGUILayout.Toggle("Show the panel", showPanel);
            bool changed = EditorGUI.EndChangeCheck();

            EditorGUILayout.BeginHorizontal();
            animate = GUILayout.Toggle(animate, "Animate", "Button");
            if (GUILayout.Button("Replay")) changed = true;
            if (GUILayout.Button("Show the end state")) Settle();
            if (GUILayout.Button("Reset view")) yaw = pitch = 0f;
            EditorGUILayout.EndHorizontal();
            if (changed) ShowStory();

            Rect area = GUILayoutUtility.GetRect(100f, 4000f, 100f, 4000f);
            Look(area);
            if (Event.current.type == EventType.Repaint) Draw(area);
        }

        private bool IsPhase => station > 0 && station <= definition.phases.Count;

        private string[] StationNames()
        {
            List<string> names = new List<string> { "Intro" };
            foreach (ScenarioPhase phase in definition.phases) names.Add(names.Count + " " + phase.id);
            names.Add("Results");
            return names.ToArray();
        }

        private void Create()
        {
            builtScenario = scenario;
            builtQuality = quality;
            string id = ScenarioUiPreviewWindow.ScenarioIds[scenario];
            ScenarioDefinitionLoader.LoadResult loaded = ScenarioDefinitionLoader.Load(id);
            error = loaded.Success ? null : "Could not load " + id + ": " + string.Join(" | ", loaded.errors);
            if (error != null) return;
            definition = loaded.definition;

            preview = new PreviewRenderUtility();
            foreach (Light light in preview.lights)
            {
                light.intensity = 0f; // the environment brings its own
                light.enabled = false;
            }
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.nearClipPlane = 0.05f;
            preview.camera.farClipPlane = 60f;

            ScenarioQuality.Temporary = quality;
            try
            {
                environment = ScenarioEnvironment.Create(id, null, true);
                rig = new ScenarioUiRig(null, true, false);
            }
            finally
            {
                ScenarioQuality.Temporary = null;
            }
            preview.AddSingleGO(environment.Root);
            preview.AddSingleGO(rig.Root);
        }

        // Plays the start of the phase to its end, then the answer from there, like in the drill.
        private void ShowStory()
        {
            PlaceCamera();
            string phase = station == 0 ? ScenarioStory.Intro : IsPhase ? definition.phases[station - 1].id : ScenarioStory.Results;
            environment.EnterPhase(phase);
            bool answered = IsPhase && moment != StoryMoment.Waiting;
            if (answered)
            {
                environment.Settle(preview.camera);
                environment.React(moment == StoryMoment.Correct, moment == StoryMoment.CriticalMistake);
            }
            if (!animate) environment.Settle(preview.camera);

            if (station == 0) rig.ShowIntro(definition);
            else if (!IsPhase) rig.ShowResults(definition, ScenarioUiPreviewWindow.SampleReport(definition, check => true));
            else if (!answered) rig.ShowInstruction(definition, station - 1);
            else
                rig.ShowFeedback(definition, station - 1, ScenarioUiPreviewWindow.SampleFeedback(
                    ScenarioUiPreviewWindow.CheckOf(definition, station - 1), moment == StoryMoment.Correct, moment == StoryMoment.CriticalMistake));
            rig.Snap();
            rig.SetOpen(showPanel ? 1f : 0f);
        }

        private void Settle()
        {
            PlaceCamera();
            environment.Settle(preview.camera);
            Repaint();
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

        private void PlaceCamera()
        {
            Vector3 eye = environment.Station(station);
            rig.PlaceAt(eye, 0f);
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 neckToEye = new Vector3(0f, 0.08f, 0.10f);
            preview.camera.transform.SetPositionAndRotation(eye + look * neckToEye - neckToEye, look);
        }

        private void Draw(Rect area)
        {
            float aspect = ScenarioUiPreviewWindow.ShapeAspects[shape];
            float width = Mathf.Min(area.width, area.height * aspect);
            Rect frame = new Rect(area.center.x - width * 0.5f, area.center.y - width / aspect * 0.5f, width, width / aspect);
            if (frame.width < 2f || frame.height < 2f) return;

            rig.SetAspect(aspect);
            PlaceCamera();
            preview.BeginPreview(frame, GUIStyle.none);
            preview.camera.fieldOfView = ScenarioUiRig.FieldOfView;
            // Between BeginPreview and EndPreview the light settings belong to the preview, not to the open scene.
            environment.ApplyAtmosphere(preview.camera);
            // Not preview.Render, which replaces the ambient light with one flat color.
            bool pipeline = Unsupported.useScriptableRenderPipeline;
            Unsupported.useScriptableRenderPipeline = true;
            preview.camera.Render();
            Unsupported.useScriptableRenderPipeline = pipeline;
            GUI.DrawTexture(frame, preview.EndPreview(), ScaleMode.StretchToFill, false);
        }
    }
}

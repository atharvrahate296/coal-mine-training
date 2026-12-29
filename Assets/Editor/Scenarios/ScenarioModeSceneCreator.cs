using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CoalMineVR.Scenarios;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Creates the ScenarioMode scene and appends it to Build Settings. Safe to run again: an
    /// existing scene file is never rewritten and the other build entries keep their order.
    /// </summary>
    public static class ScenarioModeSceneCreator
    {
        private const string ScenePath = "Assets/Scenes/" + ScenarioLaunchRequest.SceneName + ".unity";
        private const string Tag = "[ScenarioModeSceneCreator] ";

        [MenuItem("CoalMineVR/VR/Scenarios/Create ScenarioMode Scene")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning(Tag + "Stop Play mode first.");
                return;
            }

            if (File.Exists(ScenePath)) Debug.Log(Tag + "Scene already exists, left unchanged: " + ScenePath);
            else if (!CreateScene()) return;

            AddToBuildSettings();
        }

        private static bool CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log(Tag + "Cancelled. Nothing was created.");
                return false;
            }

            string previousScene = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Same camera values as Scenario 2.
            GameObject cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0f, 1.68f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.02f, 0.025f, 0.03f);
            camera.nearClipPlane = 0.05f;
            camera.fieldOfView = 68f;
            cameraObject.AddComponent<AudioListener>();

            new GameObject("ScenarioMode").AddComponent<ScenarioModeBootstrap>();

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (saved) Debug.Log(Tag + "Created " + ScenePath);
            else Debug.LogError(Tag + "Could not save " + ScenePath);

            if (!string.IsNullOrEmpty(previousScene)) EditorSceneManager.OpenScene(previousScene);
            return saved;
        }

        private static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = scenes.FindIndex(item => string.Equals(item.path, ScenePath, StringComparison.OrdinalIgnoreCase));

            if (index >= 0 && scenes[index].enabled)
            {
                Debug.Log(Tag + "Already in Build Settings at index " + index + ".");
                return;
            }

            if (index >= 0) scenes[index].enabled = true;
            else
            {
                index = scenes.Count;
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log(Tag + "In Build Settings at index " + index + ". The other scenes were not moved.");
        }
    }
}

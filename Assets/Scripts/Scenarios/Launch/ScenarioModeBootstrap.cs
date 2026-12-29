using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using CoalMineVR.Scenarios.ElectricalFault;
using CoalMineVR.Scenarios.Environments;
using CoalMineVR.Scenarios.RescueTeam;
using CoalMineVR.Scenarios.UI;
using CoalMineVR.Scenarios.VentilationFailure;

namespace CoalMineVR.Scenarios
{
    /// <summary>
    /// The only component in the ScenarioMode scene. Reads ScenarioLaunchRequest, adds the matching
    /// manager, mine environment and view, and handles leaving the scene.
    /// </summary>
    public class ScenarioModeBootstrap : MonoBehaviour
    {
        [Tooltip("Used when the scene is opened directly, without a choice from the main menu.")]
        [SerializeField] private string defaultScenarioId = VentilationFailureManager.ScenarioId;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("Controls, same meaning as in Scenario 2")]
        [SerializeField] private float lookSensitivity = 0.12f;
        [Tooltip("Look around by turning the phone, added on top of drag to look.")]
        [SerializeField] private bool useGyro = true;

        private const float BackConfirmSeconds = 2f;

        private ScenarioManagerBase manager;
        private ScenarioView view;
        private float lastBackTime = -10f;
        private bool leaving;

        private void Start()
        {
            Time.timeScale = 1f;
            Application.targetFrameRate = 60; // Android runs at 30 otherwise. Same two settings as in Scenarios 1 and 2.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait; // same as the main menu and Scenario 2
            EnsureCamera();
            EnsureEventSystem();

            string id = ScenarioLaunchRequest.ScenarioId;
            if (string.IsNullOrEmpty(id)) id = defaultScenarioId;

            manager = AddManager(id);
            if (manager == null)
            {
                Debug.LogError("[ScenarioMode] Unknown scenario id: " + id);
                LoadMenu();
                return;
            }

            // The manager loads its definition in its own Start, so the view cannot miss an event.
            view = gameObject.AddComponent<ScenarioView>();
            view.Bind(manager, ScenarioEnvironment.Create(id, transform), RequestExit, Retry, useGyro, lookSensitivity);
        }

        private void Update()
        {
            // Android BACK arrives as Escape.
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) RequestExit();
        }

        /// <summary>Returns to the main menu. An unfinished drill needs a second press within 2 s.</summary>
        public void RequestExit()
        {
            if (leaving || manager == null) return;

            if (!manager.IsOver && Time.unscaledTime - lastBackTime >= BackConfirmSeconds)
            {
                lastBackTime = Time.unscaledTime;
                view.ShowToast("Press MENU or BACK again to leave this drill", BackConfirmSeconds);
                return;
            }

            LoadMenu();
        }

        /// <summary>Starts a new attempt at the same drill by loading the scene again. Only offered once a drill is over.</summary>
        private void Retry()
        {
            if (leaving) return;
            if (!Application.CanStreamedLevelBeLoaded(ScenarioLaunchRequest.SceneName))
            {
                view.ShowToast("Scene '" + ScenarioLaunchRequest.SceneName + "' is not in Build Profiles.", 3f);
                return;
            }

            leaving = true;
            ScenarioLaunchRequest.Set(manager.DefinitionId);
            SceneManager.LoadScene(ScenarioLaunchRequest.SceneName);
        }

        private void LoadMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError("[ScenarioMode] Scene '" + mainMenuSceneName + "' is not in Build Profiles.");
                if (view != null) view.ShowToast("Scene '" + mainMenuSceneName + "' is not in Build Profiles.", 3f);
                return;
            }

            leaving = true;
            if (manager != null) manager.Abandon("Exited via MENU/BACK before completing the drill.");
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private ScenarioManagerBase AddManager(string scenarioId)
        {
            switch (scenarioId)
            {
                case VentilationFailureManager.ScenarioId: return gameObject.AddComponent<VentilationFailureManager>();
                case ElectricalFaultManager.ScenarioId: return gameObject.AddComponent<ElectricalFaultManager>();
                case RescueTeamManager.ScenarioId: return gameObject.AddComponent<RescueTeamManager>();
                default: return null;
            }
        }

        private static void EnsureCamera()
        {
            if (Camera.main != null) return;
            GameObject go = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            go.AddComponent<AudioListener>();
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            GameObject go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }
    }
}

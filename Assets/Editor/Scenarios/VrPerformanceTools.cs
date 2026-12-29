using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Two helpers for the performance check: a menu for the quality level, and a watcher that counts what
    /// is left in memory each time the main menu opens during Play. The watcher only reads and logs.
    /// </summary>
    [InitializeOnLoad]
    public static class VrPerformanceTools
    {
        private const string LowMenu = "CoalMineVR/VR/Quality/Low", HighMenu = "CoalMineVR/VR/Quality/High";
        private const string WatchMenu = "CoalMineVR/VR/Watch for Leaks in Play";
        private const string WatchKey = "CMVR_WatchLeaks";
        private const string MainMenuScene = "MainMenu";
        private const double SettleSeconds = 2.0; // objects of the old scene are gone by then
        private const int NamesShown = 12;

        private static readonly Type[] AssetTypes = { typeof(Mesh), typeof(Material), typeof(Texture2D), typeof(Cubemap), typeof(AudioClip) };

        private static Dictionary<string, int> last;
        private static int visits;
        private static double countAt = double.MaxValue;

        static VrPerformanceTools()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += OnUpdate;
        }

        // ------------------------------------------------------------------
        //  Quality
        // ------------------------------------------------------------------
        [MenuItem(LowMenu)]
        private static void UseLow() => Choose(DetailLevel.Low);

        [MenuItem(HighMenu)]
        private static void UseHigh() => Choose(DetailLevel.High);

        [MenuItem(LowMenu, true)]
        private static bool CheckLow()
        {
            Menu.SetChecked(LowMenu, ScenarioQuality.IsLow);
            return true;
        }

        [MenuItem(HighMenu, true)]
        private static bool CheckHigh()
        {
            Menu.SetChecked(HighMenu, !ScenarioQuality.IsLow);
            return true;
        }

        private static void Choose(DetailLevel level)
        {
            ScenarioQuality.Level = level;
            Debug.Log("[VR Quality] " + level + " is used the next time a scenario opens on this computer. A phone keeps its own choice.");
        }

        // ------------------------------------------------------------------
        //  Leak watcher
        // ------------------------------------------------------------------
        [MenuItem(WatchMenu)]
        private static void ToggleWatch()
        {
            bool on = !SessionState.GetBool(WatchKey, false);
            SessionState.SetBool(WatchKey, on);
            Debug.Log("[Leak Watch] " + (on ? "On. Press Play in the MainMenu scene, then open and leave the same scenario three times."
                                            : "Off."));
        }

        [MenuItem(WatchMenu, true)]
        private static bool CheckWatch()
        {
            Menu.SetChecked(WatchMenu, SessionState.GetBool(WatchKey, false));
            return true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode && change != PlayModeStateChange.EnteredEditMode) return;
            last = null;
            visits = 0;
            countAt = double.MaxValue;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool count = Application.isPlaying && scene.name == MainMenuScene && SessionState.GetBool(WatchKey, false);
            countAt = count ? EditorApplication.timeSinceStartup + SettleSeconds : double.MaxValue;
        }

        private static void OnUpdate()
        {
            if (EditorApplication.timeSinceStartup < countAt) return;
            countAt = double.MaxValue;
            if (Application.isPlaying) Report();
        }

        private static void Report()
        {
            Dictionary<string, int> now = Count(out string totals);
            visits++;
            string line = "[Leak Watch] Main menu, visit " + visits + ": " + totals + ".";
            if (last == null)
            {
                Debug.Log(line);
            }
            else
            {
                List<string> more = new List<string>();
                int extra = 0;
                foreach (KeyValuePair<string, int> item in now)
                {
                    last.TryGetValue(item.Key, out int before);
                    if (item.Value <= before) continue;
                    extra += item.Value - before;
                    if (more.Count < NamesShown) more.Add(item.Key + " +" + (item.Value - before));
                }
                if (extra == 0) Debug.Log(line + " Nothing more than last time.");
                else if (visits == 2) Debug.Log(line + " " + extra + " more than at the start; things made once are normal here: " + string.Join(", ", more));
                else Debug.LogWarning(line + " " + extra + " MORE than last time: " + string.Join(", ", more));
            }
            last = now;
        }

        /// <summary>Counts by type and name of everything made in code, and of all objects in the scenes.</summary>
        private static Dictionary<string, int> Count(out string totals)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            List<string> parts = new List<string>();
            foreach (Type type in AssetTypes) parts.Add(Add(counts, type) + " " + type.Name);
            parts.Add(Add(counts, typeof(GameObject)) + " GameObject");
            totals = string.Join(", ", parts);
            return counts;
        }

        private static int Add(Dictionary<string, int> counts, Type type)
        {
            int total = 0;
            foreach (Object item in Resources.FindObjectsOfTypeAll(type))
            {
                // Project files stay loaded, and the Editor keeps hidden objects of its own.
                if (EditorUtility.IsPersistent(item) || (item.hideFlags & HideFlags.DontSave) != 0) continue;
                string key = type.Name + " " + item.name;
                counts.TryGetValue(key, out int count);
                counts[key] = count + 1;
                total++;
            }
            return total;
        }
    }
}

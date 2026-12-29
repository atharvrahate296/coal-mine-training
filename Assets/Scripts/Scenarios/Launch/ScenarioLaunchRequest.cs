using UnityEngine;

namespace CoalMineVR.Scenarios
{
    /// <summary>Carries the chosen scenario id from the main menu to the ScenarioMode scene.</summary>
    public static class ScenarioLaunchRequest
    {
        public const string SceneName = "ScenarioMode";

        /// <summary>Null when ScenarioMode was opened directly, for example in the Editor.</summary>
        public static string ScenarioId { get; private set; }

        public static void Set(string scenarioId)
        {
            ScenarioId = scenarioId;
        }

        // Keeps an old request from surviving into the next Play when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            ScenarioId = null;
        }
    }
}

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>What the trainee has done in the current phase.</summary>
    public enum StoryMoment { Waiting, Correct, Incorrect, CriticalMistake }

    public enum RouteStatus { Clear, Caution, Closed }

    /// <summary>Where the rescue team is. Used by the rescue scenario only.</summary>
    public enum TeamStep { AtBase, AtGate, PastDamage, AtCasualty, Assessing, CasualtyLoaded, CarryingOut, BackAtBase }

    /// <summary>What a mine environment shows. The environments ease towards it.</summary>
    public struct EnvironmentState
    {
        public RouteStatus route;
        /// <summary>0 is clear air, 1 is the thickest haze.</summary>
        public float haze;

        // Ventilation
        public bool fanRunning, escapeRouteLit, alarmRaised;
        // Electrical
        public bool supplyOn, sparking, locked, electricianAtCable;
        // Rescue
        public TeamStep team;

        /// <summary>Red alarm lamps, only after a critical mistake.</summary>
        public bool Alarm => route == RouteStatus.Closed;
    }

    /// <summary>
    /// The visible story of each scenario: phase and answer in, state of the mine out. No Unity objects,
    /// so the self-test can check every case.
    ///
    /// A correct answer changes the mine at once. A wrong one holds the change back, and a critical
    /// mistake adds the alarm, thicker haze and a closed route. When the trainee moves on, the next phase
    /// starts from the corrected situation, because its question assumes it.
    ///
    /// It shows no readings, times or distances. The staging is a draft: [confirm with guide].
    /// </summary>
    public static class ScenarioStory
    {
        public const string Intro = "intro";
        public const string Results = "results";

        private const float AlarmHaze = 1f;

        /// <param name="phaseId">Phase id from the scenario data, or Intro or Results.</param>
        public static EnvironmentState For(string scenarioId, string phaseId, StoryMoment moment)
        {
            bool correct = moment == StoryMoment.Correct;
            EnvironmentState state;
            switch (scenarioId)
            {
                case "vent_failure": state = Ventilation(phaseId, correct); break;
                case "electrical_fault": state = Electrical(phaseId, correct); break;
                case "rescue_team": state = Rescue(phaseId, correct); break;
                default: return default;
            }

            if (moment == StoryMoment.CriticalMistake)
            {
                state.route = RouteStatus.Closed;
                state.haze = AlarmHaze;
                // Without a lock the supply can come back. That is the danger this question is about.
                if (scenarioId == "electrical_fault") state.supplyOn = state.sparking = true;
            }
            return state;
        }

        private static EnvironmentState Ventilation(string phaseId, bool correct)
        {
            EnvironmentState state = new EnvironmentState { route = RouteStatus.Caution };
            switch (phaseId)
            {
                case "detect":
                    state.haze = 0.25f;
                    break;
                case "assess":
                    state.haze = 0.45f;
                    state.escapeRouteLit = correct;
                    break;
                case "respond":
                    state.haze = 0.55f;
                    state.escapeRouteLit = true;
                    state.alarmRaised = correct;
                    break;
                case "restore":
                    state.haze = correct ? 0.12f : 0.60f;
                    state.escapeRouteLit = state.alarmRaised = !correct;
                    state.fanRunning = correct;
                    // The route stays on caution: re-entry waits until the area is confirmed safe.
                    break;
                default: // intro, debrief, results
                    state.route = RouteStatus.Clear;
                    state.fanRunning = true;
                    break;
            }
            return state;
        }

        private static EnvironmentState Electrical(string phaseId, bool correct)
        {
            EnvironmentState state = new EnvironmentState { route = RouteStatus.Caution };
            switch (phaseId)
            {
                case "detect":
                    state.haze = 0.20f;
                    state.supplyOn = state.sparking = true;
                    break;
                case "isolate":
                    state.haze = correct ? 0.12f : 0.25f;
                    state.supplyOn = state.sparking = !correct;
                    break;
                case "secure":
                    state.haze = 0.10f;
                    state.locked = correct;
                    break;
                case "repair":
                    state.locked = true;
                    state.electricianAtCable = correct;
                    break;
                case "debrief":
                case Results:
                    state.locked = state.electricianAtCable = true;
                    break;
                default: // intro: normal work, before the fault
                    state.route = RouteStatus.Clear;
                    state.supplyOn = true;
                    break;
            }
            return state;
        }

        private static EnvironmentState Rescue(string phaseId, bool correct)
        {
            EnvironmentState state = new EnvironmentState { route = RouteStatus.Caution };
            switch (phaseId)
            {
                case "mobilise":
                    state.haze = 0.12f;
                    state.team = correct ? TeamStep.AtGate : TeamStep.AtBase;
                    break;
                case "approach":
                    state.haze = 0.30f;
                    state.route = correct ? RouteStatus.Clear : RouteStatus.Caution;
                    state.team = correct ? TeamStep.PastDamage : TeamStep.AtGate;
                    break;
                case "locate":
                    state.haze = 0.30f;
                    state.route = RouteStatus.Clear;
                    state.team = correct ? TeamStep.Assessing : TeamStep.AtCasualty;
                    break;
                case "evacuate":
                    state.haze = 0.25f;
                    state.route = correct ? RouteStatus.Clear : RouteStatus.Caution;
                    state.team = correct ? TeamStep.CarryingOut : TeamStep.CasualtyLoaded;
                    break;
                case "debrief":
                case Results:
                    state.haze = 0.08f;
                    state.route = RouteStatus.Clear;
                    state.team = TeamStep.BackAtBase;
                    break;
                default: // intro
                    state.haze = 0.08f;
                    state.team = TeamStep.AtBase;
                    break;
            }
            return state;
        }
    }
}

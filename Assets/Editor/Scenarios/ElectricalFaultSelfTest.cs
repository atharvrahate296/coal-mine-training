using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CoalMineVR.Scenarios;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Menu-driven self-test for the Electrical Fault and Trapped Cable scenario. Validates the
    /// JSON against the shared loader and runs two scoring simulations. No Unity Test Framework
    /// dependency.
    /// </summary>
    public static class ElectricalFaultSelfTest
    {
        private const string ScenarioId = "electrical_fault";

        [MenuItem("CoalMineVR/VR/Scenarios/Run Electrical Self-Test")]
        public static void Run()
        {
            int pass = 0;
            int total = 0;

            ScenarioDefinitionLoader.LoadResult result = ScenarioDefinitionLoader.Load(ScenarioId);

            // 1. Loads and passes validation.
            Assert(ref pass, ref total, "Scenario loads and passes validation",
                result.Success,
                result.Success ? "" : string.Join(" | ", result.errors.ToArray()));

            if (!result.Success)
            {
                Debug.Log($"[ElectricalFaultSelfTest] Total: {pass}/{total} passed (aborted - scenario did not load).");
                return;
            }

            ScenarioDefinition def = result.definition;

            // 2. Exactly 5 phases.
            Assert(ref pass, ref total, "Exactly 5 phases",
                def.phases != null && def.phases.Count == 5,
                "phases=" + (def.phases != null ? def.phases.Count.ToString() : "null"));

            // 3. At least 2 critical checks.
            int criticalCount = 0;
            if (def.checks != null)
            {
                foreach (ScenarioCheck check in def.checks)
                    if (check != null && check.critical) criticalCount++;
            }
            Assert(ref pass, ref total, "At least 2 critical checks",
                criticalCount >= 2, "criticalCount=" + criticalCount);

            // 4. Every check's correctOptionId matches one of its options.
            bool allCorrectIdsValid = true;
            string offending = "";
            if (def.checks != null)
            {
                foreach (ScenarioCheck check in def.checks)
                {
                    if (check == null) continue;
                    bool found = false;
                    if (check.options != null)
                    {
                        foreach (ScenarioCheckOption option in check.options)
                            if (option != null && option.id == check.correctOptionId) found = true;
                    }
                    if (!found)
                    {
                        allCorrectIdsValid = false;
                        offending = check.id + " -> " + check.correctOptionId;
                        break;
                    }
                }
            }
            Assert(ref pass, ref total, "Every correctOptionId exists in its options",
                allCorrectIdsValid, offending);

            // 5. All-correct simulation passes.
            Dictionary<string, string> allCorrect = BuildAllCorrect(def);
            ScenarioScoring.Outcome correctOutcome = ScenarioScoring.Score(def, allCorrect);
            Assert(ref pass, ref total, "Scoring: all correct => pass",
                correctOutcome.passed && !correctOutcome.hasCriticalError,
                "passed=" + correctOutcome.passed + " critical=" + correctOutcome.hasCriticalError);

            // 6. One critical wrong => fail even with every other answer correct (high score).
            Dictionary<string, string> oneCriticalWrong = BuildAllCorrect(def);
            string flippedCheck = FlipFirstCritical(def, oneCriticalWrong);
            ScenarioScoring.Outcome criticalOutcome = ScenarioScoring.Score(def, oneCriticalWrong);
            Assert(ref pass, ref total, "Scoring: one critical wrong => fail (high score)",
                !string.IsNullOrEmpty(flippedCheck) && !criticalOutcome.passed && criticalOutcome.hasCriticalError,
                "flipped=" + flippedCheck + " passed=" + criticalOutcome.passed +
                " pct=" + criticalOutcome.percentage.ToString("0.00"));

            Debug.Log($"[ElectricalFaultSelfTest] Total: {pass}/{total} passed.");
        }

        private static Dictionary<string, string> BuildAllCorrect(ScenarioDefinition def)
        {
            Dictionary<string, string> answers = new Dictionary<string, string>();
            if (def.checks == null) return answers;
            foreach (ScenarioCheck check in def.checks)
                if (check != null) answers[check.id] = check.correctOptionId;
            return answers;
        }

        /// <summary>Changes the first critical check's answer to a wrong option; returns its id.</summary>
        private static string FlipFirstCritical(ScenarioDefinition def, Dictionary<string, string> answers)
        {
            if (def.checks == null) return "";
            foreach (ScenarioCheck check in def.checks)
            {
                if (check == null || !check.critical || check.options == null) continue;
                foreach (ScenarioCheckOption option in check.options)
                {
                    if (option != null && option.id != check.correctOptionId)
                    {
                        answers[check.id] = option.id;
                        return check.id;
                    }
                }
            }
            return "";
        }

        private static void Assert(ref int pass, ref int total, string name, bool condition, string detail)
        {
            total++;
            if (condition) pass++;
            string line = (condition ? "PASS" : "FAIL") + " - " + name;
            if (!condition && !string.IsNullOrEmpty(detail)) line += " (" + detail + ")";
            Debug.Log("[ElectricalFaultSelfTest] " + line);
        }
    }
}

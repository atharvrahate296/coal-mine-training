using System.Collections.Generic;
using UnityEngine;

namespace CoalMineVR.Scenarios
{
    public static class ScenarioScoring
    {
        public struct Outcome
        {
            public int totalPoints;
            public int earnedPoints;
            public float percentage;
            public bool hasCriticalError;
            public bool passed;
        }

        /// <summary>Pure function: no side effects, no Unity lifecycle, so it can be unit tested directly.</summary>
        public static Outcome Score(ScenarioDefinition definition, IDictionary<string, string> answersByCheckId)
        {
            Outcome outcome = new Outcome();
            if (definition == null || definition.checks == null) return outcome;

            foreach (ScenarioCheck check in definition.checks)
            {
                if (check == null) continue;
                outcome.totalPoints += Mathf.Max(0, check.points);

                string chosenOptionId = null;
                bool answered = answersByCheckId != null && answersByCheckId.TryGetValue(check.id, out chosenOptionId);
                bool correct = answered && chosenOptionId == check.correctOptionId;

                if (correct)
                    outcome.earnedPoints += Mathf.Max(0, check.points);
                else if (check.critical)
                    outcome.hasCriticalError = true;
            }

            outcome.percentage = outcome.totalPoints > 0 ? (float)outcome.earnedPoints / outcome.totalPoints : 0f;
            outcome.passed = outcome.percentage >= definition.passMark && !outcome.hasCriticalError;
            return outcome;
        }
    }
}

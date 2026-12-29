using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoalMineVR.Scenarios
{
    [Serializable]
    public class ScenarioCheckResult
    {
        public string checkId;
        public string chosenOptionId;
        public bool correct;
        public int pointsEarned;
    }

    [Serializable]
    public class ScenarioReport
    {
        public string scenarioId;
        public string traineeId;
        public float durationSeconds;
        public List<ScenarioCheckResult> checkResults = new List<ScenarioCheckResult>();
        public bool passed;

        // Weighted result, copied from the same ScenarioScoring.Score call that sets "passed", so
        // every place that shows or sends a score agrees with the pass / fail decision.
        public int earnedPoints;
        public int totalPoints;
        public float percentage; // 0 to 1
        public float passMark;   // 0 to 1

        public List<string> criticalCheckIds = new List<string>();

        public static ScenarioReport Build(ScenarioDefinition definition, string traineeId,
                                            ScenarioSessionState state, float durationSeconds)
        {
            ScenarioReport report = new ScenarioReport
            {
                scenarioId = definition != null ? definition.id : string.Empty,
                traineeId = traineeId ?? string.Empty,
                durationSeconds = Mathf.Max(0f, durationSeconds)
            };

            if (definition == null || definition.checks == null || state == null) return report;

            Dictionary<string, string> answers = state.AnswersByCheckId();

            foreach (ScenarioCheck check in definition.checks)
            {
                if (check == null) continue;

                string chosenOptionId;
                bool answered = answers.TryGetValue(check.id, out chosenOptionId);
                bool correct = answered && chosenOptionId == check.correctOptionId;
                int pointsEarned = correct ? Mathf.Max(0, check.points) : 0;

                report.checkResults.Add(new ScenarioCheckResult
                {
                    checkId = check.id,
                    chosenOptionId = answered ? chosenOptionId : string.Empty,
                    correct = correct,
                    pointsEarned = pointsEarned
                });

                if (check.critical && !correct)
                    report.criticalCheckIds.Add(check.id);
            }

            ScenarioScoring.Outcome outcome = ScenarioScoring.Score(definition, answers);
            report.passed = outcome.passed;
            report.earnedPoints = outcome.earnedPoints;
            report.totalPoints = outcome.totalPoints;
            report.percentage = outcome.percentage;
            report.passMark = definition.passMark;
            return report;
        }
    }
}

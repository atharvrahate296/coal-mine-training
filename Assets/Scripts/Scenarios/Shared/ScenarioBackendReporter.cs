using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CoalMineVR.Scenarios
{
    /// <summary>
    /// Thin wrapper over BackendSync for the shared scenario layer. Null-checks Instance,
    /// falls back to EnsureInstance, logs failures, and never throws. Mode is always "VR".
    /// </summary>
    public static class ScenarioBackendReporter
    {
        private const string Mode = "VR";

        public static void ReportStart(string scenarioId, string scenarioTitle)
        {
            try
            {
                BackendSync sync = BackendSync.Instance;
                if (sync == null) sync = BackendSync.EnsureInstance();
                if (sync == null) return;

                sync.EnsureActiveSession(scenarioId, Mode, scenarioTitle);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioBackendReporter] ReportStart failed: " + ex.Message);
            }
        }

        public static void ReportEvent(string phase, string type, string title, string detail = "",
                                        string severity = "info", int points = 0)
        {
            try
            {
                BackendSync sync = BackendSync.Instance;
                if (sync == null) return;

                sync.LogEvent(phase, type, title, detail, severity, points);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioBackendReporter] ReportEvent failed: " + ex.Message);
            }
        }

        /// <summary>Everything BackendSync.EndSession needs for one finished scenario.</summary>
        public class Completion
        {
            public int earnedPoints;
            public int totalPoints;
            public float passMark;
            public bool passed;
            public int criticalErrors;
            public string summary;
            public BackendSync.SessionCompetency[] competencies;
        }

        public static void ReportComplete(ScenarioDefinition definition, ScenarioReport report)
        {
            try
            {
                BackendSync sync = BackendSync.Instance;
                if (sync == null || definition == null || report == null) return;

                Completion c = BuildCompletion(definition, report);
                sync.EndSession(c.earnedPoints, c.totalPoints, report.durationSeconds, c.passMark, c.passed,
                    c.competencies, c.summary, c.criticalErrors);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioBackendReporter] ReportComplete failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Builds the values sent to the dashboard. BackendSync computes the dashboard percentage as
        /// score / total, so both are weighted points: the percentage shown is then the same one that
        /// decides pass or fail. Pure function, so the self-test can check it without a session.
        /// </summary>
        public static Completion BuildCompletion(ScenarioDefinition definition, ScenarioReport report)
        {
            List<BackendSync.SessionCompetency> competencies = new List<BackendSync.SessionCompetency>();
            StringBuilder missedCritical = new StringBuilder();
            int correctCount = 0;

            foreach (ScenarioCheckResult result in report.checkResults)
            {
                ScenarioCheck check = definition.checks.Find(item => item != null && item.id == result.checkId);
                if (check == null) continue;

                if (result.correct) correctCount++;
                else if (check.critical)
                    missedCritical.Append(missedCritical.Length > 0 ? ", " : "").Append(PhaseTitleFor(definition, check));

                competencies.Add(new BackendSync.SessionCompetency
                {
                    code = "C" + (competencies.Count + 1),
                    title = check.prompt,
                    correct = result.correct,
                    points = result.pointsEarned,
                    maxPoints = Mathf.Max(0, check.points),
                    note = NoteFor(check, result)
                });
            }

            string summary = definition.title + ": " + (report.passed ? "PASS" : "FAIL") + ". " +
                report.earnedPoints + " of " + report.totalPoints + " points (" + Percent(report.percentage) +
                "), pass mark " + Percent(report.passMark) + ". " +
                correctCount + " of " + competencies.Count + " checks correct. " +
                (missedCritical.Length > 0 ? "Critical mistakes in: " + missedCritical + "." : "No critical mistakes.");
            if (!definition.reviewed) summary += " Draft content - pending safety review.";

            return new Completion
            {
                earnedPoints = report.earnedPoints,
                totalPoints = report.totalPoints,
                passMark = report.passMark,
                passed = report.passed,
                criticalErrors = report.criticalCheckIds.Count,
                summary = summary,
                competencies = competencies.ToArray()
            };
        }

        private static string NoteFor(ScenarioCheck check, ScenarioCheckResult result)
        {
            if (result.correct) return check.feedbackCorrect;
            string prefix = check.critical ? "CRITICAL. " : "";
            if (string.IsNullOrEmpty(result.chosenOptionId)) return prefix + "Not answered.";

            ScenarioCheckOption chosen = check.options.Find(item => item != null && item.id == result.chosenOptionId);
            return prefix + "Answered: \"" + (chosen != null ? chosen.text : result.chosenOptionId) + "\". " +
                   check.feedbackIncorrect;
        }

        private static string PhaseTitleFor(ScenarioDefinition definition, ScenarioCheck check)
        {
            foreach (ScenarioPhase phase in definition.phases)
            {
                if (phase != null && phase.checkIds != null && phase.checkIds.Contains(check.id)) return phase.title;
            }
            return check.id;
        }

        // One decimal place, so that 74.6% is never shown as a failed 75%.
        private static string Percent(float value)
        {
            return (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Abandons the open session, but only if it belongs to this scenario.</summary>
        public static void ReportAbandon(string scenarioId, string reason)
        {
            try
            {
                BackendSync sync = BackendSync.Instance;
                if (sync == null || sync.ActiveScenario != scenarioId) return;

                sync.AbandonSession(reason);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioBackendReporter] ReportAbandon failed: " + ex.Message);
            }
        }
    }
}

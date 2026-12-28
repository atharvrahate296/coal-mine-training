using System;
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

        public static void ReportComplete(ScenarioReport report, int totalQuestions)
        {
            try
            {
                BackendSync sync = BackendSync.Instance;
                if (sync == null || report == null) return;

                int earnedPoints = 0;
                foreach (ScenarioCheckResult result in report.checkResults)
                    earnedPoints += result.pointsEarned;

                sync.EndSession(earnedPoints, totalQuestions, report.durationSeconds, 0f, report.passed,
                    new BackendSync.SessionCompetency[0], "VR scenario completed.", report.criticalCheckIds.Count);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioBackendReporter] ReportComplete failed: " + ex.Message);
            }
        }

        public static void ReportAbandon(string reason)
        {
            try
            {
                BackendSync sync = BackendSync.Instance;
                if (sync == null) return;

                sync.AbandonSession(reason);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioBackendReporter] ReportAbandon failed: " + ex.Message);
            }
        }
    }
}

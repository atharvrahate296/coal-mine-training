using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using CoalMineVR.Scenarios;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Lightweight, no-dependency self-test for the shared scenario layer. Not a Unity Test
    /// Framework suite on purpose: this must run from a menu item with no extra packages.
    /// </summary>
    public static class ScenarioSharedSelfTest
    {
        private class TestResult
        {
            public string name;
            public bool passed;
            public string message;
        }

        [MenuItem("CoalMineVR/VR/Scenarios/Run Shared Self-Test")]
        public static void Run()
        {
            List<TestResult> results = new List<TestResult>();

            RunTest(results, "Loader rejects duplicate check ids", Test_Loader_RejectsDuplicateCheckIds);
            RunTest(results, "Loader rejects unknown correctOptionId", Test_Loader_RejectsUnknownCorrectOptionId);
            RunTest(results, "Loader rejects fewer than 2 options", Test_Loader_RejectsTooFewOptions);
            RunTest(results, "Loader accepts a valid definition", Test_Loader_AcceptsValidDefinition);

            RunTest(results, "Scoring: all correct passes", Test_Scoring_AllCorrectPasses);
            RunTest(results, "Scoring: critical wrong fails", Test_Scoring_CriticalWrongFails);
            RunTest(results, "Scoring: just below passMark fails", Test_Scoring_JustBelowPassMarkFails);
            RunTest(results, "Scoring: exactly at passMark with zero critical passes", Test_Scoring_ExactlyAtPassMarkPasses);

            RunTest(results, "Timer: expiry", Test_Timer_Expiry);
            RunTest(results, "Timer: pause and resume", Test_Timer_PauseResume);

            RunTest(results, "State machine rejects answer before start", Test_State_RejectsAnswerBeforeStart);
            RunTest(results, "State machine rejects double complete", Test_State_RejectsDoubleComplete);

            RunTest(results, "Report lists all critical ids", Test_Report_ListsAllCriticalIds);

            RunTest(results, "Storage round trip", Test_Storage_RoundTrip);
            RunTest(results, "Storage corrupt-file recovery", Test_Storage_CorruptFileRecovery);

            int passCount = 0;
            foreach (TestResult result in results)
            {
                if (result.passed) passCount++;
                string line = (result.passed ? "PASS" : "FAIL") + " - " + result.name;
                if (!result.passed && !string.IsNullOrEmpty(result.message)) line += " (" + result.message + ")";
                Debug.Log("[ScenarioSharedSelfTest] " + line);
            }

            Debug.Log($"[ScenarioSharedSelfTest] Total: {passCount}/{results.Count} passed.");
        }

        private static void RunTest(List<TestResult> results, string name, Func<string> test)
        {
            TestResult result = new TestResult { name = name };
            try
            {
                string failureMessage = test();
                result.passed = string.IsNullOrEmpty(failureMessage);
                result.message = failureMessage;
            }
            catch (Exception ex)
            {
                result.passed = false;
                result.message = "Exception: " + ex.Message;
            }
            results.Add(result);
        }

        // ------------------------------------------------------------------
        //  Fixtures
        // ------------------------------------------------------------------
        private static ScenarioCheck MakeCheck(string id, bool critical, int points, string correctOptionId)
        {
            return new ScenarioCheck
            {
                id = id,
                prompt = "Prompt for " + id,
                options = new List<ScenarioCheckOption>
                {
                    new ScenarioCheckOption { id = "a", text = "Option A" },
                    new ScenarioCheckOption { id = "b", text = "Option B" }
                },
                correctOptionId = correctOptionId,
                points = points,
                critical = critical
            };
        }

        private static ScenarioDefinition MakeValidDefinition()
        {
            return new ScenarioDefinition
            {
                id = "selftest",
                title = "Self Test Scenario",
                version = 1,
                passMark = 0.75f,
                reviewed = false,
                checks = new List<ScenarioCheck>
                {
                    MakeCheck("c1", true, 2, "a"),
                    MakeCheck("c2", false, 1, "a"),
                    MakeCheck("c3", false, 1, "b")
                }
            };
        }

        // ------------------------------------------------------------------
        //  Loader
        // ------------------------------------------------------------------
        private static string Test_Loader_RejectsDuplicateCheckIds()
        {
            ScenarioDefinition def = MakeValidDefinition();
            def.checks.Add(MakeCheck("c1", false, 1, "a"));

            List<string> errors = ScenarioDefinitionLoader.Validate(def);
            bool found = errors.Exists(e => e.Contains("Duplicate check id"));
            return found ? null : "expected a duplicate-id error, got: " + string.Join(" | ", errors);
        }

        private static string Test_Loader_RejectsUnknownCorrectOptionId()
        {
            ScenarioDefinition def = MakeValidDefinition();
            def.checks[0].correctOptionId = "z";

            List<string> errors = ScenarioDefinitionLoader.Validate(def);
            bool found = errors.Exists(e => e.Contains("unknown correctOptionId"));
            return found ? null : "expected an unknown-correctOptionId error, got: " + string.Join(" | ", errors);
        }

        private static string Test_Loader_RejectsTooFewOptions()
        {
            ScenarioDefinition def = MakeValidDefinition();
            def.checks[0].options = new List<ScenarioCheckOption> { new ScenarioCheckOption { id = "a", text = "Only one" } };
            def.checks[0].correctOptionId = "a";

            List<string> errors = ScenarioDefinitionLoader.Validate(def);
            bool found = errors.Exists(e => e.Contains("needs at least 2 options"));
            return found ? null : "expected a too-few-options error, got: " + string.Join(" | ", errors);
        }

        private static string Test_Loader_AcceptsValidDefinition()
        {
            ScenarioDefinition def = MakeValidDefinition();
            List<string> errors = ScenarioDefinitionLoader.Validate(def);
            return errors.Count == 0 ? null : "expected no errors, got: " + string.Join(" | ", errors);
        }

        // ------------------------------------------------------------------
        //  Scoring
        // ------------------------------------------------------------------
        private static string Test_Scoring_AllCorrectPasses()
        {
            ScenarioDefinition def = MakeValidDefinition();
            Dictionary<string, string> answers = new Dictionary<string, string> { { "c1", "a" }, { "c2", "a" }, { "c3", "b" } };

            ScenarioScoring.Outcome outcome = ScenarioScoring.Score(def, answers);
            return outcome.passed && !outcome.hasCriticalError ? null : "expected pass, got passed=" + outcome.passed;
        }

        private static string Test_Scoring_CriticalWrongFails()
        {
            ScenarioDefinition def = MakeValidDefinition();
            // c1 is critical; answer it wrong but get everything else right.
            Dictionary<string, string> answers = new Dictionary<string, string> { { "c1", "b" }, { "c2", "a" }, { "c3", "b" } };

            ScenarioScoring.Outcome outcome = ScenarioScoring.Score(def, answers);
            return (!outcome.passed && outcome.hasCriticalError) ? null : "expected fail due to critical error, got passed=" + outcome.passed;
        }

        private static string Test_Scoring_JustBelowPassMarkFails()
        {
            ScenarioDefinition def = MakeValidDefinition(); // passMark 0.75, total points 4
            // Earn 2/4 = 0.5, below 0.75. No critical error (c1 correct).
            Dictionary<string, string> answers = new Dictionary<string, string> { { "c1", "a" }, { "c2", "b" }, { "c3", "a" } };

            ScenarioScoring.Outcome outcome = ScenarioScoring.Score(def, answers);
            return !outcome.passed ? null : "expected fail below passMark, got percentage=" + outcome.percentage;
        }

        private static string Test_Scoring_ExactlyAtPassMarkPasses()
        {
            ScenarioDefinition def = MakeValidDefinition();
            def.passMark = 0.75f; // total points 4; 3/4 = 0.75 exactly
            Dictionary<string, string> answers = new Dictionary<string, string> { { "c1", "a" }, { "c2", "a" }, { "c3", "a" } };

            ScenarioScoring.Outcome outcome = ScenarioScoring.Score(def, answers);
            bool atExactly075 = Mathf.Approximately(outcome.percentage, 0.75f);
            return (atExactly075 && outcome.passed && !outcome.hasCriticalError)
                ? null
                : "expected exact pass at passMark, got percentage=" + outcome.percentage + " passed=" + outcome.passed;
        }

        // ------------------------------------------------------------------
        //  Timer
        // ------------------------------------------------------------------
        private static string Test_Timer_Expiry()
        {
            ScenarioTimer timer = new ScenarioTimer();
            timer.Start(0f, 10f);

            if (timer.IsExpired(9f)) return "expected not expired at t=9";
            if (!timer.IsExpired(10f)) return "expected expired at t=10";
            if (!timer.IsExpired(15f)) return "expected expired at t=15";
            return null;
        }

        private static string Test_Timer_PauseResume()
        {
            ScenarioTimer timer = new ScenarioTimer();
            timer.Start(0f, 10f);

            timer.Pause(4f);               // elapsed frozen at 4
            if (!Mathf.Approximately(timer.Elapsed(100f), 4f))
                return "expected elapsed to stay at 4 while paused, got " + timer.Elapsed(100f);

            timer.Resume(9f);              // 5 seconds pass unseen between pause and resume
            if (!Mathf.Approximately(timer.Elapsed(9f), 4f))
                return "expected elapsed still 4 right after resume, got " + timer.Elapsed(9f);

            if (!Mathf.Approximately(timer.Elapsed(11f), 6f))
                return "expected elapsed 6 two seconds after resume, got " + timer.Elapsed(11f);

            return null;
        }

        // ------------------------------------------------------------------
        //  State machine
        // ------------------------------------------------------------------
        private static string Test_State_RejectsAnswerBeforeStart()
        {
            ScenarioSessionState state = new ScenarioSessionState();
            bool recorded = state.RecordAnswer("c1", "a", 1f);
            return (!recorded && state.Answers.Count == 0) ? null : "expected RecordAnswer to be rejected before Begin()";
        }

        private static string Test_State_RejectsDoubleComplete()
        {
            ScenarioSessionState state = new ScenarioSessionState();
            state.Begin();
            if (!state.Complete()) return "expected first Complete() to succeed";
            if (state.Complete()) return "expected second Complete() to be rejected";
            return state.State == ScenarioState.Completed ? null : "expected state to remain Completed";
        }

        // ------------------------------------------------------------------
        //  Report
        // ------------------------------------------------------------------
        private static string Test_Report_ListsAllCriticalIds()
        {
            ScenarioDefinition def = MakeValidDefinition();
            def.checks.Add(MakeCheck("c4", true, 1, "a")); // second critical check

            ScenarioSessionState state = new ScenarioSessionState();
            state.Begin();
            state.RecordAnswer("c1", "b", 1f); // critical, wrong
            state.RecordAnswer("c2", "a", 2f); // correct
            state.RecordAnswer("c3", "b", 3f); // correct
            state.RecordAnswer("c4", "b", 4f); // critical, wrong
            state.Complete();

            ScenarioReport report = ScenarioReport.Build(def, "trainee-1", state, 10f);

            bool hasC1 = report.criticalCheckIds.Contains("c1");
            bool hasC4 = report.criticalCheckIds.Contains("c4");
            bool onlyTwo = report.criticalCheckIds.Count == 2;

            return (hasC1 && hasC4 && onlyTwo)
                ? null
                : "expected criticalCheckIds = [c1, c4], got: " + string.Join(", ", report.criticalCheckIds);
        }

        // ------------------------------------------------------------------
        //  Storage
        // ------------------------------------------------------------------
        private static string Test_Storage_RoundTrip()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScenarioSelfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                ScenarioReport report = new ScenarioReport { scenarioId = "selftest", traineeId = "trainee-1", durationSeconds = 5f, passed = true };
                ScenarioStorage.SaveReport(tempDir, report);

                ScenarioHistoryFile history = ScenarioStorage.LoadHistory(tempDir);
                if (history.reports.Count != 1) return "expected 1 history entry, got " + history.reports.Count;
                if (history.reports[0].scenarioId != "selftest") return "expected round-tripped scenarioId 'selftest'";

                string logPath = Path.Combine(tempDir, ScenarioStorage.LogFileName);
                if (!File.Exists(logPath)) return "expected scenario_log.jsonl to exist";

                return null;
            }
            finally
            {
                CleanUpDirectory(tempDir);
            }
        }

        private static string Test_Storage_CorruptFileRecovery()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScenarioSelfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tempDir);
                string historyPath = Path.Combine(tempDir, ScenarioStorage.HistoryFileName);
                File.WriteAllText(historyPath, "{ this is not valid json");

                ScenarioReport report = new ScenarioReport { scenarioId = "selftest", traineeId = "trainee-1", durationSeconds = 1f, passed = false };
                ScenarioStorage.SaveReport(tempDir, report);

                string corruptPath = historyPath + ".corrupt";
                if (!File.Exists(corruptPath)) return "expected corrupt history file to be renamed to .corrupt";

                ScenarioHistoryFile history = ScenarioStorage.LoadHistory(tempDir);
                if (history.reports.Count != 1) return "expected recovery to start a fresh history with 1 entry, got " + history.reports.Count;

                return null;
            }
            finally
            {
                CleanUpDirectory(tempDir);
            }
        }

        private static void CleanUpDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ScenarioSharedSelfTest] Could not clean up temp folder: " + ex.Message);
            }
        }
    }
}

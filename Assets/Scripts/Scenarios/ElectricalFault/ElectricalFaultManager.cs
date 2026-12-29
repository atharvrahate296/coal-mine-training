using System.Collections.Generic;
using UnityEngine;
using CoalMineVR.Scenarios;

namespace CoalMineVR.Scenarios.ElectricalFault
{
    /// <summary>
    /// Drives the Electrical Fault and Trapped Cable training scenario on top of the shared
    /// scenario layer (Assets/Scripts/Scenarios/Shared). It owns no scenario logic of its own:
    /// loading, validation, scoring, timing, the state machine, report building, local storage
    /// and backend reporting all come from the shared types.
    ///
    /// PRESENTATION IS A PLACEHOLDER. The OnGUI block below exists only so the flow can be
    /// exercised without the real VR rig; a trainer will replace it with the VR UI later.
    /// This manager polls no input device (no UnityEngine.Input, no FindObjectOfType).
    /// </summary>
    public class ElectricalFaultManager : MonoBehaviour
    {
        public const string ScenarioId = "electrical_fault";
        public const string SessionCode = "S04_ELECTRICAL";

        // Optional inspector override. When left empty the trainee id is read from the same
        // PlayerPrefs key BackendSync uses, so this manager does not depend on BackendSync.
        [SerializeField] private string traineeId = "";

        private const string PrefTraineeId = "CMVR_TraineeId";
        private const string DefaultTraineeId = "EMP-1042";

        private string ResolveTraineeId()
        {
            return !string.IsNullOrEmpty(traineeId)
                ? traineeId
                : PlayerPrefs.GetString(PrefTraineeId, DefaultTraineeId);
        }

        private ScenarioDefinition definition;
        private ScenarioSessionState sessionState;
        private readonly ScenarioTimer timer = new ScenarioTimer();

        private int phaseIndex;
        private int criticalErrors;
        private int earnedScore;
        private bool finished;
        private string loadError;

        private float Now => Time.unscaledTime;

        // ------------------------------------------------------------------
        //  Lifecycle
        // ------------------------------------------------------------------
        private void Start()
        {
            ScenarioDefinitionLoader.LoadResult result = ScenarioDefinitionLoader.Load(ScenarioId);
            if (!result.Success)
            {
                loadError = string.Join(" | ", result.errors.ToArray());
                Debug.LogWarning("[ElectricalFault] Could not load scenario: " + loadError);
                return;
            }

            definition = result.definition;
            sessionState = new ScenarioSessionState();
            sessionState.Begin();

            phaseIndex = 0;
            criticalErrors = 0;
            earnedScore = 0;
            finished = false;

            timer.Start(Now, -1f);

            ScenarioBackendReporter.ReportStart(SessionCode, definition.title);
        }

        private void OnApplicationQuit()
        {
            AbandonIfRunning("The app closed before the electrical fault scenario finished.");
        }

        private void OnDestroy()
        {
            AbandonIfRunning("The electrical fault scenario was interrupted.");
        }

        private void AbandonIfRunning(string reason)
        {
            if (sessionState == null || finished) return;
            if (sessionState.State != ScenarioState.InProgress) return;

            sessionState.Abandon();
            timer.Stop();
            finished = true;
            ScenarioBackendReporter.ReportAbandon(reason);
        }

        // ------------------------------------------------------------------
        //  Flow
        // ------------------------------------------------------------------
        private ScenarioPhase CurrentPhase =>
            (definition != null && phaseIndex >= 0 && phaseIndex < definition.phases.Count)
                ? definition.phases[phaseIndex]
                : null;

        private ScenarioCheck FindCheck(string checkId)
        {
            if (definition == null || definition.checks == null) return null;
            foreach (ScenarioCheck check in definition.checks)
            {
                if (check != null && check.id == checkId) return check;
            }
            return null;
        }

        /// <summary>
        /// Records the trainee's answer to a check, scores it against the shared definition,
        /// logs a backend event, then advances the phase. Public so the real VR UI (or the
        /// placeholder below) can call it.
        /// </summary>
        public void AnswerCheck(string checkId, string chosenOptionId)
        {
            if (finished || sessionState == null) return;
            if (sessionState.State != ScenarioState.InProgress) return;

            ScenarioCheck check = FindCheck(checkId);
            if (check == null) return;

            float at = timer.Elapsed(Now);
            sessionState.RecordAnswer(checkId, chosenOptionId, at);

            bool correct = chosenOptionId == check.correctOptionId;
            int points = Mathf.Max(0, check.points);

            if (correct)
            {
                earnedScore += points;
            }
            else if (check.critical)
            {
                criticalErrors++;
            }

            string severity = correct ? "info" : (check.critical ? "critical" : "warn");
            string title = correct ? "Check passed" : "Check failed";
            string detail = correct ? check.feedbackCorrect : check.feedbackIncorrect;
            int reportedPoints = correct ? points : 0;

            ScenarioBackendReporter.ReportEvent(
                CurrentPhase != null ? CurrentPhase.id : check.id,
                "check_answered",
                title,
                detail,
                severity,
                reportedPoints);

            AdvancePhase();
        }

        private void AdvancePhase()
        {
            phaseIndex++;
            if (definition != null && phaseIndex >= definition.phases.Count)
                Finish();
        }

        private void Finish()
        {
            if (finished || sessionState == null) return;

            sessionState.Complete();
            float duration = timer.Elapsed(Now);
            timer.Stop();
            finished = true;

            ScenarioReport report = ScenarioReport.Build(definition, ResolveTraineeId(), sessionState, duration);

            // Persist locally first so a backend/network failure never loses the record.
            ScenarioStorage.SaveReport(Application.persistentDataPath, report);

            int totalChecks = definition.checks != null ? definition.checks.Count : 0;
            ScenarioBackendReporter.ReportComplete(report, totalChecks);

            Debug.Log($"[ElectricalFault] Finished: score={earnedScore} criticalErrors={criticalErrors} passed={report.passed}");
        }

        // ------------------------------------------------------------------
        //  Placeholder presentation (trainer replaces with real VR UI)
        // ------------------------------------------------------------------
        private void OnGUI()
        {
            const int pad = 16;
            GUILayout.BeginArea(new Rect(pad, pad, 560, 640), GUI.skin.box);

            GUILayout.Label("PLACEHOLDER UI - Electrical Fault and Trapped Cable");

            if (!string.IsNullOrEmpty(loadError))
            {
                GUILayout.Label("Load error: " + loadError);
                GUILayout.EndArea();
                return;
            }

            if (definition == null)
            {
                GUILayout.Label("Loading...");
                GUILayout.EndArea();
                return;
            }

            if (finished)
            {
                GUILayout.Label("Scenario finished.");
                GUILayout.Label("Score (points earned): " + earnedScore);
                GUILayout.Label("Critical errors: " + criticalErrors);
                GUILayout.EndArea();
                return;
            }

            ScenarioPhase phase = CurrentPhase;
            if (phase == null)
            {
                GUILayout.Label("No active phase.");
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label("Phase: " + phase.title);
            GUILayout.Label(phase.instruction);
            GUILayout.Space(8);

            if (phase.checkIds != null)
            {
                foreach (string checkId in phase.checkIds)
                {
                    ScenarioCheck check = FindCheck(checkId);
                    if (check == null) continue;

                    GUILayout.Label(check.prompt);
                    if (check.options != null)
                    {
                        foreach (ScenarioCheckOption option in check.options)
                        {
                            if (option == null) continue;
                            if (GUILayout.Button(option.text))
                                AnswerCheck(check.id, option.id);
                        }
                    }
                    GUILayout.Space(8);
                }
            }

            GUILayout.EndArea();
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoalMineVR.Scenarios
{
    public enum ScenarioStage
    {
        Loading,
        LoadFailed,
        Intro,        // definition loaded, waiting for BeginScenario()
        Instruction,  // phase text on screen, waiting for Continue()
        Question,     // CurrentCheck on screen, waiting for AnswerCheck()
        Feedback,     // LastFeedback on screen, waiting for Continue()
        Finished,
        Abandoned
    }

    /// <summary>Result of one submitted answer, for a view to display.</summary>
    public class ScenarioAnswerFeedback
    {
        public ScenarioCheck check;
        public string chosenOptionId;
        public bool correct;
        public bool criticalError;
        public int pointsEarned;
        public string text;
    }

    /// <summary>
    /// Shared flow of the data-driven VR scenarios. Contains no presentation: a view listens to the
    /// events and calls BeginScenario(), AnswerCheck() and Continue(). Subscribe right after
    /// AddComponent; the definition loads in Start(), so no event is missed.
    ///
    /// Order: Intro, then for each phase Instruction, then Question and Feedback for each of its
    /// checks, then Finished.
    /// </summary>
    [DisallowMultipleComponent]
    public abstract class ScenarioManagerBase : MonoBehaviour
    {
        // Optional inspector override. When left empty the trainee id is read from the same
        // PlayerPrefs key BackendSync uses.
        [SerializeField] private string traineeId = "";

        private const string PrefTraineeId = "CMVR_TraineeId";
        private const string DefaultTraineeId = "EMP-1042";
        private const string PrefAttemptPrefix = "CMVR_ScenarioAttempt_";

        private readonly ScenarioTimer timer = new ScenarioTimer();
        private ScenarioSessionState sessionState;
        private int checkIndex;
        private string attemptKey = "";

        /// <summary>Name of the JSON file in Resources/Scenarios.</summary>
        public abstract string DefinitionId { get; }

        /// <summary>Scenario code used by BackendSync and the dashboard.</summary>
        public abstract string BackendCode { get; }

        /// <summary>Used in messages, for example "ventilation scenario".</summary>
        protected abstract string SpokenName { get; }

        public event Action<ScenarioDefinition> DefinitionLoaded;
        public event Action<string> LoadFailed;
        public event Action<ScenarioPhase, int> PhaseStarted;
        public event Action<ScenarioCheck> CheckShown;
        public event Action<ScenarioCheck, string> AnswerSubmitted;
        public event Action<ScenarioAnswerFeedback> FeedbackShown;
        public event Action<ScenarioReport> Finished;
        public event Action<string> Abandoned;

        public ScenarioStage Stage { get; private set; } = ScenarioStage.Loading;
        public ScenarioDefinition Definition { get; private set; }
        public string LoadError { get; private set; }
        public int PhaseIndex { get; private set; }
        public ScenarioCheck CurrentCheck { get; private set; }
        public ScenarioAnswerFeedback LastFeedback { get; private set; }
        public ScenarioReport Report { get; private set; }

        /// <summary>Counts the attempts begun at this scenario on this device, from 1. 0 before BeginScenario().</summary>
        public int AttemptNumber { get; private set; }

        public ScenarioPhase CurrentPhase =>
            (Definition != null && PhaseIndex >= 0 && PhaseIndex < Definition.phases.Count)
                ? Definition.phases[PhaseIndex]
                : null;

        /// <summary>True once leaving the scenario no longer loses an unfinished attempt.</summary>
        public bool IsOver =>
            Stage == ScenarioStage.Finished || Stage == ScenarioStage.Abandoned || Stage == ScenarioStage.LoadFailed;

        private float Now => Time.unscaledTime;

        // ------------------------------------------------------------------
        //  Lifecycle
        // ------------------------------------------------------------------
        private void Start()
        {
            ScenarioDefinitionLoader.LoadResult result = ScenarioDefinitionLoader.Load(DefinitionId);
            if (!result.Success)
            {
                LoadError = string.Join(" | ", result.errors.ToArray());
                Debug.LogWarning("[" + GetType().Name + "] Could not load scenario: " + LoadError);
                ScenarioBackendReporter.ReportAbandon(BackendCode, "The " + SpokenName + " could not be loaded.");
                Stage = ScenarioStage.LoadFailed;
                LoadFailed?.Invoke(LoadError);
                return;
            }

            Definition = result.definition;
            sessionState = new ScenarioSessionState();
            ScenarioBackendReporter.ReportStart(BackendCode, Definition.title);

            Stage = ScenarioStage.Intro;
            DefinitionLoaded?.Invoke(Definition);
        }

        private void OnApplicationQuit()
        {
            Abandon("The app closed before the " + SpokenName + " finished.");
        }

        private void OnDestroy()
        {
            Abandon("The " + SpokenName + " was interrupted.");
        }

        /// <summary>Ends an unfinished attempt. Does nothing once the scenario is over.</summary>
        public void Abandon(string reason)
        {
            if (IsOver) return;

            if (sessionState != null) sessionState.Abandon();
            timer.Stop();
            Stage = ScenarioStage.Abandoned;
            ScenarioBackendReporter.ReportAbandon(BackendCode, reason);
            Abandoned?.Invoke(reason);
        }

        // ------------------------------------------------------------------
        //  Flow
        // ------------------------------------------------------------------
        /// <summary>Leaves the intro, starts the clock and opens the first phase.</summary>
        public void BeginScenario()
        {
            if (Stage != ScenarioStage.Intro) return;

            AttemptNumber = PlayerPrefs.GetInt(PrefAttemptPrefix + DefinitionId, 0) + 1;
            PlayerPrefs.SetInt(PrefAttemptPrefix + DefinitionId, AttemptNumber);
            attemptKey = DefinitionId + "|" + ResolveTraineeId() + "|" + AttemptNumber;

            sessionState.Begin();
            timer.Start(Now, -1f);
            StartPhase(0);
        }

        /// <summary>
        /// Answers in the order a view must show them. Fixed for the whole attempt, different in the
        /// next one. Submit the option id, never the position.
        /// </summary>
        public List<ScenarioCheckOption> OptionsInDisplayOrder(ScenarioCheck check)
        {
            return ScenarioOptionShuffle.Order(check, attemptKey);
        }

        /// <summary>Moves on from an instruction or from feedback. Ignored in every other stage.</summary>
        public void Continue()
        {
            if (Stage == ScenarioStage.Instruction || Stage == ScenarioStage.Feedback) ShowNextCheck();
        }

        /// <summary>
        /// Records the answer to the check on screen and shows its feedback. Ignored unless that check
        /// is waiting for an answer, so a double tap or a check from another phase cannot score.
        /// </summary>
        public void AnswerCheck(string checkId, string chosenOptionId)
        {
            if (Stage != ScenarioStage.Question || CurrentCheck == null || CurrentCheck.id != checkId) return;

            ScenarioCheck check = CurrentCheck;
            if (!check.options.Exists(option => option != null && option.id == chosenOptionId)) return;
            if (!sessionState.RecordAnswer(checkId, chosenOptionId, timer.Elapsed(Now))) return;

            bool correct = chosenOptionId == check.correctOptionId;
            LastFeedback = new ScenarioAnswerFeedback
            {
                check = check,
                chosenOptionId = chosenOptionId,
                correct = correct,
                criticalError = !correct && check.critical,
                pointsEarned = correct ? Mathf.Max(0, check.points) : 0,
                text = correct ? check.feedbackCorrect : check.feedbackIncorrect
            };

            // Severity names match Scenarios 1 and 2, which the PDF report colours.
            ScenarioBackendReporter.ReportEvent(
                CurrentPhase != null ? CurrentPhase.id : check.id,
                "check_answered",
                correct ? "Check passed" : "Check failed",
                LastFeedback.text,
                correct ? "success" : (check.critical ? "critical" : "warning"),
                LastFeedback.pointsEarned);

            Stage = ScenarioStage.Feedback;
            AnswerSubmitted?.Invoke(check, chosenOptionId);
            FeedbackShown?.Invoke(LastFeedback);
        }

        private void StartPhase(int index)
        {
            PhaseIndex = index;
            checkIndex = -1;
            CurrentCheck = null;

            ScenarioPhase phase = CurrentPhase;
            if (phase == null)
            {
                Finish();
                return;
            }

            Stage = ScenarioStage.Instruction;
            PhaseStarted?.Invoke(phase, index);
        }

        private void ShowNextCheck()
        {
            List<string> ids = CurrentPhase.checkIds;
            while (ids != null && ++checkIndex < ids.Count)
            {
                string id = ids[checkIndex];
                ScenarioCheck check = Definition.checks.Find(item => item != null && item.id == id);
                if (check == null)
                {
                    Debug.LogWarning("[" + GetType().Name + "] Phase " + CurrentPhase.id + " names an unknown check: " + id);
                    continue;
                }

                CurrentCheck = check;
                Stage = ScenarioStage.Question;
                CheckShown?.Invoke(check);
                return;
            }

            StartPhase(PhaseIndex + 1);
        }

        private void Finish()
        {
            sessionState.Complete();
            float duration = timer.Elapsed(Now);
            timer.Stop();

            Report = ScenarioReport.Build(Definition, ResolveTraineeId(), sessionState, duration);

            // Persist locally first so a backend or network failure never loses the record.
            ScenarioStorage.SaveReport(Application.persistentDataPath, Report);
            ScenarioBackendReporter.ReportComplete(Definition, Report);

            Debug.Log("[" + GetType().Name + "] Finished: " + Report.earnedPoints + "/" + Report.totalPoints +
                      " points, critical errors " + Report.criticalCheckIds.Count + ", passed " + Report.passed);

            Stage = ScenarioStage.Finished;
            Finished?.Invoke(Report);
        }

        private string ResolveTraineeId()
        {
            return !string.IsNullOrEmpty(traineeId)
                ? traineeId
                : PlayerPrefs.GetString(PrefTraineeId, DefaultTraineeId);
        }
    }
}

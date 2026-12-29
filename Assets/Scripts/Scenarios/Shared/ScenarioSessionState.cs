using System;
using System.Collections.Generic;

namespace CoalMineVR.Scenarios
{
    public enum ScenarioState
    {
        NotStarted,
        InProgress,
        Completed,
        Abandoned
    }

    [Serializable]
    public class ScenarioAnswerRecord
    {
        public string checkId;
        public string optionId;
        public float timeSeconds;
    }

    public class ScenarioSessionState
    {
        public ScenarioState State { get; private set; } = ScenarioState.NotStarted;
        public List<ScenarioAnswerRecord> Answers { get; } = new List<ScenarioAnswerRecord>();

        public bool Begin()
        {
            if (State != ScenarioState.NotStarted) return false;
            State = ScenarioState.InProgress;
            return true;
        }

        /// <summary>Returns false (and records nothing) if the session is not InProgress.</summary>
        public bool RecordAnswer(string checkId, string optionId, float timeSeconds)
        {
            if (State != ScenarioState.InProgress) return false;
            Answers.Add(new ScenarioAnswerRecord { checkId = checkId, optionId = optionId, timeSeconds = timeSeconds });
            return true;
        }

        public bool Complete()
        {
            if (State != ScenarioState.InProgress) return false;
            State = ScenarioState.Completed;
            return true;
        }

        public bool Abandon()
        {
            if (State != ScenarioState.InProgress) return false;
            State = ScenarioState.Abandoned;
            return true;
        }

        public Dictionary<string, string> AnswersByCheckId()
        {
            Dictionary<string, string> dict = new Dictionary<string, string>();
            foreach (ScenarioAnswerRecord answer in Answers)
                dict[answer.checkId] = answer.optionId;
            return dict;
        }
    }
}

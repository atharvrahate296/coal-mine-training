using System;
using System.Collections.Generic;

namespace CoalMineVR.Scenarios
{
    [Serializable]
    public class ScenarioCheckOption
    {
        public string id;
        public string text;
    }

    [Serializable]
    public class ScenarioCheck
    {
        public string id;
        public string prompt;
        public List<ScenarioCheckOption> options = new List<ScenarioCheckOption>();
        public string correctOptionId;
        public int points = 1;
        public bool critical;
        public string feedbackCorrect;
        public string feedbackIncorrect;
    }
}

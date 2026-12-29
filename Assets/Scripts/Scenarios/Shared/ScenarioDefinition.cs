using System;
using System.Collections.Generic;

namespace CoalMineVR.Scenarios
{
    [Serializable]
    public class ScenarioDefinition
    {
        public string id;
        public string title;
        public int version = 1;
        public List<ScenarioPhase> phases = new List<ScenarioPhase>();
        public List<ScenarioCheck> checks = new List<ScenarioCheck>();
        public float passMark = 0.7f;
        public bool reviewed;
    }
}

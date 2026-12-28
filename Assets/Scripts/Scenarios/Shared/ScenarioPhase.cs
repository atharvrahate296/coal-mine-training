using System;
using System.Collections.Generic;

namespace CoalMineVR.Scenarios
{
    [Serializable]
    public class ScenarioPhase
    {
        public string id;
        public string title;
        public string instruction;

        // -1 means no time limit.
        public float timeLimitSeconds = -1f;

        public List<string> checkIds = new List<string>();
    }
}

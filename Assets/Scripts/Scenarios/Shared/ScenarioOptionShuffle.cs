using System.Collections.Generic;

namespace CoalMineVR.Scenarios
{
    /// <summary>
    /// Display order of the answers to one check. The same attempt key and check always give the same
    /// order on every device. Only the order changes: answers keep their ids, and scoring uses ids.
    /// </summary>
    public static class ScenarioOptionShuffle
    {
        public static List<ScenarioCheckOption> Order(ScenarioCheck check, string attemptKey)
        {
            List<ScenarioCheckOption> order = new List<ScenarioCheckOption>(check.options);
            uint state = Hash(attemptKey + "|" + check.id);

            // Fisher-Yates
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = (int)(Next(ref state) % (uint)(i + 1));
                ScenarioCheckOption swapped = order[i];
                order[i] = order[j];
                order[j] = swapped;
            }
            return order;
        }

        // FNV-1a. string.GetHashCode is not guaranteed to match between runtimes.
        private static uint Hash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in text) hash = (hash ^ c) * 16777619;
                return hash;
            }
        }

        // One 32-bit step of the splitmix generator.
        private static uint Next(ref uint state)
        {
            unchecked
            {
                state += 0x9E3779B9;
                uint z = state;
                z = (z ^ (z >> 16)) * 0x85EBCA6B;
                z = (z ^ (z >> 13)) * 0xC2B2AE35;
                return z ^ (z >> 16);
            }
        }
    }
}

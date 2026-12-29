using UnityEngine;

namespace CoalMineVR.Scenarios.Environments
{
    public enum TeamMember { Leader, NearBearer, FarBearer, Helper }

    /// <summary>
    /// Where each member of the rescue team stands at each step. x is across the tunnel, y along it, in
    /// metres of the scene, not distances from a rule. No Unity objects, so the self-test can walk the team
    /// through the drill. The number of members and their places are a draft: [confirm with guide].
    /// </summary>
    public static class RescueFormation
    {
        /// <summary>Distance between the two bearers, who always keep the stretcher between them.</summary>
        public const float StretcherSpan = 2.3f;

        /// <param name="yaw">0 looks inbye, 180 looks back towards the trainee.</param>
        public static Vector2 Slot(TeamStep step, TeamMember member, out float yaw)
        {
            switch (step)
            {
                case TeamStep.AtBase:
                    return Pick(member, out yaw, S(-0.45f, 6.6f, 170f), S(0.55f, 4.7f, 0f), 180f, S(-0.62f, 5.3f, 20f));
                case TeamStep.AtGate:
                    return Pick(member, out yaw, S(-0.50f, 9.9f, 0f), S(0.45f, 7.4f, 0f), 0f, S(-0.50f, 8.6f, 0f));
                case TeamStep.PastDamage:
                    return Pick(member, out yaw, S(-0.45f, 14.6f, 0f), S(0.30f, 11.6f, 0f), 0f, S(-0.50f, 12.9f, 0f));
                case TeamStep.AtCasualty:
                    return Pick(member, out yaw, S(-0.35f, 18.9f, 120f), S(0.25f, 15.6f, 0f), 0f, S(-0.62f, 16.6f, 60f));
                case TeamStep.Assessing:
                    return Pick(member, out yaw, S(0.85f, 18.9f, 155f), S(0.25f, 15.6f, 0f), 180f, S(-0.62f, 16.8f, 70f));
                case TeamStep.CasualtyLoaded:
                    return Pick(member, out yaw, S(-0.35f, 19.1f, 180f), S(0.25f, 15.6f, 180f), 180f, S(-0.55f, 15.2f, 180f));
                case TeamStep.CarryingOut:
                    return Pick(member, out yaw, S(-0.40f, 15.6f, 180f), S(0.25f, 12.2f, 180f), 180f, S(-0.55f, 11.3f, 180f));
                default: // BackAtBase
                    return Pick(member, out yaw, S(-0.55f, 8.4f, 165f), S(0.45f, 5.9f, 180f), 180f, S(-0.62f, 6.0f, 160f));
            }
        }

        public static bool OnStretcher(TeamStep step) => step >= TeamStep.CasualtyLoaded;

        private static Vector3 S(float x, float z, float yaw) => new Vector3(x, z, yaw);

        private static Vector2 Pick(TeamMember member, out float yaw, Vector3 leader, Vector3 near, float farYaw, Vector3 helper)
        {
            Vector3 slot = member == TeamMember.Leader ? leader
                         : member == TeamMember.NearBearer ? near
                         : member == TeamMember.FarBearer ? new Vector3(near.x, near.y + StretcherSpan, farYaw) : helper;
            yaw = slot.z;
            return new Vector2(slot.x, slot.y);
        }
    }
}

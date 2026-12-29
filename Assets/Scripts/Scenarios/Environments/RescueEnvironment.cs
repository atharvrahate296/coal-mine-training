using UnityEngine;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Rescue: a fresh-air base, a gate, a damaged stretch and a resting casualty with no visible injury.
    /// The team follows a guide line and moves on with the story. The staging is a draft:
    /// [confirm with guide].
    /// </summary>
    internal sealed class RescueEnvironment : ScenarioEnvironment
    {
        private const float RopeX = -1.15f, RopeFrom = 4f, RopeTo = 17.6f;
        private const float StretcherLength = 4.6f, StretcherScale = 3.7f, StretcherBed = 0.55f, StretcherLift = 0.21f;
        private const float BodyHalf = 0.86f, BodyRaise = 0.13f; // a lying worker, from the middle to the feet and from the back to the axis
        private const float LiftSeconds = 0.6f, LoadSeconds = 2f;
        private static readonly Vector2 CasualtyPlace = new Vector2(1.30f, 17.5f);
        private static readonly Quaternion OnBack = Quaternion.Euler(-90f, 180f, 0f); // face up, head inbye

        private readonly WalkerMotion[] walks = { new WalkerMotion(), new WalkerMotion(), new WalkerMotion(), new WalkerMotion() };
        private readonly MineWorker[] team = new MineWorker[4];
        private MineWorker casualty;
        private Transform stretcher;
        private float lift, loaded;

        internal override MineTunnelOptions Options => new MineTunnelOptions { startZ = -3.5f, endZ = 21f, seed = 733, damagedFrom = 11.2f, damagedTo = 14.4f };
        protected override float[] StationZ { get; } = { 0f, 1f, 4f, 11.6f, 7f, 2.5f, 2.5f };
        protected override float[] StatusLampZ { get; } = { 2.9f, 3.9f, 6.9f, 9.9f, 14.5f };
        protected override float GateZ => 10.6f;

        protected override void Build()
        {
            BuildBase();
            BuildGuideLine();
            BuildDamage();

            stretcher = Kit.NewObject("Stretcher", World);
            stretcher.localScale = V(StretcherLength, StretcherScale, StretcherScale);
            stretcher.localRotation = Quaternion.Euler(0f, 90f, 0f); // head end inbye
            ScenarioModels.Build(ScenarioModel.Stretcher, Kit, Kit.Assets, stretcher);

            MineWorker.Parts parts = new MineWorker.Parts(Kit.Assets);
            Mesh teamBody = parts.Body(Kit.Assets, ScenarioUiKit.AmberLight, true);
            Mesh leaderBody = parts.Body(Kit.Assets, new Color(0.86f, 0.87f, 0.86f), true);
            for (int i = 0; i < team.Length; i++) team[i] = new MineWorker(Kit, World, parts, i == 0 ? leaderBody : teamBody, Tunnel.Painted);
            casualty = new MineWorker(Kit, World, parts, parts.Body(Kit.Assets, new Color(0.10f, 0.30f, 0.62f), false), Tunnel.Painted);

            // The leader checks the air on the way. No reading is shown.
            team[0].Arms = WorkerArms.HoldingDetector;
            Transform detector = Kit.NewMesh("GasDetector", team[0].RightHand, CmvrCaveKit.ResourceMesh("MineHardware/DetectorHousing"), Kit.AmberPaint, V(0f, -0.29f, -0.05f));
            detector.localRotation = Quaternion.Euler(100f, 0f, 0f); // upright in the raised hand
            detector.localScale = Vector3.one * 1.3f;
        }

        private void BuildBase()
        {
            HangingSign("FRESH-AIR BASE", V(0f, 2.74f, 7.2f), 1.5f, ScenarioUiKit.Green);

            // Bench with spare breathing sets along the left side
            Vector3 bench = Tunnel.Ground(-1.62f, 5.2f);
            Color wood = new Color(0.34f, 0.25f, 0.15f), frame = new Color(0.16f, 0.18f, 0.21f);
            Tunnel.Paint(wood, bench + V(0f, 0.50f, 0f)).Box(0.46f, 0.05f, 1.9f, 0.008f);
            foreach (float z in new[] { -0.8f, 0.8f })
                foreach (float x in new[] { -0.18f, 0.18f })
                    Tunnel.Paint(frame, bench + V(x, 0.23f, z)).Box(0.05f, 0.50f, 0.05f, 0.006f);
            foreach (float z in new[] { -0.42f, 0.42f })
            {
                Transform set = Kit.NewObject("BreathingSet", Tunnel.Statics, bench + V(0f, 0.525f, z));
                set.localRotation = Quaternion.Euler(0f, 75f, 0f); // the mask looks into the roadway
                set.localScale = Vector3.one * 1.25f;
                ScenarioModels.Build(ScenarioModel.BreathingSet, Kit, Kit.Assets, set);
            }

            // First-aid case on the right: white cross on green
            Vector3 box = Tunnel.Ground(1.62f, 5.6f);
            Tunnel.Paint(frame, box + V(0f, 0.22f, 0f)).Box(0.52f, 0.46f, 0.42f, 0.02f);
            Tunnel.Paint(new Color(0.03f, 0.36f, 0.20f), box + V(0f, 0.62f, 0f)).Box(0.46f, 0.34f, 0.26f, 0.02f);
            Tunnel.Paint(Color.white, box + V(0f, 0.62f, -0.131f)).Plate(0.18f, 0.06f, 0.004f, 0.002f, -0.006f, 0f);
            Tunnel.Paint(Color.white, box + V(0f, 0.62f, -0.131f)).Plate(0.06f, 0.18f, 0.004f, 0.002f, -0.006f, 0f);
        }

        private void BuildGuideLine()
        {
            const int spans = 6;
            Vector3[] knots = new Vector3[spans + 1];
            for (int i = 0; i <= spans; i++)
            {
                Vector3 foot = Tunnel.Ground(RopeX, Mathf.Lerp(RopeFrom, RopeTo, (float)i / spans));
                knots[i] = foot + Vector3.up * 0.86f;
                Tunnel.Paint(ScenarioUiKit.Graphite, foot + Vector3.up * 0.03f).Box(0.20f, 0.06f, 0.20f, 0.01f);
                Tunnel.Paint(ScenarioUiKit.OffWhite, foot + Vector3.up * 0.46f).Box(0.045f, 0.86f, 0.045f, 0.006f);
            }
            Vector3[] rope = new Vector3[spans * 8 + 1];
            for (int i = 0; i < rope.Length; i++)
            {
                int span = Mathf.Min(i / 8, spans - 1);
                float t = (i - span * 8) / 8f;
                rope[i] = Vector3.Lerp(knots[span], knots[span + 1], t) + Vector3.down * (0.24f * t * (1f - t));
            }
            Tunnel.Paint(ScenarioUiKit.Amber).Tube(rope, 0.016f, 8);
        }

        // Fallen roof on the right side and broken timber. The left side, with the guide line, stays open.
        private void BuildDamage()
        {
            float[,] rocks = // x, z, width, height
            {
                { 1.95f, 11.5f, 0.75f, 0.55f }, { 1.70f, 12.1f, 0.80f, 0.70f }, { 2.10f, 12.5f, 0.90f, 1.10f }, { 1.45f, 12.8f, 0.60f, 0.45f }, { 1.90f, 13.2f, 0.95f, 0.85f },
                { 1.40f, 13.6f, 0.50f, 0.36f }, { 2.05f, 13.9f, 0.80f, 0.70f }, { 1.30f, 12.2f, 0.32f, 0.22f }, { 1.65f, 14.3f, 0.45f, 0.30f }, { -1.95f, 12.6f, 0.60f, 0.42f }, { -1.98f, 13.4f, 0.48f, 0.34f }
            };
            for (int i = 0; i < rocks.GetLength(0); i++)
                Tunnel.Rock(rocks[i, 0], rocks[i, 1], V(rocks[i, 2], rocks[i, 3], rocks[i, 2] * 1.1f), i * 47f, i % 3 == 1, i);
            Tunnel.Model("Geology/FallenCoalPlates", Tunnel.Library.coalM, Tunnel.Ground(1.72f, 12.9f), V(0f, 176f, 0f));

            Timber(V(1.25f, 0.05f, 12.4f), V(2.12f, 2.75f, 12.0f));
            Timber(V(1.30f, 0.30f, 13.9f), V(2.15f, 1.55f, 12.9f));
            Timber(V(-1.90f, 0.02f, 11.6f), V(-2.02f, 2.95f, 11.75f));
            Timber(V(-1.92f, 0.02f, 14.1f), V(-1.98f, 2.95f, 14.0f));
        }

        private void Timber(Vector3 from, Vector3 to) => Tunnel.Dresser.Rod("Timber", from, to, 0.085f, Tunnel.Library.timberM);

        // ------------------------------------------------------------------
        //  Motion
        // ------------------------------------------------------------------
        protected override void Changed(bool immediate)
        {
            for (int i = 0; i < walks.Length; i++)
            {
                Vector2 place = RescueFormation.Slot(State.team, (TeamMember)i, out float yaw);
                if (immediate) walks[i].Place(place, yaw);
                else walks[i].GoTo(place, yaw);
            }
            if (immediate) loaded = RescueFormation.OnStretcher(State.team) ? 1f : 0f;
        }

        protected override void Animate(float deltaTime)
        {
            WalkerMotion near = walks[(int)TeamMember.NearBearer], far = walks[(int)TeamMember.FarBearer];
            loaded = Mathf.MoveTowards(loaded, RescueFormation.OnStretcher(State.team) ? 1f : 0f, deltaTime / LoadSeconds);
            // Set down only where the team waits. During the way out it stays in their hands.
            bool carried = near.Moving || far.Moving || State.team == TeamStep.CarryingOut;
            lift = Mathf.MoveTowards(lift, carried ? 1f : 0f, deltaTime / LiftSeconds);

            for (int i = 0; i < team.Length; i++)
            {
                walks[i].Step(deltaTime);
                if (i == (int)TeamMember.NearBearer || i == (int)TeamMember.FarBearer) team[i].Arms = lift > 0f ? WorkerArms.Carrying : WorkerArms.Relaxed;
                team[i].Follow(walks[i], Tunnel.Ground(walks[i].Position.x, walks[i].Position.y));
            }

            Vector2 middle = (near.Position + far.Position) * 0.5f;
            Vector3 place = Tunnel.Ground(middle.x, middle.y) + Vector3.up * (StretcherLift * Mathf.SmoothStep(0f, 1f, lift));
            stretcher.localPosition = place;

            // Lying body: from the floor to the stretcher
            Vector3 resting = Tunnel.Ground(CasualtyPlace.x, CasualtyPlace.y) + Vector3.up * BodyRaise;
            float t = Mathf.SmoothStep(0f, 1f, loaded);
            Vector3 body = Vector3.Lerp(resting, place + Vector3.up * (StretcherBed + BodyRaise), t) + Vector3.up * (0.25f * Mathf.Sin(t * Mathf.PI));
            casualty.Root.localPosition = body + Vector3.back * BodyHalf;
            casualty.Root.localRotation = OnBack;
        }
    }
}

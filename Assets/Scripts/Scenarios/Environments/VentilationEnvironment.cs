using UnityEngine;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Ventilation failure: a large fan in a block wall at the end of the roadway, hanging tapes and a
    /// brattice cloth that show the airflow, an alarm point and lit escape arrows on the floor.
    /// </summary>
    internal sealed class VentilationEnvironment : ScenarioEnvironment
    {
        private const float WallZ = 12f, FanScale = 5f;
        private const float StopSeconds = 6f, StartSeconds = 3.5f;
        private const float FanDegreesPerSecond = 420f, AirMetresPerSecond = 1.1f;
        private static readonly Vector3 FanFoot = V(-0.5f, 0.42f, 11.35f);
        private static readonly Vector3 AlarmPoint = V(-1.10f, 0.9f, 5f);

        private static readonly Color ArrowDark = new Color(0.02f, 0.09f, 0.06f);

        private Transform rotor, curtain;
        private HangingTapes tapes;
        private Material arrows, beacon;
        private AudioSource fanSound;
        private float throttle = 1f, fanAngle, clock, arrowLight;

        internal override MineTunnelOptions Options => new MineTunnelOptions { startZ = -3.5f, endZ = 12.7f, seed = 404, rails = true, ventDuct = true };
        protected override float[] StationZ { get; } = { 0f, 3f, 5.2f, 1.5f, 4.4f, 3f, 3f };
        protected override float[] StatusLampZ { get; } = { 2.9f, 4.4f, 5.9f, 7.3f, 8.3f };
        protected override float GateZ => 8.9f;
        protected override float AirSpeed => Airflow * AirMetresPerSecond;
        // The fan needs a moment to run down in view of the trainee.
        protected override float OpeningSeconds(string phase) => phase == "detect" ? 4f : 0f;

        // Smooth start and end of the run-up and the run-down.
        private float Airflow => Mathf.SmoothStep(0f, 1f, throttle);

        protected override void Build()
        {
            BuildWall();

            // The M2 pedestal fan at full size. Only its blades stay a separate object.
            Transform fan = Kit.NewObject("Fan", Tunnel.Statics, FanFoot);
            fan.localScale = Vector3.one * FanScale;
            rotor = ScenarioModels.Build(ScenarioModel.FanRunning, Kit, Kit.Assets, fan);
            Vector3 hub = FanFoot + rotor.localPosition * FanScale;
            rotor.SetParent(World, false);
            rotor.localPosition = hub;
            rotor.localScale = Vector3.one * FanScale;
            fanSound = Sound("FanSound", hub, "FanLoop", MineSounds.FanLoop(), true, 26f);

            tapes = new HangingTapes(Kit, World, Tunnel.Painted);
            BuildCurtain();
            BuildAlarmPoint();
            BuildEscapeArrows();
        }

        private void BuildWall()
        {
            CmvrCaveKit.Dresser dresser = Tunnel.Dresser;
            const float width = 0.98f, height = 0.60f;
            for (int row = 0; row < 6; row++)
                for (int column = -3; column <= 3; column++)
                {
                    float x = (column + (row % 2) * 0.5f) * width;
                    dresser.Box("Block", V(x, (row + 0.5f) * height, WallZ + 0.12f), Quaternion.identity, V(width - 0.012f, height - 0.012f, 0.24f), Tunnel.Library.concreteM);
                }
            Tunnel.Paint(new Color(0.13f, 0.13f, 0.12f), V(0f, 1.75f, WallZ + 0.16f)).Box(5f, 3.6f, 0.20f, 0.01f); // mortar behind the joints
            dresser.Box("FanPlinth", V(FanFoot.x, 0.19f, FanFoot.z), Quaternion.identity, V(2.2f, 0.46f, 1.0f), Tunnel.Library.concreteM);

            // Closed door in the wall
            Vector3 door = V(1.45f, 1.02f, WallZ - 0.02f);
            Tunnel.Paint(new Color(0.20f, 0.22f, 0.25f), door).Box(1.10f, 2.10f, 0.08f, 0.012f);
            Tunnel.Paint(new Color(0.08f, 0.32f, 0.22f), door).Plate(0.94f, 1.94f, 0.02f, 0.006f, -0.06f, -0.03f);
            foreach (float y in new[] { -0.55f, 0.55f })
                Tunnel.Paint(new Color(0.06f, 0.24f, 0.17f), door + Vector3.up * y).Plate(0.80f, 0.06f, 0.01f, 0.006f, -0.075f, -0.05f);
            Tunnel.Paint(new Color(0.55f, 0.57f, 0.60f), door + V(-0.36f, 0f, -0.09f)).Box(0.05f, 0.24f, 0.04f, 0.012f);
        }

        // Brattice cloth beside the walkway, hung from a timber bar
        private void BuildCurtain()
        {
            const float x = 1.85f, z = 7.2f, top = 2.95f;
            Material timber = Tunnel.Library.timberM;
            Tunnel.Dresser.Box("CurtainBar", V(x, top, z), Quaternion.identity, V(0.09f, 0.09f, 2.3f), timber);
            foreach (float side in new[] { -1.12f, 1.12f })
                Tunnel.Dresser.Box("CurtainPost", V(x, top * 0.5f, z + side), Quaternion.identity, V(0.09f, top, 0.09f), timber);
            curtain = Kit.NewObject("Curtain", World, V(x, top - 0.05f, z));
            Kit.NewMesh("Brattice", curtain, CmvrCaveKit.ResourceMesh("MineHardware/Brattice"),
                        Kit.Lit("BratticeCloth", new Color(0.55f, 0.46f, 0.31f), 0.03f, 0f), Vector3.down * 1.3f); // color as in Scenario 1
        }

        private void BuildAlarmPoint()
        {
            Tunnel.Paint(new Color(0.20f, 0.22f, 0.25f), V(AlarmPoint.x, AlarmPoint.y * 0.5f, AlarmPoint.z)).Box(0.12f, AlarmPoint.y, 0.12f, 0.01f);
            Transform model = Kit.NewObject("AlarmPoint", World, AlarmPoint);
            model.localScale = Vector3.one * 1.8f;
            ScenarioModels.Build(ScenarioModel.AlarmPoint, Kit, Kit.Assets, model);

            beacon = Kit.Glow("AlarmBeacon", Color.clear, true);
            CmvrCaveKit.MeshBuilder glow = new CmvrCaveKit.MeshBuilder(1);
            StatusLamps.AddGlow(glow, V(0f, 0f, 0f), 0.8f);
            Kit.NewMesh("BeaconGlow", World, glow.ToMesh(Kit.Assets, "BeaconGlow"), beacon, AlarmPoint + V(0f, 0.63f, 0f));
        }

        // Arrows on the floor that point back along the tunnel, the way out.
        private void BuildEscapeArrows()
        {
            arrows = Kit.Unlit("EscapeArrows", ArrowDark);
            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            for (float z = 1.2f; z < 10.5f; z += 0.95f)
            {
                writer.At(Tunnel.Ground(1.26f, z) + Vector3.up * 0.025f, V(90f, 0f, 0f)); // lies flat, up becomes +Z
                writer.Stroke(new Vector2(-0.15f, 0.13f), new Vector2(0f, -0.10f), 0.055f, 0.012f);
                writer.Stroke(new Vector2(0.15f, 0.13f), new Vector2(0f, -0.10f), 0.055f, 0.012f);
            }
            Kit.NewMesh("EscapeArrows", World, writer.ToMesh(Kit.Assets, "EscapeArrows"), arrows);
        }

        protected override void Changed(bool immediate)
        {
            if (immediate) throttle = State.fanRunning ? 1f : 0f;
        }

        protected override void Animate(float deltaTime)
        {
            throttle = Mathf.MoveTowards(throttle, State.fanRunning ? 1f : 0f, deltaTime / (State.fanRunning ? StartSeconds : StopSeconds));
            float airflow = Airflow;
            clock = Mathf.Repeat(clock + deltaTime, 600f);

            fanAngle = Mathf.Repeat(fanAngle + FanDegreesPerSecond * airflow * deltaTime, 360f);
            rotor.localRotation = Quaternion.Euler(0f, 0f, fanAngle);
            fanSound.pitch = Mathf.Lerp(0.45f, 1f, airflow);
            SetLoop(fanSound, 0.55f * airflow);

            curtain.localRotation = Quaternion.Euler(0f, 0f, -airflow * (5f + 2.5f * Mathf.Sin(clock * 1.9f)));
            tapes.Move(airflow, clock);

            arrowLight = Mathf.MoveTowards(arrowLight, State.escapeRouteLit ? 1f : 0f, deltaTime * 1.5f);
            CmvrCaveKit.SetColor(arrows, Color.Lerp(ArrowDark, ScenarioUiKit.Green, arrowLight));
            float wave = State.alarmRaised ? 0.45f + 0.35f * Mathf.Sin(clock * Mathf.PI) : 0f; // one slow cycle in two seconds
            CmvrCaveKit.SetColor(beacon, new Color(1f, 0.62f, 0.10f, wave));
        }
    }
}

using UnityEngine;
using TMPro;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Electrical fault: a loader's trailing cable caught under fallen rock, the isolator that feeds it,
    /// and a board that shows whether the supply is live, faulty or isolated. Who works where is a draft:
    /// [confirm with guide].
    /// </summary>
    internal sealed class ElectricalEnvironment : ScenarioEnvironment
    {
        private const float CableScale = 2f, IsolatorScale = 2.6f, StandHeight = 0.35f, CableRadius = 0.042f;
        private const float BurstSeconds = 0.5f;
        private static readonly Vector3 Isolator = V(-0.72f, StandHeight, 8.2f);
        private static readonly Vector3 Board = V(0f, 2.76f, 7.6f);
        private static readonly Vector2 ElectricianWaits = new Vector2(-1.3f, 12.6f), ElectricianWorks = new Vector2(-0.02f, 8.9f);

        private readonly WalkerMotion walk = new WalkerMotion();
        private MineWorker electrician;
        private GameObject isolatorOn, isolatorOff, isolatorLocked;
        private BoardLamp live, fault, isolated;
        private ParticleSystem sparks;
        private Light sparkLight;
        private AudioSource crackle;
        private float untilBurst = 1f, burst;
        private int burstCount, sparksPerBurst;

        internal override MineTunnelOptions Options => new MineTunnelOptions { startZ = -3.5f, endZ = 16.5f, seed = 512 };
        protected override float[] StationZ { get; } = { 0f, 2.6f, 4f, 4.6f, 4.6f, 2.6f, 2.6f };
        protected override float[] StatusLampZ { get; } = { 2.9f, 5.5f, 7f, 8.8f };
        protected override float GateZ => 9.9f;
        // Long enough to see the first burst.
        protected override float OpeningSeconds(string phase) => phase == "detect" ? 2.6f : 0f;

        protected override void Build()
        {
            Vector3 cable = Tunnel.Ground(0.65f, 8f);
            BuildCable(cable);
            BuildLoader();
            BuildIsolator();
            BuildBoard();
            BuildSparks(cable + V(-0.06f, 0.05f, -0.12f) * CableScale);

            electrician = new MineWorker(Kit, World, MineWorker.BuildMesh(Kit.Assets, new Color(0.10f, 0.30f, 0.62f), false), Tunnel.Painted);
            walk.Place(ElectricianWaits, 180f);
        }

        private void BuildCable(Vector3 cable)
        {
            Transform model = Kit.NewObject("TrailingCable", Tunnel.Statics, cable);
            model.localScale = Vector3.one * CableScale;
            ScenarioModels.Build(ScenarioModel.TrailingCable, Kit, Kit.Assets, model);

            // From the isolator to the damaged piece, on to the loader, and the supply along the left rib.
            Vector3 outlet = Isolator + V(0.236f, 0.011f, 0.050f) * IsolatorScale, inlet = Isolator + V(-0.236f, 0.011f, 0.050f) * IsolatorScale;
            Color rubber = new Color(0.055f, 0.055f, 0.06f);
            Tunnel.Paint(rubber).Tube(new[]
            {
                outlet, outlet + V(0.08f, -0.03f, 0f), OnFloor(0.04f, 8.25f) + V(0f, 0.12f, 0f), OnFloor(0.08f, 8.1f), cable + V(-0.24f, 0.021f, -0.06f) * CableScale
            }, CableRadius, 10);
            Tunnel.Paint(rubber).Tube(new[]
            {
                cable + V(0.235f, 0.021f, -0.065f) * CableScale, OnFloor(1.32f, 8.05f), OnFloor(1.42f, 8.6f), OnFloor(1.40f, 9.5f), OnFloor(1.15f, 10.3f), OnFloor(0.80f, 10.9f),
                V(0.60f, 0.34f, 11.25f), V(0.55f, 0.45f, 11.6f)
            }, CableRadius, 10);
            Tunnel.Paint(rubber).Tube(new[]
            {
                inlet, inlet + V(-0.10f, -0.03f, 0f), OnFloor(-1.52f, 8.2f) + V(0f, 0.12f, 0f), OnFloor(-1.62f, 7.8f), OnFloor(-1.60f, 6f), OnFloor(-1.66f, 3f), OnFloor(-1.60f, 0f), OnFloor(-1.64f, -3f)
            }, CableRadius, 10);

            // The fall that caught the cable
            Tunnel.Model("Geology/FallenCoalPlates", Tunnel.Library.coalM, Tunnel.Ground(1.72f, 8.4f), V(0f, 8f, 0f));
            Tunnel.Rock(1.45f, 8.75f, V(0.62f, 0.52f, 0.70f), 25f, false, 1);
            Tunnel.Rock(1.95f, 8.0f, V(0.58f, 0.60f, 0.62f), 70f, true, 2);
            Tunnel.Rock(1.05f, 8.55f, V(0.34f, 0.26f, 0.38f), 130f, true, 3);
            Tunnel.Rock(2.0f, 9.0f, V(0.70f, 0.85f, 0.66f), 10f, false, 4);
        }

        private Vector3 OnFloor(float x, float z) => Tunnel.Ground(x, z) + Vector3.up * CableRadius;

        // Simple loading machine: two tracks, low body, boom towards the trainee and an operator's canopy
        private void BuildLoader()
        {
            Color body = new Color(0.74f, 0.44f, 0.05f), dark = new Color(0.09f, 0.10f, 0.12f), steel = new Color(0.36f, 0.38f, 0.40f);
            Vector3 center = V(0.50f, 0f, 13f);
            foreach (float side in new[] { -1f, 1f })
            {
                Tunnel.Paint(dark, center + V(side * 0.62f, 0.25f, 0f), V(0f, 90f, 0f)).Box(2.9f, 0.46f, 0.30f, 0.05f);
                for (int i = -5; i <= 5; i++) // track plates
                    Tunnel.Paint(steel, center + V(side * 0.62f, 0.485f, i * 0.25f)).Box(0.34f, 0.03f, 0.17f, 0.008f);
            }
            Tunnel.Paint(body, center + V(0f, 0.62f, 0f)).Box(1.10f, 0.50f, 2.7f, 0.04f);
            Tunnel.Paint(body, center + V(0.18f, 0.96f, 0.45f)).Box(0.70f, 0.24f, 1.5f, 0.03f);
            Tunnel.Paint(dark, center + V(0f, 0.62f, -1.36f)).Plate(0.90f, 0.34f, 0.03f, 0.008f, -0.02f, 0.02f);
            for (int i = -2; i <= 2; i++) Tunnel.Paint(steel, center + V(i * 0.16f, 0.62f, -1.385f)).Plate(0.05f, 0.26f, 0.01f, 0.004f, -0.01f, 0f);
            foreach (float x in new[] { -0.44f, 0.44f }) // reflectors
                Tunnel.Paint(ScenarioUiKit.Red, center + V(x, 0.80f, -1.36f)).Plate(0.09f, 0.05f, 0.01f, 0.004f, -0.02f, 0f);

            foreach (float x in new[] { -0.44f, 0.02f })
                foreach (float z in new[] { -0.95f, -0.15f })
                    Tunnel.Paint(dark, center + V(x, 1.25f, z)).Box(0.05f, 0.80f, 0.05f, 0.006f);
            Tunnel.Paint(body, center + V(-0.21f, 1.67f, -0.55f)).Box(0.62f, 0.05f, 1.0f, 0.012f);
            Tunnel.Paint(dark, center + V(-0.21f, 1.02f, -0.45f)).Box(0.36f, 0.30f, 0.36f, 0.03f);
            Tunnel.Paint(steel, center + V(0.1f, 0.42f, 1.85f), V(14f, 0f, 0f)).Box(1.25f, 0.10f, 1.2f, 0.02f); // loading apron
        }

        private void BuildIsolator()
        {
            Vector3 floor = V(Isolator.x, 0f, Isolator.z);
            Tunnel.Paint(new Color(0.16f, 0.18f, 0.21f), floor + V(0f, StandHeight - 0.03f, 0.03f)).Box(1.36f, 0.06f, 0.62f, 0.01f);
            foreach (float x in new[] { -0.60f, 0.60f })
                foreach (float z in new[] { -0.20f, 0.26f })
                    Tunnel.Paint(new Color(0.16f, 0.18f, 0.21f), floor + V(x, StandHeight * 0.5f - 0.05f, z)).Box(0.07f, StandHeight, 0.07f, 0.008f);

            isolatorOn = NewIsolator(ScenarioModel.IsolatorOn);
            isolatorOff = NewIsolator(ScenarioModel.IsolatorOff);
            isolatorLocked = NewIsolator(ScenarioModel.IsolatorLocked);
        }

        private GameObject NewIsolator(ScenarioModel model)
        {
            Transform item = Kit.NewObject(model.ToString(), World, Isolator);
            item.localScale = Vector3.one * IsolatorScale;
            ScenarioModels.Build(model, Kit, Kit.Assets, item);
            return item.gameObject;
        }

        private void BuildBoard()
        {
            Tunnel.HangingBoard(Board, 1.62f, 0.34f);
            live = new BoardLamp(this, "LIVE", -0.54f, ScenarioUiKit.AmberLight);
            fault = new BoardLamp(this, "FAULT", 0f, ScenarioUiKit.Red);
            isolated = new BoardLamp(this, "ISOLATED", 0.54f, ScenarioUiKit.Green);
        }

        /// <summary>Lamp with its word. Both are bright only when the state applies.</summary>
        private sealed class BoardLamp
        {
            private readonly Material lens;
            private readonly TextMeshPro label;
            private readonly Color color;

            public BoardLamp(ElectricalEnvironment owner, string word, float x, Color color)
            {
                this.color = color;
                lens = owner.Kit.Unlit("BoardLamp" + word, color);
                ScenarioMeshWriter writer = new ScenarioMeshWriter();
                writer.At(Vector3.zero, V(-90f, 0f, 0f)).Lathe(new[] { new Vector2(0.045f, 0f), new Vector2(0.040f, 0.016f), new Vector2(0.022f, 0.028f), new Vector2(0f, 0.032f) }, 20, true);
                owner.Kit.NewMesh("Lens" + word, owner.World, writer.ToMesh(owner.Kit.Assets, "BoardLens"), lens, Board + V(x, 0.065f, -0.031f));
                label = owner.Kit.NewText(owner.World, word, 0.085f, ScenarioUiKit.OffWhite, true, TextAlignmentOptions.Center, owner.Kit.PlainText);
                ScenarioUiKit.PlaceText(label, Board + V(x, -0.075f, -0.034f), 0.50f, 0.14f);
            }

            public void Show(bool lit)
            {
                CmvrCaveKit.SetColor(lens, lit ? color : new Color(color.r * 0.12f, color.g * 0.12f, color.b * 0.12f, 1f));
                label.color = lit ? ScenarioUiKit.OffWhite : new Color(0.26f, 0.29f, 0.33f, 1f);
            }
        }

        private void BuildSparks(Vector3 position)
        {
            sparks = Kit.NewObject("Sparks", World, position).gameObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = sparks.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.010f, 0.022f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.80f, 0.45f), new Color(0.75f, 0.88f, 1f));
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            sparksPerBurst = Mathf.RoundToInt(22 * ScenarioQuality.Amount);
            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.enabled = false; // only bursts, see Animate
            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 50f;
            shape.radius = 0.02f;
            shape.rotation = V(-90f, 0f, 0f); // upwards
            ParticleSystemRenderer renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = CmvrCaveKit.Additive(Kit.Assets, "Spark", Tunnel.Library.soft, Color.white);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.5f;
            renderer.velocityScale = 0.035f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            sparkLight = Kit.NewObject("SparkLight", World, position + Vector3.up * 0.25f).gameObject.AddComponent<Light>();
            sparkLight.type = LightType.Point;
            sparkLight.range = 3f;
            sparkLight.color = new Color(0.75f, 0.86f, 1f);
            sparkLight.shadows = LightShadows.None;
            sparkLight.enabled = false;
            crackle = Sound("SparkSound", position, "SparkCrackle", MineSounds.Crackle(), false, 14f);
            crackle.volume = 0.5f;
        }

        protected override void Changed(bool immediate)
        {
            isolatorOn.SetActive(State.supplyOn);
            isolatorOff.SetActive(!State.supplyOn && !State.locked);
            isolatorLocked.SetActive(!State.supplyOn && State.locked);
            live.Show(State.supplyOn);
            fault.Show(State.sparking);
            isolated.Show(!State.supplyOn);

            if (State.sparking) untilBurst = 1f;
            if (State.electricianAtCable) walk.GoTo(ElectricianWorks, 145f);
            else walk.GoTo(ElectricianWaits, 180f);
        }

        protected override void Animate(float deltaTime)
        {
            walk.Step(deltaTime);
            electrician.Follow(walk, Tunnel.Ground(walk.Position.x, walk.Position.y));

            if (State.sparking)
            {
                untilBurst -= deltaTime;
                if (untilBurst <= 0f)
                {
                    // Seconds apart, so it is never a flicker.
                    untilBurst = 2.2f + 1.8f * CmvrCaveKit.Hash01(burstCount++, 3, 77);
                    burst = 1f;
                    sparks.Emit(sparksPerBurst);
                    if (!Preview) crackle.Play();
                }
            }
            burst = Mathf.MoveTowards(burst, 0f, deltaTime / BurstSeconds);
            sparkLight.enabled = burst > 0f;
            sparkLight.intensity = 1.6f * Mathf.Sin(burst * Mathf.PI); // swells and fades
            if (Preview) sparks.Simulate(deltaTime, true, false);
        }
    }
}

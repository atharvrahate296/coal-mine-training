using System.Collections.Generic;
using UnityEngine;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Warning lamps along the roadway: steady green, slowly breathing amber, or a slow red pulse. All
    /// lenses are one mesh and all glows another, and they add no real-time light; the environment tints
    /// the ambient light instead. The pulse is one cycle in two seconds, far below a flashing rate.
    /// </summary>
    internal sealed class StatusLamps
    {
        private const float PulsesPerSecond = 0.5f;

        private readonly ScenarioUiKit kit;
        private readonly MineTunnel tunnel;
        private readonly ScenarioMeshWriter lensWriter = new ScenarioMeshWriter();
        private readonly CmvrCaveKit.MeshBuilder glowBuilder = new CmvrCaveKit.MeshBuilder(1);
        private readonly Material lens, glow;
        private float clock;

        public StatusLamps(ScenarioUiKit kit, MineTunnel tunnel)
        {
            this.kit = kit;
            this.tunnel = tunnel;
            lens = kit.Unlit("StatusLens", ScenarioUiKit.Green);
            glow = kit.Glow("StatusGlow", Color.clear, true);
        }

        public static Color ColorOf(RouteStatus status)
        {
            return status == RouteStatus.Clear ? ScenarioUiKit.Green : status == RouteStatus.Caution ? ScenarioUiKit.AmberLight : ScenarioUiKit.Red;
        }

        /// <summary>Adds a hanging lamp. The position is the middle of its lens.</summary>
        public void Add(Vector3 position)
        {
            tunnel.Paint(ScenarioUiKit.Raised, position + Vector3.up * 0.07f).Box(0.13f, 0.07f, 0.13f, 0.008f);
            float hanger = Mathf.Max(0.02f, MineTunnel.RoofHeight - position.y - 0.10f);
            tunnel.Paint(ScenarioUiKit.Raised, position + Vector3.up * (0.10f + hanger * 0.5f)).Box(0.02f, hanger, 0.02f, 0.002f);
            lensWriter.At(position + Vector3.up * 0.04f, new Vector3(180f, 0f, 0f));
            lensWriter.Lathe(new[] { new Vector2(0.046f, 0f), new Vector2(0.046f, 0.05f), new Vector2(0.036f, 0.08f), new Vector2(0f, 0.095f) }, 14, true);
            AddGlow(glowBuilder, position, 0.62f);
        }

        /// <summary>Square that faces back along the tunnel, where the trainee stands.</summary>
        public static void AddGlow(CmvrCaveKit.MeshBuilder builder, Vector3 position, float size)
        {
            float half = size * 0.5f;
            Vector3 center = position + Vector3.back * 0.08f;
            int a = builder.Vert(center + new Vector3(-half, -half, 0f), new Vector2(0f, 0f), Color.white);
            int b = builder.Vert(center + new Vector3(half, -half, 0f), new Vector2(1f, 0f), Color.white);
            int c = builder.Vert(center + new Vector3(half, half, 0f), new Vector2(1f, 1f), Color.white);
            int d = builder.Vert(center + new Vector3(-half, half, 0f), new Vector2(0f, 1f), Color.white);
            builder.QuadFacing(0, a, b, c, d, Vector3.back);
        }

        public void Commit(Transform root)
        {
            kit.NewMesh("StatusLenses", root, lensWriter.ToMesh(kit.Assets, "StatusLenses"), lens);
            kit.NewMesh("StatusGlows", root, glowBuilder.ToMesh(kit.Assets, "StatusGlows"), glow);
        }

        /// <summary>Returns the brightness of the lamps, 0 to 1.</summary>
        public float Tick(float deltaTime, RouteStatus status)
        {
            clock = Mathf.Repeat(clock + deltaTime * PulsesPerSecond, 2f);
            float wave = 0.5f - 0.5f * Mathf.Cos(clock * Mathf.PI * (status == RouteStatus.Closed ? 2f : 1f));
            float level = status == RouteStatus.Clear ? 0.8f : status == RouteStatus.Caution ? 0.5f + 0.35f * wave : 0.35f + 0.65f * wave;
            Color color = ColorOf(status);
            CmvrCaveKit.SetColor(lens, new Color(color.r * level, color.g * level, color.b * level, 1f));
            CmvrCaveKit.SetColor(glow, new Color(color.r, color.g, color.b, 0.45f * level));
            return level;
        }
    }
}

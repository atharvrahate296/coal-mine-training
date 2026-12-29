using UnityEngine;
using TMPro;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// Phase progress as a row of numbered 3D lamps above the panel. Finished phases stay lit, the
    /// current one breathes slowly, later ones are dark. The panel header also names the phase.
    /// </summary>
    public sealed class ScenarioLampRow
    {
        private const float Spacing = 0.125f;
        private const float BarHeight = 0.084f;

        private static readonly Color Dark = new Color(0.10f, 0.075f, 0.035f);

        private readonly Transform root;
        private readonly Material housing;
        private readonly Material text;
        private readonly Material[] lens, halo;
        private readonly Renderer[] haloRenderers;
        private readonly TextMeshPro[] numbers;
        private readonly float[] level;
        private int current = -1;
        private float clock;

        internal ScenarioLampRow(ScenarioUiKit kit, Transform panelRoot, int count)
        {
            root = kit.NewObject("PhaseLamps", panelRoot);
            housing = kit.Lit("LampHousing", Color.black, 0.5f, 0.5f);
            text = kit.NewTextMaterial("LampText");
            lens = new Material[count];
            halo = new Material[count];
            haloRenderers = new Renderer[count];
            numbers = new TextMeshPro[count];
            level = new float[count];

            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            writer.Plate(count * Spacing + 0.05f, BarHeight, BarHeight * 0.5f, 0.008f, -0.030f, 0.030f);
            // Two posts join the bar to the panel frame.
            writer.At(new Vector3(-0.20f, -0.055f, 0.005f)).Box(0.022f, 0.040f, 0.030f, 0.003f);
            writer.At(new Vector3(0.20f, -0.055f, 0.005f)).Box(0.022f, 0.040f, 0.030f, 0.003f);
            for (int i = 0; i < count; i++)
            {
                writer.At(LampPosition(i, count), new Vector3(-90f, 0f, 0f));
                writer.Lathe(new[]
                {
                    new Vector2(0.034f, 0f), new Vector2(0.034f, 0.008f), new Vector2(0.031f, 0.011f),
                    new Vector2(0.027f, 0.011f), new Vector2(0.026f, 0f)
                }, 28);
            }
            kit.NewMesh("Housing", root, writer.ToMesh(kit.Assets, "LampHousing"), housing);

            writer = new ScenarioMeshWriter();
            writer.At(Vector3.zero, new Vector3(-90f, 0f, 0f));
            Vector2[] dome = new Vector2[6];
            for (int i = 0; i < dome.Length; i++)
            {
                float angle = i / (dome.Length - 1f) * Mathf.PI * 0.5f;
                dome[i] = new Vector2(Mathf.Cos(angle) * 0.0265f, Mathf.Sin(angle) * 0.014f);
            }
            dome[dome.Length - 1].x = 0f;
            writer.Lathe(dome, 24, true);
            Mesh domeMesh = writer.ToMesh(kit.Assets, "LampLens");
            Mesh haloMesh = CmvrCaveKit.Quad(kit.Assets, 0.17f);
            Material haloSource = kit.Glow("LampHalo", Color.clear, true);

            for (int i = 0; i < count; i++)
            {
                Vector3 position = LampPosition(i, count);
                lens[i] = kit.Lit("LampLens", Color.black, 0.8f, 0f);
                lens[i].EnableKeyword("_EMISSION");
                halo[i] = CmvrCaveKit.Track(kit.Assets, new Material(haloSource));
                kit.NewMesh("Lens " + (i + 1), root, domeMesh, lens[i], position + Vector3.back * 0.004f);
                haloRenderers[i] = kit.NewMesh("Halo " + (i + 1), root, haloMesh, halo[i], position + Vector3.back * 0.024f).GetComponent<Renderer>();
                numbers[i] = kit.NewText(root, (i + 1).ToString(), 0.030f, Color.white, true, TextAlignmentOptions.Center, text);
                ScenarioUiKit.PlaceText(numbers[i], position + Vector3.back * 0.027f, 0.05f, 0.05f);
            }
        }

        private static Vector3 LampPosition(int index, int count)
        {
            return new Vector3((index - (count - 1) * 0.5f) * Spacing, 0f, -0.030f);
        }

        internal const float TotalHeight = 0.11f;

        internal void SetPanelHeight(float height)
        {
            root.localPosition = new Vector3(0f, height * 0.5f + TotalHeight - BarHeight * 0.5f, 0f);
        }

        /// <summary>-1 leaves all lamps dark; the lamp count lights them all.</summary>
        internal void SetCurrent(int phaseIndex)
        {
            current = phaseIndex;
        }

        internal void Snap()
        {
            for (int i = 0; i < level.Length; i++) level[i] = i <= current ? 1f : 0f;
        }

        internal void Tick(float deltaTime, float open)
        {
            clock += deltaTime;
            float breath = 0.82f + 0.18f * Mathf.Sin(clock * 2.2f); // about one breath in 3 s
            CmvrCaveKit.SetColor(housing, new Color(0.15f, 0.165f, 0.19f) * open);
            text.SetColor("_FaceColor", new Color(1f, 1f, 1f, open));

            bool previousLit = true;
            for (int i = 0; i < level.Length; i++)
            {
                // Each lamp waits for the one before it, so they light in order.
                bool on = i <= current && previousLit;
                level[i] = Mathf.MoveTowards(level[i], on ? 1f : 0f, deltaTime * 4f);
                previousLit = level[i] > 0.7f;

                float light = level[i] * (i == current ? breath : 0.85f);
                Color color = Color.Lerp(Dark, ScenarioUiKit.AmberLight, light) * open;
                CmvrCaveKit.SetColor(lens[i], color);
                lens[i].SetColor("_EmissionColor", ScenarioUiKit.Amber * (light * open * 0.9f));
                Color glow = ScenarioUiKit.Amber;
                glow.a = light * open * (i == current ? 0.55f : 0.28f);
                CmvrCaveKit.SetColor(halo[i], glow);
                haloRenderers[i].enabled = glow.a > 0.002f; // a dark lamp needs no glow
                Color number = level[i] > 0.5f ? ScenarioUiKit.Graphite : ScenarioUiKit.Muted;
                if (numbers[i].color != number) numbers[i].color = number;
            }
        }
    }
}

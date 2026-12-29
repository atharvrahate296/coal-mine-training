using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.UI
{
    public enum ScenarioIcon { None, Tick, Cross, Warning }

    /// <summary>
    /// Colors, materials and object helpers shared by the scenario UI. Uses only shaders that are in
    /// Always Included Shaders (URP Lit, URP Unlit, URP Particles/Unlit) and the TextMeshPro default
    /// font material. Dispose destroys everything it created.
    /// </summary>
    public sealed class ScenarioUiKit : IDisposable
    {
        // Same set as Scenario 2 and the main menu.
        public static readonly Color Graphite = new Color(0.043f, 0.067f, 0.102f, 1f); // #0B111A
        public static readonly Color Raised = new Color(0.110f, 0.150f, 0.210f, 1f);
        public static readonly Color Amber = new Color(0.961f, 0.620f, 0.043f, 1f);    // #F59E0B
        public static readonly Color AmberLight = new Color(0.984f, 0.749f, 0.141f, 1f); // #FBBF24
        public static readonly Color Green = new Color(0.063f, 0.725f, 0.506f, 1f);    // #10B981
        public static readonly Color Red = new Color(0.937f, 0.267f, 0.267f, 1f);      // #EF4444
        public static readonly Color OffWhite = new Color(0.902f, 0.929f, 0.961f, 1f); // #E6EDF5
        public static readonly Color Muted = new Color(0.580f, 0.639f, 0.722f, 1f);    // #94A3B8

        /// <summary>Smallest letter size (em, in metres) that text may shrink to.</summary>
        internal const float MinTextSize = 0.026f;

        private const string GuideNote = "[confirm with guide]";

        private readonly HideFlags hideFlags;
        private readonly List<Object> assets = new List<Object>();
        /// <summary>Meshes and materials that live as long as the kit are added here.</summary>
        internal List<Object> Assets => assets;

        private readonly Mesh[] icons = new Mesh[4];
        private Texture2D dot; // shared by all glows

        // Model and frame surfaces
        internal readonly Material Metal, Steel, Dark, AmberPaint, RedPaint, GreyPaint, Rubber, Fabric, Brass, Visor, Cloth;
        internal readonly Material CoreRed, CoreBlue, ScreenGlow, Coal;
        internal readonly Material PlainText;

        /// <param name="preview">True for objects shown by an Editor window, which must never be saved.</param>
        public ScenarioUiKit(bool preview)
        {
            hideFlags = preview ? HideFlags.HideAndDontSave : HideFlags.None;

            Metal = Lit("FrameMetal", new Color(0.20f, 0.22f, 0.25f), 0.55f, 0.55f);
            Steel = Lit("Steel", new Color(0.55f, 0.57f, 0.60f), 0.6f, 0.6f);
            Dark = Lit("DarkMetal", new Color(0.09f, 0.10f, 0.12f), 0.45f, 0.4f);
            AmberPaint = Lit("AmberPaint", new Color(0.86f, 0.52f, 0.05f), 0.5f, 0f);
            RedPaint = Lit("RedPaint", new Color(0.70f, 0.10f, 0.08f), 0.5f, 0f);
            GreyPaint = Lit("GreyPaint", new Color(0.34f, 0.38f, 0.42f), 0.45f, 0f);
            Rubber = Lit("Rubber", new Color(0.055f, 0.055f, 0.06f), 0.3f, 0f);
            Fabric = Lit("StretcherFabric", new Color(0.78f, 0.27f, 0.06f), 0.15f, 0f);
            Brass = Lit("Brass", new Color(0.78f, 0.60f, 0.25f), 0.65f, 0.6f);
            Visor = Lit("Visor", new Color(0.10f, 0.20f, 0.26f), 0.9f, 0.1f);
            Cloth = Lit("Strap", new Color(0.88f, 0.86f, 0.78f), 0.1f, 0f);
            CoreRed = Lit("CoreRed", new Color(0.75f, 0.10f, 0.08f), 0.4f, 0f);
            CoreBlue = Lit("CoreBlue", new Color(0.10f, 0.28f, 0.68f), 0.4f, 0f);
            ScreenGlow = Unlit("InstrumentScreen", new Color(0.30f, 0.78f, 0.70f));
            Coal = CmvrCaveKit.Pbr(assets, "ScenarioCoal", CmvrCaveKit.LoadGeology("BandedCoal"), Color.white, 1.5f, 0.45f, 1f, false);
            PlainText = NewTextMaterial("ScenarioText");
        }

        public void Dispose()
        {
            foreach (Object asset in assets) Release(asset);
            assets.Clear();
        }

        /// <summary>Destroys a runtime object in Play and in Editor previews.</summary>
        public static void Release(Object item)
        {
            if (item == null) return;
            if (Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        // ------------------------------------------------------------------
        //  Materials
        // ------------------------------------------------------------------
        /// <param name="track">Owner of the material. The kit when left out.</param>
        internal Material Lit(string name, Color color, float smoothness, float metallic, List<Object> track = null)
        {
            Material material = NewMaterial(name, "Universal Render Pipeline/Lit", "Standard", track);
            CmvrCaveKit.SetColor(material, color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            return material;
        }

        internal Material Unlit(string name, Color color, List<Object> track = null)
        {
            Material material = NewMaterial(name, "Universal Render Pipeline/Unlit", "Sprites/Default", track);
            CmvrCaveKit.SetColor(material, color);
            return material;
        }

        /// <summary>Additive light, shaped by vertex color or by a soft dot texture.</summary>
        internal Material Glow(string name, Color color, bool softDot)
        {
            if (softDot && dot == null) dot = CmvrCaveKit.SoftDot(assets, 64, 2f);
            return CmvrCaveKit.Additive(assets, name, softDot ? dot : null, color);
        }

        /// <summary>Own copy of the font material, so that one color change fades all text using it.</summary>
        internal Material NewTextMaterial(string name)
        {
            Material material = new Material(TMP_Settings.defaultFontAsset.material) { name = name };
            return CmvrCaveKit.Track(assets, material);
        }

        private Material NewMaterial(string name, string shaderName, string fallback, List<Object> track)
        {
            Material material = new Material(CmvrCaveKit.FindShader(shaderName, fallback)) { name = name };
            return CmvrCaveKit.Track(track ?? assets, material);
        }

        /// <summary>Worn plate for the plain floor. Its textures take time to build, so only make it when it is used.</summary>
        internal Material NewFloorSurface()
        {
            // One tile is 1 m: worn plate with dark joints.
            CmvrCaveKit.Surface surface = CmvrCaveKit.MakeSurface(assets, "BayFloor", 128, 2f,
                (float u, float v, int x, int y, out float height, out Color color, out float smooth, out float metal) =>
                {
                    float wear = CmvrCaveKit.TileFbm(u, v, 4, 4, 17);
                    bool joint = Mathf.Min(u, 1f - u) < 0.012f || Mathf.Min(v, 1f - v) < 0.012f;
                    float shade = joint ? 0.03f : 0.10f + 0.07f * wear;
                    height = joint ? 0f : 0.5f + wear * 0.1f;
                    color = new Color(shade, shade * 1.03f, shade * 1.08f, 1f);
                    smooth = joint ? 0.1f : 0.35f + 0.25f * wear;
                    metal = 0f;
                });
            return CmvrCaveKit.Pbr(assets, "BayFloor", surface, Color.white, 1f, 0.5f, 0.6f, false);
        }

        // ------------------------------------------------------------------
        //  Objects
        // ------------------------------------------------------------------
        internal Transform NewObject(string name, Transform parent, Vector3 position = default)
        {
            GameObject go = new GameObject(name) { hideFlags = hideFlags };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go.transform;
        }

        internal Transform NewMesh(string name, Transform parent, Mesh mesh, Material material, Vector3 position = default)
        {
            Transform item = NewObject(name, parent, position);
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = item.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return item;
        }

        /// <summary>One mesh moved by several objects.</summary>
        /// <param name="bounds">Room for every pose, in the space of the new object's parent.</param>
        internal SkinnedMeshRenderer NewSkinnedMesh(string name, Transform parent, Mesh mesh, Material material, Transform[] bones, Bounds bounds)
        {
            SkinnedMeshRenderer renderer = NewObject(name, parent).gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.bones = bones;
            renderer.rootBone = parent;
            renderer.localBounds = bounds;
            renderer.quality = SkinQuality.Bone1;
            renderer.skinnedMotionVectors = false;
            renderer.forceMatrixRecalculationPerRender = hideFlags != HideFlags.None; // previews draw outside the normal frame
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return renderer;
        }

        /// <param name="size">Letter size (em) in metres.</param>
        internal TextMeshPro NewText(Transform parent, string text, float size, Color color, bool bold,
                                     TextAlignmentOptions alignment, Material material)
        {
            GameObject go = new GameObject("Text", typeof(RectTransform)) { hideFlags = hideFlags };
            go.transform.SetParent(parent, false);
            TextMeshPro label = go.AddComponent<TextMeshPro>();
            label.fontSharedMaterial = material;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = alignment;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.text = text;
            SetTextSize(label, size);
            return label;
        }

        /// <summary>
        /// Boxes are sized to hold the text at this size. Auto-sizing is only the last resort for text
        /// that still does not fit, and never goes below MinTextSize.
        /// </summary>
        internal static void SetTextSize(TextMeshPro label, float size)
        {
            // A 3D TextMeshPro letter is a tenth of its font size, in metres.
            label.enableAutoSizing = false; // the size only becomes the starting size while this is off
            label.fontSize = size * 10f;
            label.fontSizeMax = size * 10f;
            label.fontSizeMin = Mathf.Min(size, MinTextSize) * 10f;
            label.enableAutoSizing = true;
        }

        /// <summary>
        /// Width to give a text box inside the available width. TextMeshPro rounds the sizes it reports
        /// up to whole centimetres, so a line that ends in the last centimetre of any other width is
        /// reported as wider than its box. Whole centimetres avoid that and leave a little margin.
        /// </summary>
        internal static float FitWidth(float available)
        {
            return Mathf.Floor(available * 100f + 0.001f) / 100f;
        }

        internal static float MeasureHeight(TextMeshPro label, float width)
        {
            return label.GetPreferredValues(label.text, width, 100f).y;
        }

        /// <summary>Places the text box by its center.</summary>
        internal static void PlaceText(TextMeshPro label, Vector3 center, float width, float height)
        {
            RectTransform rect = label.rectTransform;
            rect.sizeDelta = new Vector2(width, height);
            rect.localPosition = center;
            label.ForceMeshUpdate();
        }

        /// <summary>Shows the reviewer's note in a quieter style. The wording is not changed.</summary>
        internal static string Styled(string text)
        {
            return string.IsNullOrEmpty(text)
                ? ""
                : text.Replace(GuideNote, "<size=75%><color=#94A3B8>" + GuideNote + "</color></size>");
        }

        // ------------------------------------------------------------------
        //  Icons, one unit high
        // ------------------------------------------------------------------
        internal Mesh Icon(ScenarioIcon icon)
        {
            int index = (int)icon;
            if (icons[index] != null) return icons[index];

            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            const float depth = 0.12f;
            switch (icon)
            {
                case ScenarioIcon.Tick:
                    writer.Stroke(new Vector2(-0.38f, -0.02f), new Vector2(-0.12f, -0.30f), 0.17f, depth);
                    writer.Stroke(new Vector2(-0.12f, -0.30f), new Vector2(0.38f, 0.32f), 0.17f, depth);
                    break;
                case ScenarioIcon.Cross:
                    writer.Stroke(new Vector2(-0.31f, -0.31f), new Vector2(0.31f, 0.31f), 0.17f, depth);
                    writer.Stroke(new Vector2(-0.31f, 0.31f), new Vector2(0.31f, -0.31f), 0.17f, depth);
                    break;
                case ScenarioIcon.Warning:
                    writer.Stroke(new Vector2(-0.44f, -0.36f), new Vector2(0.44f, -0.36f), 0.10f, depth);
                    writer.Stroke(new Vector2(-0.44f, -0.36f), new Vector2(0f, 0.42f), 0.10f, depth);
                    writer.Stroke(new Vector2(0.44f, -0.36f), new Vector2(0f, 0.42f), 0.10f, depth);
                    writer.Stroke(new Vector2(0f, 0.12f), new Vector2(0f, -0.08f), 0.10f, depth);
                    writer.Stroke(new Vector2(0f, -0.225f), new Vector2(0f, -0.23f), 0.10f, depth);
                    break;
            }
            icons[index] = writer.ToMesh(assets, "Icon" + icon);
            return icons[index];
        }
    }
}

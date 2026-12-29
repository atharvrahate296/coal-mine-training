using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// World-space panel built as a real object: beveled metal frame with corner bolts, inset screen,
    /// glow behind it, and content at separate depths. Call Begin, add content from top to bottom,
    /// then End, which sizes the frame to the content and shrinks the text only if it would not fit.
    /// </summary>
    public sealed class ScenarioPanel3D
    {
        public const float Width = 1.24f;
        public const float MaxHeight = 1.50f;
        public const float MinTextScale = 0.87f; // keeps the smallest text at ScenarioUiKit.MinTextSize

        private const float FrameWidth = 0.052f;
        private const float Padding = 0.040f;
        private const float ContentWidth = Width - 2f * (FrameWidth + Padding);
        private const float HeaderHeight = 0.074f;
        private const float FooterHeight = 0.058f;
        private const float EdgeClearance = 0.008f; // keeps header and footer off the accent line
        private const float SlideDistance = 0.30f;

        // Depth layers. Negative is closer to the trainee.
        private const float GlowDepth = 0.080f;
        private const float ScreenDepth = 0.030f;
        private const float TextDepth = -0.012f;
        private const float ButtonDepth = 0.004f;

        private readonly ScenarioUiKit kit;
        private readonly Transform root;
        private readonly Material frame, screen, accent, glow, bolt, text;
        private readonly Mesh boltMesh;

        // Everything below belongs to the screen on display and is replaced by the next one.
        private readonly List<Object> screenAssets = new List<Object>();
        private readonly List<ScenarioButton3D> buttons = new List<ScenarioButton3D>();
        private readonly List<Item> items = new List<Item>();
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private readonly List<Material> iconMaterials = new List<Material>();
        private readonly List<Color> iconColors = new List<Color>();
        private Transform content;
        private TextMeshPro header, footer;
        private Color accentColor;
        private Vector3 place;
        private float open = -1f;

        private sealed class Item
        {
            public TextMeshPro label;
            public float textSize, gapAfter, height;
            public ScenarioIcon icon;
            public Color color;
            public bool isButton, primary;
            public string letter, value;
            public ScenarioAction action;
            public int columns = 1, column;     // buttons that share a row
        }

        public float Height { get; private set; }
        public float TextScale { get; private set; } = 1f;
        public IReadOnlyList<ScenarioButton3D> Buttons => buttons;
        public Transform Root => root;

        internal ScenarioPanel3D(ScenarioUiKit kit, Transform parent)
        {
            this.kit = kit;
            root = kit.NewObject("Panel", parent);
            frame = kit.Lit("PanelFrame", Color.black, 0.55f, 0.55f);
            bolt = kit.Lit("PanelBolt", Color.black, 0.65f, 0.7f);
            screen = kit.Unlit("PanelScreen", Color.black);
            accent = kit.Unlit("PanelAccent", Color.black);
            glow = kit.Glow("PanelGlow", Color.clear, false);
            text = kit.NewTextMaterial("PanelText");

            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            writer.At(Vector3.zero, new Vector3(-90f, 0f, 0f)); // up becomes towards the trainee
            writer.Lathe(new[] { new Vector2(0.0175f, 0f), new Vector2(0.0175f, 0.003f), new Vector2(0.0125f, 0.004f) }, 16);
            writer.Lathe(new[]
            {
                new Vector2(0.0125f, 0.003f), new Vector2(0.0125f, 0.010f), new Vector2(0.0105f, 0.012f), new Vector2(0f, 0.012f)
            }, 6);
            boltMesh = writer.ToMesh(kit.Assets, "PanelBolt");
        }

        // ------------------------------------------------------------------
        //  Content
        // ------------------------------------------------------------------
        internal void Begin(string headerText, Color accentTint, string footerText)
        {
            Clear();
            root.gameObject.SetActive(true); // TextMeshPro can only measure text on active objects
            accentColor = accentTint;
            content = kit.NewObject("Screen", root);
            header = NewLabel(headerText, 0.030f, accentTint, true, TextAlignmentOptions.Left);
            footer = string.IsNullOrEmpty(footerText)
                ? null
                : NewLabel(footerText, 0.026f, ScenarioUiKit.Muted, false, TextAlignmentOptions.Center);
        }

        internal void Text(string value, float size, Color color, bool bold, float gapAfter = 0.028f)
        {
            items.Add(new Item
            {
                label = NewLabel(ScenarioUiKit.Styled(value), size, color, bold, TextAlignmentOptions.TopLeft),
                textSize = size,
                gapAfter = gapAfter
            });
        }

        /// <summary>Text with a solid icon to its left.</summary>
        internal void IconText(ScenarioIcon icon, string value, float size, Color color, Color textColor, bool bold, float gapAfter = 0.020f)
        {
            items.Add(new Item
            {
                label = NewLabel(ScenarioUiKit.Styled(value), size, textColor, bold, TextAlignmentOptions.TopLeft),
                textSize = size,
                gapAfter = gapAfter,
                icon = icon,
                color = color
            });
        }

        internal void Answer(string letter, string value, string optionId)
        {
            items.Add(new Item
            {
                label = NewLabel(ScenarioUiKit.Styled(value), 0.037f, ScenarioUiKit.OffWhite, false, TextAlignmentOptions.Left),
                textSize = 0.037f,
                gapAfter = 0.024f,
                isButton = true,
                letter = letter,
                value = optionId,
                action = ScenarioAction.Answer
            });
        }

        internal void Button(string value, ScenarioAction action, bool primary = true, int column = 0, int columns = 1)
        {
            Item above = items.Count > 0 ? items[items.Count - 1] : null;
            if (above != null && !above.isButton) above.gapAfter = Mathf.Max(above.gapAfter, 0.038f);
            items.Add(new Item
            {
                label = NewLabel(value, 0.042f, primary ? ScenarioUiKit.Graphite : ScenarioUiKit.OffWhite, true, TextAlignmentOptions.Center),
                textSize = 0.042f,
                isButton = true,
                primary = primary,
                action = action,
                column = column,
                columns = columns
            });
        }

        internal void End()
        {
            TextScale = 1f;
            float used = Measure(TextScale);
            while (used > MaxHeight && TextScale > MinTextScale + 0.001f)
            {
                TextScale = Mathf.Max(MinTextScale, TextScale - 0.05f);
                used = Measure(TextScale);
            }
            Height = used;
            BuildFrame();
            PlaceItems();
            open = -1f;
            SetOpen(0f);
        }

        // ------------------------------------------------------------------
        //  Motion
        // ------------------------------------------------------------------
        /// <summary>0 is hidden and set back, 1 is fully open. Colors fade from black.</summary>
        internal void SetOpen(float value)
        {
            if (Mathf.Approximately(value, open)) return;
            open = value;

            bool visible = open > 0.001f;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;

            root.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, open);
            root.localPosition = place + Vector3.forward * Mathf.Lerp(SlideDistance, 0f, open);

            CmvrCaveKit.SetColor(frame, Scaled(new Color(0.20f, 0.22f, 0.25f), open));
            CmvrCaveKit.SetColor(bolt, Scaled(new Color(0.42f, 0.44f, 0.47f), open));
            CmvrCaveKit.SetColor(screen, Scaled(ScenarioUiKit.Graphite, open));
            CmvrCaveKit.SetColor(accent, Scaled(accentColor, open));
            CmvrCaveKit.SetColor(glow, new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f * open));
            for (int i = 0; i < iconMaterials.Count; i++) CmvrCaveKit.SetColor(iconMaterials[i], Scaled(iconColors[i], open));
            text.SetColor("_FaceColor", new Color(1f, 1f, 1f, open));
        }

        /// <summary>Center of the open panel, relative to the station.</summary>
        internal void MoveTo(Vector3 position)
        {
            place = position;
            root.localPosition = place + Vector3.forward * Mathf.Lerp(SlideDistance, 0f, Mathf.Max(open, 0f));
        }

        internal void Tick(float deltaTime)
        {
            for (int i = 0; i < buttons.Count; i++) buttons[i].Tick(deltaTime, Mathf.Max(open, 0f));
        }

        /// <summary>Lists text that is larger than its box, and panels that are too tall. Empty means it fits.</summary>
        public List<string> FindLayoutProblems()
        {
            List<string> problems = new List<string>();
            if (Height > MaxHeight + 0.0005f) problems.Add("panel is " + Height.ToString("0.00") + " m high, limit " + MaxHeight.ToString("0.00"));
            foreach (TextMeshPro label in labels)
            {
                Rect box = label.rectTransform.rect;
                Vector2 needed = label.GetPreferredValues(label.text, box.width, 100f);
                if (needed.x > box.width + 0.001f || needed.y > box.height + 0.001f)
                    problems.Add("text overflows its box: \"" + label.text + "\"");
            }
            return problems;
        }

        // ------------------------------------------------------------------
        //  Layout
        // ------------------------------------------------------------------
        private float Measure(float scale)
        {
            float total = 2f * FrameWidth + 2f * Padding * 0.7f + HeaderHeight + (footer != null ? FooterHeight : 0f);
            float rowHeight = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                Item item = items[i];
                ScenarioUiKit.SetTextSize(item.label, item.textSize * scale);
                float textHeight = ScenarioUiKit.MeasureHeight(item.label, TextWidth(item)) + 0.002f;
                item.height = item.isButton ? Mathf.Max(textHeight + 0.040f, 0.096f)
                            : item.icon != ScenarioIcon.None ? Mathf.Max(textHeight, IconSize(item) * scale)
                            : textHeight;

                rowHeight = Mathf.Max(rowHeight, item.height);
                if (item.column < item.columns - 1) continue;
                total += rowHeight + (i < items.Count - 1 ? item.gapAfter * scale : 0f);
                rowHeight = 0f;
            }
            return total;
        }

        private static float ItemWidth(Item item)
        {
            const float between = 0.030f;
            return (ContentWidth - between * (item.columns - 1)) / item.columns;
        }

        private static float TextWidth(Item item)
        {
            if (item.isButton) return ScenarioButton3D.TextWidth(ItemWidth(item), item.letter != null);
            return ScenarioUiKit.FitWidth(ContentWidth - TextLeft(item));
        }

        private static float TextLeft(Item item) => item.icon != ScenarioIcon.None ? IconSize(item) + 0.022f : 0f;

        private static float IconSize(Item item) => item.textSize * 1.15f;

        private void PlaceItems()
        {
            float left = -ContentWidth * 0.5f;
            float y = Height * 0.5f - FrameWidth - HeaderHeight * 0.5f;
            float lineWidth = ScenarioUiKit.FitWidth(ContentWidth);
            Place(header, left + lineWidth * 0.5f, y - EdgeClearance, TextDepth, lineWidth, HeaderHeight - 2f * EdgeClearance);
            y -= HeaderHeight * 0.5f + Padding * 0.7f;

            foreach (Item item in items)
            {
                float center = y - item.height * 0.5f;
                float width = ItemWidth(item);
                if (item.isButton)
                {
                    float x = left + width * 0.5f + item.column * (ContentWidth - width) / Mathf.Max(1, item.columns - 1);
                    buttons.Add(new ScenarioButton3D(kit, screenAssets, content, new Vector3(x, center, ButtonDepth), width, item.height,
                        item.label, item.letter, item.action, item.value, item.primary, ButtonMaterials(), text));
                }
                else
                {
                    float textWidth = TextWidth(item);
                    Place(item.label, left + TextLeft(item) + textWidth * 0.5f, center, TextDepth, textWidth, item.height);
                    if (item.icon != ScenarioIcon.None) PlaceIcon(item, left, y);
                }
                if (item.column == item.columns - 1) y -= item.height + item.gapAfter * TextScale;
            }

            if (footer != null)
                Place(footer, 0f, -Height * 0.5f + FrameWidth + FooterHeight * 0.5f + EdgeClearance, TextDepth, lineWidth, FooterHeight - 2f * EdgeClearance);
        }

        private void PlaceIcon(Item item, float left, float top)
        {
            Material material = kit.Unlit("Icon", item.color, screenAssets);
            iconMaterials.Add(material);
            iconColors.Add(item.color);

            // Level with the first line of the text.
            float size = IconSize(item) * TextScale;
            Vector3 position = new Vector3(left + size * 0.5f, top - item.textSize * TextScale * 0.575f, TextDepth);
            kit.NewMesh("Icon", content, kit.Icon(item.icon), material, position).localScale = Vector3.one * size * 0.95f;
        }

        private void Place(TextMeshPro label, float x, float y, float z, float width, float height)
        {
            ScenarioUiKit.PlaceText(label, new Vector3(x, y, z), width, height);
        }

        private void BuildFrame()
        {
            const float radius = 0.060f;
            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            writer.Ring(Width, Height, radius, new[]
            {
                new Vector2(0.012f, 0.055f), new Vector2(0f, 0.045f), new Vector2(0f, -0.036f), new Vector2(0.010f, -0.046f),
                new Vector2(FrameWidth - 0.012f, -0.046f), new Vector2(FrameWidth, -0.030f), new Vector2(FrameWidth, ScreenDepth)
            });
            kit.NewMesh("Frame", content, writer.ToMesh(screenAssets, "PanelFrame"), frame);

            writer = new ScenarioMeshWriter();
            writer.Plate(Width - FrameWidth * 1.6f, Height - FrameWidth * 1.6f, 0.020f, 0.001f, ScreenDepth, ScreenDepth + 0.01f);
            kit.NewMesh("Screen", content, writer.ToMesh(screenAssets, "PanelScreen"), screen);

            // Accent line under the header, and one around the inside of the frame.
            writer = new ScenarioMeshWriter();
            writer.At(new Vector3(0f, Height * 0.5f - FrameWidth - HeaderHeight, 0f));
            writer.Plate(ContentWidth, 0.004f, 0.002f, 0.0005f, TextDepth + 0.006f, ScreenDepth);
            writer.At(Vector3.zero);
            writer.Ring(Width - 2f * FrameWidth, Height - 2f * FrameWidth, 0.012f, new[]
            {
                new Vector2(0f, ScreenDepth - 0.006f), new Vector2(0.004f, ScreenDepth - 0.006f), new Vector2(0.004f, ScreenDepth)
            });
            kit.NewMesh("Accent", content, writer.ToMesh(screenAssets, "PanelAccent"), accent);

            // Light spilling out behind the frame, fading to nothing.
            Color[] fade = { new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0.14f), new Color(1f, 1f, 1f, 0.5f), new Color(1f, 1f, 1f, 0.5f) };
            writer = new ScenarioMeshWriter();
            writer.Ring(Width, Height, radius, new[]
            {
                new Vector2(-0.10f, GlowDepth), new Vector2(-0.05f, GlowDepth), new Vector2(0f, GlowDepth), new Vector2(0.03f, GlowDepth)
            }, fade);
            kit.NewMesh("Glow", content, writer.ToMesh(screenAssets, "PanelGlow"), glow);

            float x = Width * 0.5f - 0.031f, y = Height * 0.5f - 0.031f;
            kit.NewMesh("Bolt", content, boltMesh, bolt, new Vector3(-x, y, -0.045f));
            kit.NewMesh("Bolt", content, boltMesh, bolt, new Vector3(x, y, -0.045f));
            kit.NewMesh("Bolt", content, boltMesh, bolt, new Vector3(-x, -y, -0.045f));
            kit.NewMesh("Bolt", content, boltMesh, bolt, new Vector3(x, -y, -0.045f));
        }

        // ------------------------------------------------------------------
        //  Per-screen objects
        // ------------------------------------------------------------------
        private TextMeshPro NewLabel(string value, float size, Color color, bool bold, TextAlignmentOptions alignment)
        {
            TextMeshPro label = kit.NewText(content, value, size, color, bold, alignment, text);
            labels.Add(label);
            return label;
        }

        private Material[] ButtonMaterials()
        {
            return new[]
            {
                kit.Lit("ButtonBody", Color.black, 0.5f, 0.1f, screenAssets), kit.Unlit("ButtonEdge", Color.black, screenAssets),
                kit.Unlit("ButtonBadge", Color.black, screenAssets), kit.Unlit("ButtonIcon", Color.black, screenAssets)
            };
        }

        internal void Clear()
        {
            if (content != null)
            {
                content.gameObject.SetActive(false);
                ScenarioUiKit.Release(content.gameObject);
                content = null;
            }
            foreach (Object asset in screenAssets) ScenarioUiKit.Release(asset);
            screenAssets.Clear();
            buttons.Clear();
            items.Clear();
            labels.Clear();
            iconMaterials.Clear();
            iconColors.Clear();
        }

        private static Color Scaled(Color color, float amount)
        {
            return new Color(color.r * amount, color.g * amount, color.b * amount, 1f);
        }
    }
}

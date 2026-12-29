using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>Lit pedestal with a slowly turning model and a name plate that keeps facing the trainee.</summary>
    public sealed class ScenarioPedestal
    {
        public const float Height = 0.66f;

        private const float TurnDegreesPerSecond = 16f;
        private const float FanDegreesPerSecond = 300f;
        private const float StartAngle = 24f;

        private readonly ScenarioUiKit kit;
        private readonly Transform root, turntable;
        private readonly TextMeshPro namePlate;
        private readonly Light lamp;
        private readonly float lampIntensity;

        // Owned by the model on display.
        private readonly List<Object> modelAssets = new List<Object>();
        private Transform model, spinning;
        private ScenarioModel shown;
        private float angle = StartAngle, fanAngle;

        public Transform Root => root;

        internal ScenarioPedestal(ScenarioUiKit kit, Transform parent)
        {
            this.kit = kit;
            root = kit.NewObject("Pedestal", parent);

            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            writer.Lathe(new[]
            {
                new Vector2(0.215f, 0f), new Vector2(0.215f, 0.025f), new Vector2(0.200f, 0.040f), new Vector2(0.160f, 0.055f),
                new Vector2(0.150f, 0.080f), new Vector2(0.150f, Height - 0.160f), new Vector2(0.170f, Height - 0.130f), new Vector2(0.262f, Height - 0.100f),
                new Vector2(0.270f, Height - 0.092f), new Vector2(0.270f, Height - 0.034f), new Vector2(0.262f, Height - 0.034f),
                new Vector2(0.262f, Height - 0.024f), new Vector2(0.270f, Height - 0.024f), new Vector2(0.270f, Height - 0.008f),
                new Vector2(0.262f, Height), new Vector2(0f, Height)
            }, 48);
            kit.NewMesh("Base", root, writer.ToMesh(kit.Assets, "PedestalBase"), kit.Metal);

            // Light strip in the groove below the top
            writer = new ScenarioMeshWriter();
            writer.Lathe(new[] { new Vector2(0.2645f, Height - 0.034f), new Vector2(0.2645f, Height - 0.024f) }, 48);
            kit.NewMesh("LightStrip", root, writer.ToMesh(kit.Assets, "PedestalStrip"), kit.Unlit("PedestalStrip", ScenarioUiKit.Amber));

            turntable = kit.NewObject("Turntable", root, new Vector3(0f, Height, 0f));

            namePlate = kit.NewText(root, "", 0.028f, ScenarioUiKit.OffWhite, true, TextAlignmentOptions.Center, kit.PlainText);
            namePlate.enableAutoSizing = true;
            namePlate.fontSizeMin = 0.18f;
            namePlate.fontSizeMax = 0.28f;
            ScenarioUiKit.PlaceText(namePlate, new Vector3(0f, Height - 0.063f, -0.276f), 0.42f, 0.05f);

            Transform lampObject = kit.NewObject("ModelLight", root, new Vector3(-0.35f, Height + 0.95f, -0.75f));
            lampObject.localRotation = Quaternion.LookRotation(new Vector3(0f, Height + 0.18f, 0f) - lampObject.localPosition);
            lamp = lampObject.gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.range = 3f;
            lamp.spotAngle = 38f;
            lamp.innerSpotAngle = 24f;
            lamp.color = new Color(1f, 0.93f, 0.82f);
            lampIntensity = 3.4f;
            lamp.intensity = lampIntensity;
            lamp.shadows = LightShadows.None;
        }

        internal void Show(ScenarioModel next)
        {
            if (model != null && shown == next) return;
            Clear();
            shown = next;
            root.gameObject.SetActive(true); // TextMeshPro only initialises on active objects
            model = kit.NewObject(next.ToString(), turntable);
            spinning = ScenarioModels.Build(next, kit, modelAssets, model);
            namePlate.text = ScenarioModels.NameOf(next);
            namePlate.ForceMeshUpdate();
        }

        internal void SetOpen(float open)
        {
            bool visible = open > 0.001f;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;
            turntable.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, open);
            lamp.intensity = lampIntensity * open;
        }

        internal void Tick(float deltaTime)
        {
            angle = Mathf.Repeat(angle + TurnDegreesPerSecond * deltaTime, 360f);
            turntable.localRotation = Quaternion.Euler(0f, angle, 0f);
            if (spinning == null) return;
            fanAngle = Mathf.Repeat(fanAngle + FanDegreesPerSecond * deltaTime, 360f);
            spinning.localRotation = Quaternion.Euler(0f, 0f, fanAngle);
        }

        internal void Clear()
        {
            if (model != null)
            {
                model.gameObject.SetActive(false);
                ScenarioUiKit.Release(model.gameObject);
            }
            model = null;
            spinning = null;
            foreach (Object asset in modelAssets) ScenarioUiKit.Release(asset);
            modelAssets.Clear();
        }
    }
}

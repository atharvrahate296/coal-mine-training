using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// The only flat UI of the scenarios: MENU, RECENTER, the aiming dot and short messages, on a
    /// screen-space canvas set up like the one in Scenario 2.
    /// </summary>
    public sealed class ScenarioOverlay : IDisposable
    {
        private readonly List<Object> assets = new List<Object>();
        private readonly GameObject root;
        private readonly RectTransform safeArea, menu, recenter;
        private readonly Sprite rounded;
        private readonly TextMeshProUGUI toast;
        private readonly CanvasGroup toastGroup;
        private Rect lastSafeArea;
        private float toastUntil = -1f;

        public ScenarioOverlay(Transform parent, Action onMenu, Action onRecenter)
        {
            root = new GameObject("ScenarioOverlay", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            rounded = RoundedSprite();

            safeArea = NewRect("SafeArea", root.transform);
            menu = NewButton("MENU", new Color(0.5f, 0.12f, 0.12f, 0.95f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(190f, 110f), onMenu);
            recenter = NewButton("RECENTER", new Color(0.055f, 0.082f, 0.125f, 0.90f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(270f, 110f), onRecenter);

            Image dot = NewImage("AimDot", safeArea.parent, new Color(1f, 1f, 1f, 0.45f));
            Pin(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f));

            Image toastPanel = NewImage("Toast", safeArea, new Color(0.043f, 0.067f, 0.102f, 0.95f));
            Pin(toastPanel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(960f, 100f));
            toastGroup = toastPanel.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toast = NewText(toastPanel.transform, "", 30f, ScenarioUiKit.AmberLight);
            Tick();
        }

        public void Dispose()
        {
            ScenarioUiKit.Release(root);
            foreach (Object asset in assets) ScenarioUiKit.Release(asset);
            assets.Clear();
        }

        /// <summary>True where a tap belongs to MENU or RECENTER and must not reach the 3D buttons.</summary>
        public bool Contains(Vector2 screenPosition)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(menu, screenPosition, null) ||
                   RectTransformUtility.RectangleContainsScreenPoint(recenter, screenPosition, null);
        }

        public void ShowToast(string message, float seconds)
        {
            toast.text = message;
            toastUntil = Time.unscaledTime + seconds;
        }

        public void Tick()
        {
            float target = Time.unscaledTime < toastUntil ? 1f : 0f;
            if (!Mathf.Approximately(toastGroup.alpha, target))
                toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, target, Time.unscaledDeltaTime * 5f);

            Rect area = Screen.safeArea;
            if (area == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafeArea = area;
            safeArea.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safeArea.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }

        private RectTransform NewButton(string text, Color color, Vector2 corner, Vector2 position, Vector2 size, Action onClick)
        {
            Image image = NewImage(text, safeArea, color);
            image.raycastTarget = true;
            Pin(image.rectTransform, corner, position, size);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener(() =>
            {
                // Otherwise Space or Enter, which confirm a 3D button, would press this one again.
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            NewText(image.transform, text, 30f, ScenarioUiKit.OffWhite);
            return image.rectTransform;
        }

        private Image NewImage(string name, Transform parent, Color color)
        {
            Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI NewText(Transform parent, string text, float size, Color color)
        {
            RectTransform rect = NewRect("Text", parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(14f, 6f);
            rect.offsetMax = new Vector2(-14f, -6f);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.color = color;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * 0.6f;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Pin(RectTransform rect, Vector2 corner, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private Sprite RoundedSprite()
        {
            const int size = 32;
            const float radius = 12f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ScenarioRounded", wrapMode = TextureWrapMode.Clamp };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - radius), 0f);
                    float alpha = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                          SpriteMeshType.FullRect, Vector4.one * 13f);
            assets.Add(sprite);
            assets.Add(texture);
            return sprite;
        }
    }
}

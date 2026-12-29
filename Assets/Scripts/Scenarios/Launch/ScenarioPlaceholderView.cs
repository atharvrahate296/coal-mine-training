using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CoalMineVR.Scenarios
{
    /// <summary>
    /// PLACEHOLDER, replaced by the 3D view in M2. A plain screen-space panel that makes the three
    /// scenarios playable and exercises every manager event. It uses uGUI because runtime OnGUI gets
    /// no input events while the project uses the Input System package only.
    /// </summary>
    public class ScenarioPlaceholderView : MonoBehaviour
    {
        private static readonly Color Panel = new Color(0.055f, 0.082f, 0.125f, 1f);  // #0E1520
        private static readonly Color Raised = new Color(0.11f, 0.15f, 0.21f, 1f);
        private static readonly Color Amber = new Color(0.961f, 0.620f, 0.043f, 1f);  // #F59E0B
        private static readonly Color Green = new Color(0.063f, 0.725f, 0.506f, 1f);  // #10B981
        private static readonly Color Red = new Color(0.937f, 0.267f, 0.267f, 1f);    // #EF4444
        private static readonly Color TextColor = new Color(0.902f, 0.929f, 0.961f, 1f);
        private static readonly Color Muted = new Color(0.580f, 0.639f, 0.722f, 1f);

        private ScenarioManagerBase manager;
        private Action exit;
        private RectTransform content;
        private TextMeshProUGUI toast;
        private Coroutine toastRoutine;

        public void Bind(ScenarioManagerBase scenarioManager, Action onExit)
        {
            manager = scenarioManager;
            exit = onExit;
            BuildCanvas();
            Label("Loading...", 34f, Muted);

            manager.DefinitionLoaded += ShowIntro;
            manager.LoadFailed += ShowLoadError;
            manager.PhaseStarted += ShowPhase;
            manager.CheckShown += ShowCheck;
            manager.FeedbackShown += ShowFeedback;
            manager.Finished += ShowResults;
        }

        private void OnDestroy()
        {
            if (manager == null) return;
            manager.DefinitionLoaded -= ShowIntro;
            manager.LoadFailed -= ShowLoadError;
            manager.PhaseStarted -= ShowPhase;
            manager.CheckShown -= ShowCheck;
            manager.FeedbackShown -= ShowFeedback;
            manager.Finished -= ShowResults;
        }

        public void ShowToast(string message, float seconds)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message, seconds));
        }

        private IEnumerator ToastRoutine(string message, float seconds)
        {
            toast.text = message;
            yield return new WaitForSecondsRealtime(seconds);
            toast.text = "";
        }

        // ------------------------------------------------------------------
        //  Screens
        // ------------------------------------------------------------------
        private void ShowIntro(ScenarioDefinition definition)
        {
            Clear();
            Label(definition.title, 48f, TextColor, FontStyles.Bold);
            Label(definition.phases.Count + " phases, " + definition.checks.Count + " questions. Pass mark " +
                  Mathf.RoundToInt(definition.passMark * 100f) + "%. A wrong answer to a critical question fails the drill.",
                  30f, Muted);
            ButtonRow("START", Amber, Panel, manager.BeginScenario);
        }

        private void ShowLoadError(string error)
        {
            Clear();
            Label("This drill could not be loaded", 40f, Red, FontStyles.Bold);
            Label(error, 28f, Muted);
            ButtonRow("MAIN MENU", Raised, TextColor, () => exit());
        }

        private void ShowPhase(ScenarioPhase phase, int index)
        {
            Clear();
            PhaseHeader(phase, index);
            Label(phase.instruction, 34f, TextColor);
            ButtonRow("CONTINUE", Amber, Panel, manager.Continue);
        }

        private void ShowCheck(ScenarioCheck check)
        {
            Clear();
            PhaseHeader(manager.CurrentPhase, manager.PhaseIndex);
            Label(check.prompt, 36f, TextColor, FontStyles.Bold);
            foreach (ScenarioCheckOption option in check.options)
            {
                string optionId = option.id;
                ButtonRow(option.text, Raised, TextColor, () => manager.AnswerCheck(check.id, optionId));
            }
        }

        private void ShowFeedback(ScenarioAnswerFeedback feedback)
        {
            Clear();
            PhaseHeader(manager.CurrentPhase, manager.PhaseIndex);
            Label(feedback.correct ? "CORRECT" : feedback.criticalError ? "CRITICAL MISTAKE" : "INCORRECT",
                  48f, feedback.correct ? Green : Red, FontStyles.Bold);
            Label(feedback.text, 34f, TextColor);
            ButtonRow("CONTINUE", Amber, Panel, manager.Continue);
        }

        private void ShowResults(ScenarioReport report)
        {
            Clear();
            Label(report.passed ? "PASS" : "FAIL", 72f, report.passed ? Green : Red, FontStyles.Bold);
            int seconds = Mathf.FloorToInt(report.durationSeconds);
            Label(report.earnedPoints + " / " + report.totalPoints + " points (" +
                  (report.percentage * 100f).ToString("0.#") + "%), pass mark " + Mathf.RoundToInt(report.passMark * 100f) +
                  "%\nTime " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00") +
                  ", critical mistakes " + report.criticalCheckIds.Count, 32f, TextColor);

            foreach (ScenarioCheckResult result in report.checkResults)
            {
                bool critical = report.criticalCheckIds.Contains(result.checkId);
                ScenarioCheck check = manager.Definition.checks.Find(item => item != null && item.id == result.checkId);
                Label((result.correct ? "CORRECT - " : critical ? "CRITICAL - " : "INCORRECT - ") + check.prompt,
                      26f, result.correct ? Green : Red);
            }

            ButtonRow("MAIN MENU", Amber, Panel, () => exit());
        }

        private void PhaseHeader(ScenarioPhase phase, int index)
        {
            Label("PHASE " + (index + 1) + " OF " + manager.Definition.phases.Count + "  -  " + phase.title,
                  28f, Amber, FontStyles.Bold);
        }

        // ------------------------------------------------------------------
        //  Widgets
        // ------------------------------------------------------------------
        private void BuildCanvas()
        {
            GameObject root = new GameObject("ScenarioPlaceholderCanvas", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            Image background = NewRect("Background", root.transform).gameObject.AddComponent<Image>();
            background.color = Panel;
            Stretch(background.rectTransform, Vector2.zero, Vector2.one, 0f);

            RectTransform safe = NewRect("SafeArea", root.transform);
            Rect area = Screen.safeArea;
            Stretch(safe, new Vector2(area.xMin / Screen.width, area.yMin / Screen.height),
                    new Vector2(area.xMax / Screen.width, area.yMax / Screen.height), 0f);

            content = NewRect("Content", safe);
            Stretch(content, new Vector2(0f, 0.09f), new Vector2(1f, 0.92f), 40f);
            AddLayout(content.gameObject, 22f, 0);

            // Header and footer stay outside "content", which is rebuilt for every screen.
            RectTransform header = NewRect("Header", safe);
            Stretch(header, new Vector2(0.68f, 0.93f), new Vector2(0.97f, 0.99f), 0f);
            NewButton(header, "MENU", Raised, TextColor, () => exit());

            toast = NewText(safe, "", 28f, Amber, FontStyles.Bold);
            toast.alignment = TextAlignmentOptions.Center;
            Stretch(toast.rectTransform, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.09f), 0f);

            TextMeshProUGUI draft = NewText(safe, "", 24f, Muted, FontStyles.Normal);
            draft.alignment = TextAlignmentOptions.Center;
            Stretch(draft.rectTransform, new Vector2(0.03f, 0.01f), new Vector2(0.97f, 0.05f), 0f);
            manager.DefinitionLoaded += definition =>
                draft.text = definition.reviewed ? "" : "Draft content - pending safety review";
        }

        private void Clear()
        {
            // Destroy waits until the end of the frame; hiding first keeps old rows out of the layout.
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                GameObject child = content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void Label(string text, float size, Color color, FontStyles style = FontStyles.Normal)
        {
            NewText(content, text, size, color, style);
        }

        private void ButtonRow(string text, Color fill, Color textColor, Action onClick)
        {
            Button button = NewButton(content, text, fill, textColor, onClick);
            button.gameObject.AddComponent<LayoutElement>().minHeight = 110f;
        }

        private static Button NewButton(Transform parent, string text, Color fill, Color textColor, Action onClick)
        {
            RectTransform rect = NewRect("Button", parent);
            Stretch(rect, Vector2.zero, Vector2.one, 0f);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = fill;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());

            // The layout group makes the button grow with long answers.
            AddLayout(rect.gameObject, 0f, 24).childAlignment = TextAnchor.MiddleCenter;
            NewText(rect, text, 30f, textColor, FontStyles.Bold);
            return button;
        }

        private static TextMeshProUGUI NewText(Transform parent, string text, float size, Color color, FontStyles style)
        {
            TextMeshProUGUI label = NewRect("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.fontStyle = style;
            label.raycastTarget = false;
            return label;
        }

        private static VerticalLayoutGroup AddLayout(GameObject go, float spacing, int padding)
        {
            VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max, float inset)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using TMPro;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// The trainee's workplace at a station: panel, phase lamps, pedestal model and lights.
    /// Builds each screen from the definition. It has no flow and no input, so ScenarioView (in Play)
    /// and the Editor preview window show exactly the same objects.
    /// </summary>
    public sealed class ScenarioUiRig : IDisposable
    {
        public const float FieldOfView = 68f;   // same as Scenarios 1 and 2
        public const float EyeHeight = 1.68f;
        public static readonly Color Background = new Color(0.02f, 0.025f, 0.03f);

        private const string DraftNotice = "Draft content - pending safety review";
        private const float SideMargin = 0.07f;
        private const float PanelBottom = 1.13f;  // above the pedestal model in portrait

        private readonly ScenarioUiKit kit;
        private readonly Transform station;
        private ScenarioLampRow lamps;
        private float aspect = 9f / 16f;

        /// <summary>Parent of every object the rig creates.</summary>
        public GameObject Root { get; }
        public ScenarioPanel3D Panel { get; }
        public ScenarioPedestal Pedestal { get; }

        /// <param name="preview">True when shown by an Editor window outside Play.</param>
        /// <param name="plainFloor">Adds a simple floor, for use without a mine environment.</param>
        public ScenarioUiRig(Transform parent, bool preview = false, bool plainFloor = true)
        {
            kit = new ScenarioUiKit(preview);
            Transform root = kit.NewObject("ScenarioUi", parent);
            Root = root.gameObject;

            if (plainFloor)
            {
                ScenarioMeshWriter writer = new ScenarioMeshWriter();
                writer.At(new Vector3(0f, 0f, 12f)).Floor(12f, 36f);
                kit.NewMesh("BayFloor", root, writer.ToMesh(kit.Assets, "BayFloor"), kit.NewFloorSurface());
            }

            station = kit.NewObject("Station", root);
            Panel = new ScenarioPanel3D(kit, station);
            Pedestal = new ScenarioPedestal(kit, station);

            // Two shadowless lights besides the one on the pedestal.
            AddLight("KeyLight", LightType.Spot, new Vector3(-0.9f, 2.9f, -0.2f), new Vector3(0f, 1.6f, 2.1f), 6.5f, new Color(1f, 0.96f, 0.90f));
            AddLight("FillLight", LightType.Point, new Vector3(1.3f, 1.2f, 0.3f), Vector3.zero, 0.9f, new Color(0.62f, 0.76f, 1f));
        }

        private void AddLight(string name, LightType type, Vector3 position, Vector3 target, float intensity, Color color)
        {
            Transform item = kit.NewObject(name, station, position);
            Light light = item.gameObject.AddComponent<Light>();
            light.type = type;
            light.range = 6f;
            if (type == LightType.Spot)
            {
                item.localRotation = Quaternion.LookRotation(target - position);
                light.spotAngle = 75f;
                light.innerSpotAngle = 40f;
            }
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
        }

        public void Dispose()
        {
            Panel.Clear();
            Pedestal.Clear();
            ScenarioUiKit.Release(Root);
            kit.Dispose();
        }

        // ------------------------------------------------------------------
        //  Placement and motion
        // ------------------------------------------------------------------
        /// <summary>Moves the whole set to a viewpoint. The panel then faces that viewpoint.</summary>
        public void PlaceAt(Vector3 eye, float yaw)
        {
            station.localPosition = new Vector3(eye.x, 0f, eye.z);
            station.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Screen width divided by height. Portrait puts the model below the panel, landscape beside it.</summary>
        public void SetAspect(float value)
        {
            aspect = Mathf.Clamp(value, 0.4f, 3f);
            Arrange();
        }

        /// <summary>Distance from the eye at which the panel fits the screen width, never closer than 2 m.</summary>
        private float PanelDistance
        {
            get
            {
                float widthAtOneMetre = 2f * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) * aspect;
                return Mathf.Max(2f, (ScenarioPanel3D.Width + SideMargin * 2f) / widthAtOneMetre);
            }
        }

        private void Arrange()
        {
            float distance = PanelDistance, half = Panel.Height * 0.5f;
            if (aspect < 1f)
            {
                Panel.MoveTo(new Vector3(0f, Mathf.Max(1.72f, PanelBottom + half), distance));
                Pedestal.Root.localPosition = new Vector3(0f, 0f, distance - 0.20f);
            }
            else
            {
                Panel.MoveTo(new Vector3(-0.40f, Mathf.Max(1.62f, 0.75f + half), distance));
                Pedestal.Root.localPosition = new Vector3(0.78f, 0f, distance + 0.10f);
            }
            if (lamps != null) lamps.SetPanelHeight(Panel.Height);
        }

        /// <summary>0 is hidden, 1 is fully open.</summary>
        public void SetOpen(float open)
        {
            Panel.SetOpen(open);
            Pedestal.SetOpen(open);
            Open = open;
        }

        public float Open { get; private set; }

        public void Tick(float deltaTime)
        {
            if (lamps != null) lamps.Tick(deltaTime, Open); // also when closed, for the last step of the fade
            if (Open <= 0f) return; // the panel and the pedestal are hidden
            Panel.Tick(deltaTime);
            Pedestal.Tick(deltaTime);
        }

        /// <summary>Finishes every movement at once, for still previews.</summary>
        public void Snap()
        {
            foreach (ScenarioButton3D button in Panel.Buttons) button.Snap();
            if (lamps != null) lamps.Snap();
            SetOpen(1f);
            Tick(0f);
            foreach (TextMeshPro label in Root.GetComponentsInChildren<TextMeshPro>()) label.ForceMeshUpdate();
        }

        // ------------------------------------------------------------------
        //  Screens
        // ------------------------------------------------------------------
        public void ShowIntro(ScenarioDefinition definition)
        {
            Begin(definition, "TRAINING DRILL", ScenarioUiKit.Amber, -1);
            Panel.Text(definition.title, 0.070f, ScenarioUiKit.OffWhite, true, 0.036f);
            Panel.Text("OBJECTIVE", 0.030f, ScenarioUiKit.AmberLight, true, 0.010f);
            Panel.Text("Work through " + definition.phases.Count + " phases and choose the correct action in each: " + PhaseNames(definition) + ".",
                       0.042f, ScenarioUiKit.OffWhite, false, 0.036f);
            Panel.Text("TO PASS", 0.030f, ScenarioUiKit.AmberLight, true, 0.010f);
            Panel.Text("Score at least " + Percent(definition.passMark) + " over " + definition.checks.Count +
                       " questions. A wrong answer to a critical question fails the drill.", 0.042f, ScenarioUiKit.OffWhite, false, 0.044f);
            Panel.Button("START", ScenarioAction.Start, true, 0, 2);
            Panel.Button(ScenarioQuality.IsLow ? "QUALITY: LOW" : "QUALITY: HIGH", ScenarioAction.Quality, false, 1, 2);
            End(definition, null, false);
        }

        public void ShowInstruction(ScenarioDefinition definition, int phaseIndex)
        {
            ScenarioPhase phase = definition.phases[phaseIndex];
            Begin(definition, PhaseHeader(definition, phaseIndex), ScenarioUiKit.Amber, phaseIndex);
            Panel.Text(phase.title, 0.066f, ScenarioUiKit.OffWhite, true, 0.030f);
            Panel.Text(phase.instruction, 0.045f, ScenarioUiKit.OffWhite, false, 0.044f);
            Panel.Button("CONTINUE", ScenarioAction.Continue);
            End(definition, phase, false);
        }

        /// <param name="options">Answers in display order. The letters follow this order, the ids do not change.</param>
        public void ShowQuestion(ScenarioDefinition definition, int phaseIndex, ScenarioCheck check, List<ScenarioCheckOption> options)
        {
            Begin(definition, PhaseHeader(definition, phaseIndex), ScenarioUiKit.Amber, phaseIndex);
            Panel.Text(check.prompt, 0.046f, ScenarioUiKit.OffWhite, true, 0.034f);
            for (int i = 0; i < options.Count; i++) Panel.Answer(((char)('A' + i)).ToString(), options[i].text, options[i].id);
            End(definition, definition.phases[phaseIndex], false);
        }

        /// <summary>Feedback for a normal answer, or the warning screen for a critical mistake.</summary>
        public void ShowFeedback(ScenarioDefinition definition, int phaseIndex, ScenarioAnswerFeedback feedback)
        {
            Color tint = feedback.correct ? ScenarioUiKit.Green : ScenarioUiKit.Red;
            Begin(definition, feedback.criticalError ? "WARNING" : PhaseHeader(definition, phaseIndex), tint, phaseIndex);

            if (feedback.criticalError)
            {
                Panel.IconText(ScenarioIcon.Warning, "CRITICAL MISTAKE", 0.074f, tint, ScenarioUiKit.OffWhite, true, 0.030f);
                Panel.Text(feedback.text, 0.043f, ScenarioUiKit.OffWhite, false, 0.032f);
                CorrectAction(feedback.check);
                Panel.Text("A critical mistake fails the drill, whatever the score. You can still go through the rest of it.",
                           0.036f, ScenarioUiKit.AmberLight, false, 0.040f);
                Panel.Button("I UNDERSTAND", ScenarioAction.Continue);
            }
            else
            {
                Panel.IconText(feedback.correct ? ScenarioIcon.Tick : ScenarioIcon.Cross, feedback.correct ? "CORRECT" : "INCORRECT",
                               0.074f, tint, ScenarioUiKit.OffWhite, true, 0.030f);
                Panel.Text(feedback.text, 0.043f, ScenarioUiKit.OffWhite, false, 0.032f);
                if (!feedback.correct) CorrectAction(feedback.check);
                Panel.Button("CONTINUE", ScenarioAction.Continue);
            }
            End(definition, definition.phases[phaseIndex], feedback.correct);
        }

        private void CorrectAction(ScenarioCheck check)
        {
            Panel.Text("CORRECT ACTION", 0.030f, ScenarioUiKit.Green, true, 0.010f);
            Panel.Text(CorrectText(check), 0.040f, ScenarioUiKit.OffWhite, false, 0.032f);
        }

        public void ShowResults(ScenarioDefinition definition, ScenarioReport report)
        {
            Color tint = report.passed ? ScenarioUiKit.Green : ScenarioUiKit.Red;
            Begin(definition, "RESULTS", tint, definition.phases.Count);

            Panel.IconText(report.passed ? ScenarioIcon.Tick : ScenarioIcon.Cross, report.passed ? "PASS" : "FAIL",
                           0.084f, tint, ScenarioUiKit.OffWhite, true, 0.012f);
            int seconds = Mathf.FloorToInt(report.durationSeconds);
            Panel.Text("Score " + report.earnedPoints + " / " + report.totalPoints + " (" + Percent(report.percentage) + "), pass mark " +
                       Percent(report.passMark) + "\nTime " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00") +
                       ", critical mistakes " + report.criticalCheckIds.Count, 0.036f, ScenarioUiKit.OffWhite, false, 0.028f);

            foreach (ScenarioCheckResult result in report.checkResults)
            {
                if (!report.criticalCheckIds.Contains(result.checkId)) continue;
                ScenarioCheck check = FindCheck(definition, result.checkId);
                Panel.IconText(ScenarioIcon.Warning, "<b><color=#EF4444>CRITICAL</color></b>  " + check.prompt +
                               "\n<b><color=#10B981>Correct action:</color></b> " + CorrectText(check),
                               0.030f, ScenarioUiKit.Red, ScenarioUiKit.OffWhite, false, 0.018f);
            }
            foreach (ScenarioCheckResult result in report.checkResults)
            {
                if (report.criticalCheckIds.Contains(result.checkId)) continue;
                Panel.IconText(result.correct ? ScenarioIcon.Tick : ScenarioIcon.Cross,
                               (result.correct ? "<b><color=#10B981>CORRECT</color></b>  " : "<b><color=#EF4444>INCORRECT</color></b>  ") +
                               FindCheck(definition, result.checkId).prompt,
                               0.030f, result.correct ? ScenarioUiKit.Green : ScenarioUiKit.Red, ScenarioUiKit.OffWhite, false, 0.016f);
            }

            Panel.Button("RETRY", ScenarioAction.Retry, true, 0, 2);
            Panel.Button("MAIN MENU", ScenarioAction.Menu, false, 1, 2);
            End(definition, null, false);
        }

        public void ShowLoadError(string message)
        {
            Panel.Begin("TRAINING DRILL", ScenarioUiKit.Red, null);
            Panel.IconText(ScenarioIcon.Warning, "This drill could not be loaded", 0.056f, ScenarioUiKit.Red, ScenarioUiKit.OffWhite, true, 0.030f);
            Panel.Text(message, 0.036f, ScenarioUiKit.Muted, false, 0.040f);
            Panel.Button("MAIN MENU", ScenarioAction.Menu);
            Panel.End();
            Pedestal.Show(ScenarioModel.AlarmPoint);
            Arrange();
        }

        // ------------------------------------------------------------------
        //  Helpers
        // ------------------------------------------------------------------
        private void Begin(ScenarioDefinition definition, string header, Color tint, int currentLamp)
        {
            Panel.Begin(header, tint, definition.reviewed ? null : DraftNotice);
            if (lamps == null) lamps = new ScenarioLampRow(kit, Panel.Root, definition.phases.Count);
            lamps.SetCurrent(currentLamp);
        }

        private void End(ScenarioDefinition definition, ScenarioPhase phase, bool answeredCorrectly)
        {
            Panel.End();
            Pedestal.Show(ScenarioModels.For(definition.id, phase != null ? phase.id : "", answeredCorrectly));
            Arrange();
        }

        private static string PhaseHeader(ScenarioDefinition definition, int phaseIndex)
        {
            return "PHASE " + (phaseIndex + 1) + " OF " + definition.phases.Count + "  |  " + definition.phases[phaseIndex].title.ToUpperInvariant();
        }

        private static string PhaseNames(ScenarioDefinition definition)
        {
            List<string> names = new List<string>();
            foreach (ScenarioPhase phase in definition.phases) names.Add(phase.title);
            return string.Join(", ", names.ToArray());
        }

        private static ScenarioCheck FindCheck(ScenarioDefinition definition, string id)
        {
            return definition.checks.Find(check => check != null && check.id == id);
        }

        private static string CorrectText(ScenarioCheck check)
        {
            return check.options.Find(option => option != null && option.id == check.correctOptionId).text;
        }

        // One decimal place, so that 74.6% is never shown as a failed 75%.
        private static string Percent(float value)
        {
            return (value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }
    }
}

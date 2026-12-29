using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace CoalMineVR.Scenarios.UI
{
    public enum ScenarioAction { Start, Continue, Answer, Retry, Menu, Quality }

    public enum ScenarioButtonState { Idle, Hover, Pressed, Disabled, Correct, Incorrect, Critical }

    /// <summary>
    /// A solid button: it rises towards the trainee on hover, sinks when pressed, and turns over to
    /// show a result with an icon and a word. The collider stays still, so hover does not flicker.
    /// </summary>
    public sealed class ScenarioButton3D
    {
        private const float TurnSeconds = 0.35f;
        private const float Front = -0.030f;   // face depth, relative to the panel's button layer
        private const float Back = 0.012f;
        private const float BadgeSize = 0.072f;
        private const float AnswerTextLeft = 0.115f;
        private const float Padding = 0.026f;

        public readonly ScenarioAction Action;
        /// <summary>Option id for answers, otherwise null.</summary>
        public readonly string Value;
        public readonly Collider Collider;

        private readonly bool answer, primary;
        private readonly Transform root, pivot, badge, resultIcon;
        private readonly GameObject resultFace;
        private readonly TextMeshPro label, letter, resultLabel;
        private readonly Material body, edge, badgeFill, iconFill;
        private readonly MeshFilter resultIconMesh;
        private readonly ScenarioUiKit kit;

        private Color bodyColor, edgeColor;
        private float depth, turn = 1f;
        private bool turnedOver;

        public ScenarioButtonState State { get; private set; } = ScenarioButtonState.Idle;

        internal ScenarioButton3D(ScenarioUiKit kit, List<Object> track, Transform parent, Vector3 center, float width, float height,
                                  TextMeshPro label, string letterText, ScenarioAction action, string value, bool primary,
                                  Material[] materials, Material textMaterial)
        {
            this.kit = kit;
            this.label = label;
            this.primary = primary;
            Action = action;
            Value = value;
            answer = letterText != null;
            body = materials[0];
            edge = materials[1];
            badgeFill = materials[2];
            iconFill = materials[3];

            root = kit.NewObject("Button " + (value ?? action.ToString()), parent, center);
            BoxCollider box = root.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(width, height, 0.05f);
            Collider = box;
            pivot = kit.NewObject("Body", root);

            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            writer.Plate(width, height, 0.022f, 0.008f, Front, Back, true);
            kit.NewMesh("Plate", pivot, writer.ToMesh(track, "ButtonPlate"), body);

            writer = new ScenarioMeshWriter();
            writer.Ring(width, height, 0.022f, new[]
            {
                new Vector2(-0.006f, 0.006f), new Vector2(-0.006f, -0.010f), new Vector2(0f, -0.013f)
            });
            kit.NewMesh("Edge", pivot, writer.ToMesh(track, "ButtonEdge"), edge);

            label.transform.SetParent(pivot, false);
            float textWidth = TextWidth(width, answer);
            float textCenter = answer ? -width * 0.5f + AnswerTextLeft + textWidth * 0.5f : 0f;
            ScenarioUiKit.PlaceText(label, new Vector3(textCenter, 0f, Front - 0.004f), textWidth, height);

            if (answer)
            {
                badge = kit.NewObject("Badge", pivot, new Vector3(-width * 0.5f + AnswerTextLeft * 0.5f + 0.002f, 0f, Front));
                writer = new ScenarioMeshWriter();
                writer.Plate(BadgeSize, BadgeSize, 0.014f, 0.004f, -0.010f, 0f);
                kit.NewMesh("Plate", badge, writer.ToMesh(track, "ButtonBadge"), badgeFill);
                letter = kit.NewText(badge, letterText, 0.042f, ScenarioUiKit.OffWhite, true, TextAlignmentOptions.Center, textMaterial);
                ScenarioUiKit.PlaceText(letter, new Vector3(0f, 0f, -0.014f), BadgeSize, BadgeSize);

                // Shown after the button turns over.
                Transform face = kit.NewObject("Result", pivot);
                resultFace = face.gameObject;
                resultIcon = kit.NewMesh("Icon", face, kit.Icon(ScenarioIcon.Tick), iconFill, new Vector3(-0.235f, 0f, Front - 0.002f));
                resultIcon.localScale = Vector3.one * 0.066f;
                resultIconMesh = resultIcon.GetComponent<MeshFilter>();
                resultLabel = kit.NewText(face, "", 0.046f, ScenarioUiKit.OffWhite, true, TextAlignmentOptions.Left, textMaterial);
                ScenarioUiKit.PlaceText(resultLabel, new Vector3(0.09f, 0f, Front - 0.004f), 0.54f, height);
                resultFace.SetActive(false);
            }

            StateColors(out bodyColor, out edgeColor);
        }

        /// <summary>Width of the text box on a button of this width.</summary>
        internal static float TextWidth(float width, bool answer)
        {
            return ScenarioUiKit.FitWidth(width - (answer ? AnswerTextLeft : Padding) - Padding);
        }

        public bool Selectable => State == ScenarioButtonState.Idle || State == ScenarioButtonState.Hover;

        public void SetState(ScenarioButtonState state)
        {
            if (State == state) return;
            State = state;
            if (IsResult && resultFace != null && !turnedOver) turn = 0f;
        }

        private bool IsResult => State == ScenarioButtonState.Correct || State == ScenarioButtonState.Incorrect ||
                                 State == ScenarioButtonState.Critical;

        /// <summary>Jumps to the end of every movement. Used by the Editor preview.</summary>
        internal void Snap()
        {
            depth = TargetDepth;
            turn = 1f;
            if (IsResult) ShowResultFace();
            StateColors(out bodyColor, out edgeColor);
        }

        /// <param name="open">Panel openness, 0 to 1. Colors fade with it.</param>
        internal void Tick(float deltaTime, float open)
        {
            float blend = 1f - Mathf.Exp(-16f * deltaTime);
            depth = Mathf.Lerp(depth, TargetDepth, blend);

            float angle = 0f;
            if (turn < 1f)
            {
                turn = Mathf.Min(1f, turn + deltaTime / TurnSeconds);
                float eased = Mathf.SmoothStep(0f, 1f, turn);
                if (eased >= 0.5f) ShowResultFace();
                // The second half continues from the other side, so the new face arrives upright.
                angle = eased < 0.5f ? eased * 180f : eased * 180f - 180f;
            }

            pivot.localPosition = new Vector3(0f, 0f, depth);
            pivot.localRotation = Quaternion.Euler(angle, 0f, 0f);

            Color targetBody, targetEdge;
            StateColors(out targetBody, out targetEdge);
            bodyColor = Color.Lerp(bodyColor, targetBody, blend);
            edgeColor = Color.Lerp(edgeColor, targetEdge, blend);
            CmvrCaveKit.SetColor(body, Faded(bodyColor, open));
            CmvrCaveKit.SetColor(edge, Faded(edgeColor, open));
            if (!answer) return;
            CmvrCaveKit.SetColor(badgeFill, Faded(Color.Lerp(ScenarioUiKit.Graphite, targetEdge, 0.25f), open));
            CmvrCaveKit.SetColor(iconFill, Faded(ScenarioUiKit.OffWhite, open));
        }

        private float TargetDepth
        {
            get
            {
                switch (State)
                {
                    case ScenarioButtonState.Hover: return -0.022f;
                    case ScenarioButtonState.Pressed: return 0.016f;
                    case ScenarioButtonState.Disabled: return 0.010f;
                    default: return 0f;
                }
            }
        }

        private void ShowResultFace()
        {
            if (turnedOver || resultFace == null) return;
            turnedOver = true;
            label.gameObject.SetActive(false);
            badge.gameObject.SetActive(false);
            resultFace.SetActive(true);

            bool correct = State == ScenarioButtonState.Correct;
            bool critical = State == ScenarioButtonState.Critical;
            resultIconMesh.sharedMesh = kit.Icon(correct ? ScenarioIcon.Tick : critical ? ScenarioIcon.Warning : ScenarioIcon.Cross);
            resultLabel.text = correct ? "CORRECT" : critical ? "CRITICAL MISTAKE" : "INCORRECT";
            resultLabel.ForceMeshUpdate();
        }

        private void StateColors(out Color bodyTarget, out Color edgeTarget)
        {
            Color idle = primary ? new Color(0.86f, 0.52f, 0.04f) : ScenarioUiKit.Raised;
            bodyTarget = idle;
            edgeTarget = primary ? new Color(0.42f, 0.26f, 0.03f) : new Color(0.20f, 0.25f, 0.32f);
            switch (State)
            {
                case ScenarioButtonState.Hover:
                    bodyTarget = primary ? ScenarioUiKit.AmberLight : new Color(0.17f, 0.22f, 0.30f);
                    edgeTarget = primary ? ScenarioUiKit.OffWhite : ScenarioUiKit.Amber;
                    break;
                case ScenarioButtonState.Pressed:
                    bodyTarget = idle * 0.8f;
                    edgeTarget = ScenarioUiKit.AmberLight;
                    break;
                case ScenarioButtonState.Disabled:
                    bodyTarget = idle * 0.55f;
                    edgeTarget = ScenarioUiKit.Graphite;
                    break;
                case ScenarioButtonState.Correct:
                    bodyTarget = new Color(0.02f, 0.34f, 0.23f);
                    edgeTarget = ScenarioUiKit.Green;
                    break;
                case ScenarioButtonState.Incorrect:
                case ScenarioButtonState.Critical:
                    bodyTarget = new Color(0.44f, 0.08f, 0.08f);
                    edgeTarget = ScenarioUiKit.Red;
                    break;
            }
        }

        private static Color Faded(Color color, float open)
        {
            return new Color(color.r * open, color.g * open, color.b * open, 1f);
        }
    }
}

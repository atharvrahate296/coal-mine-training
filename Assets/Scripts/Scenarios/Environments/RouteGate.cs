using UnityEngine;
using TMPro;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Two barrier arms across the roadway and a lit sign above them. The state is shown by the arms, by
    /// an icon and by words, never by color alone.
    /// </summary>
    internal sealed class RouteGate
    {
        private const float PivotX = 1.72f, PivotY = 1.02f, ArmLength = 1.62f;
        private const float RaisedDegrees = 84f, DegreesPerSecond = 75f;
        private static readonly Vector3 SignCenter = new Vector3(0f, 2.72f, 0f);

        private readonly ScenarioUiKit kit;
        private readonly Transform left, right;
        private readonly TextMeshPro label;
        private readonly MeshFilter icon;
        private readonly Material iconColor;
        private RouteStatus shown;
        private float angle = RaisedDegrees;

        public RouteGate(ScenarioUiKit kit, MineTunnel tunnel, Transform root, float z)
        {
            this.kit = kit;
            Transform gate = kit.NewObject("RouteGate", root, new Vector3(0f, 0f, z));

            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 foot = new Vector3(side * PivotX, 0f, z);
                tunnel.Paint(ScenarioUiKit.Graphite, foot + Vector3.up * 0.02f).Box(0.26f, 0.08f, 0.26f, 0.01f);
                tunnel.Paint(ScenarioUiKit.Amber, foot + Vector3.up * 0.56f).Box(0.11f, 1.08f, 0.11f, 0.012f);
            }

            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            const int stripes = 6;
            for (int i = 0; i < stripes; i++)
            {
                Color color = i % 2 == 0 ? ScenarioUiKit.Red : ScenarioUiKit.OffWhite;
                MineTunnel.Paint(writer, color, new Vector3((i + 0.5f) * ArmLength / stripes, 0f, -0.075f)).Box(ArmLength / stripes, 0.10f, 0.03f, 0.004f);
            }
            MineTunnel.Paint(writer, ScenarioUiKit.Graphite, new Vector3(-0.10f, 0f, -0.075f)).Box(0.20f, 0.16f, 0.05f, 0.008f);
            Mesh arm = writer.ToMesh(kit.Assets, "BarrierArm");
            left = kit.NewMesh("ArmLeft", gate, arm, tunnel.Painted, new Vector3(-PivotX, PivotY, 0f));
            right = kit.NewMesh("ArmRight", gate, arm, tunnel.Painted, new Vector3(PivotX, PivotY, 0f));

            tunnel.HangingBoard(SignCenter + Vector3.forward * z, 1.34f, 0.34f);
            iconColor = kit.Unlit("RouteIcon", ScenarioUiKit.Green);
            Transform iconObject = kit.NewMesh("Icon", gate, kit.Icon(ScenarioIcon.Tick), iconColor, SignCenter + new Vector3(-0.50f, 0f, -0.033f));
            iconObject.localScale = Vector3.one * 0.19f;
            icon = iconObject.GetComponent<MeshFilter>();
            label = kit.NewText(gate, "", 0.115f, ScenarioUiKit.OffWhite, true, TextAlignmentOptions.Left, kit.PlainText);
            ScenarioUiKit.PlaceText(label, SignCenter + new Vector3(0.13f, 0f, -0.034f), 0.98f, 0.24f);

            shown = RouteStatus.Closed;
            Show(RouteStatus.Clear);
            Pose();
        }

        public void Show(RouteStatus status)
        {
            if (status == shown) return;
            shown = status;
            label.text = status == RouteStatus.Clear ? "ROUTE CLEAR" : status == RouteStatus.Caution ? "CAUTION" : "ROUTE CLOSED";
            label.color = StatusLamps.ColorOf(status);
            label.ForceMeshUpdate();
            icon.sharedMesh = kit.Icon(status == RouteStatus.Clear ? ScenarioIcon.Tick : status == RouteStatus.Caution ? ScenarioIcon.Warning : ScenarioIcon.Cross);
            CmvrCaveKit.SetColor(iconColor, StatusLamps.ColorOf(status));
        }

        public void Tick(float deltaTime)
        {
            float target = shown == RouteStatus.Closed ? 0f : RaisedDegrees;
            if (Mathf.Approximately(angle, target)) return;
            angle = Mathf.MoveTowards(angle, target, DegreesPerSecond * deltaTime);
            Pose();
        }

        private void Pose()
        {
            float eased = Mathf.SmoothStep(0f, RaisedDegrees, angle / RaisedDegrees);
            left.localRotation = Quaternion.Euler(0f, 0f, eased);
            right.localRotation = Quaternion.Euler(0f, 0f, 180f - eased);
        }
    }
}

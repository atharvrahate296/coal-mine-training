using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace CoalMineVR.Scenarios.UI
{
    public enum ScenarioModel
    {
        FanStopped, FanRunning, GasDetector, AlarmPoint, TrailingCable,
        IsolatorOn, IsolatorOff, IsolatorLocked, BreathingSet, Stretcher
    }

    /// <summary>
    /// Pedestal models. The gas detector uses the existing MineHardware meshes and the rock on the
    /// cable uses the existing coal texture; the others have no model in the project and are built here.
    /// All fit in a cylinder of radius 0.28 m and height 0.42 m standing on y = 0.
    /// </summary>
    internal static class ScenarioModels
    {
        /// <summary>
        /// Which model belongs to a phase. After a correct answer some models change, for example the
        /// lock appears only then, so that the model never gives the answer away.
        /// </summary>
        public static ScenarioModel For(string scenarioId, string phaseId, bool answeredCorrectly)
        {
            switch (scenarioId + "/" + phaseId)
            {
                case "vent_failure/detect": return ScenarioModel.FanStopped;
                case "vent_failure/assess": return ScenarioModel.GasDetector;
                case "vent_failure/respond": return ScenarioModel.AlarmPoint;
                case "vent_failure/restore": return answeredCorrectly ? ScenarioModel.FanRunning : ScenarioModel.FanStopped;
                case "electrical_fault/isolate": return answeredCorrectly ? ScenarioModel.IsolatorOff : ScenarioModel.IsolatorOn;
                case "electrical_fault/secure": return answeredCorrectly ? ScenarioModel.IsolatorLocked : ScenarioModel.IsolatorOff;
                case "electrical_fault/debrief": return answeredCorrectly ? ScenarioModel.IsolatorLocked : ScenarioModel.TrailingCable;
                case "rescue_team/approach": return ScenarioModel.GasDetector;
                case "rescue_team/locate":
                case "rescue_team/evacuate": return ScenarioModel.Stretcher;
            }
            switch (scenarioId)
            {
                case "electrical_fault": return ScenarioModel.TrailingCable;
                case "rescue_team": return ScenarioModel.BreathingSet;
                default: return ScenarioModel.FanRunning;
            }
        }

        public static string NameOf(ScenarioModel model)
        {
            switch (model)
            {
                case ScenarioModel.FanStopped: return "MINE FAN - STOPPED";
                case ScenarioModel.FanRunning: return "MINE FAN - RUNNING";
                case ScenarioModel.GasDetector: return "GAS DETECTOR";
                case ScenarioModel.AlarmPoint: return "ALARM POINT";
                case ScenarioModel.TrailingCable: return "DAMAGED CABLE";
                case ScenarioModel.IsolatorOn: return "ISOLATOR - ON";
                case ScenarioModel.IsolatorOff: return "ISOLATOR - OFF";
                case ScenarioModel.IsolatorLocked: return "ISOLATOR - LOCKED AND TAGGED";
                case ScenarioModel.BreathingSet: return "BREATHING APPARATUS";
                default: return "STRETCHER";
            }
        }

        /// <summary>Builds a model under parent. Returns the part that spins about its Z axis, or null.</summary>
        public static Transform Build(ScenarioModel model, ScenarioUiKit kit, List<Object> track, Transform parent)
        {
            Parts parts = new Parts(kit, track, parent);
            Transform spinning = null;
            switch (model)
            {
                case ScenarioModel.FanStopped:
                case ScenarioModel.FanRunning: spinning = Fan(parts, kit, track, parent); break;
                case ScenarioModel.GasDetector: GasDetector(parts, kit, parent); break;
                case ScenarioModel.AlarmPoint: AlarmPoint(parts, kit, parent); break;
                case ScenarioModel.TrailingCable: TrailingCable(parts, kit, track, parent); break;
                case ScenarioModel.IsolatorOn: Isolator(parts, kit, parent, true, false); break;
                case ScenarioModel.IsolatorOff: Isolator(parts, kit, parent, false, false); break;
                case ScenarioModel.IsolatorLocked: Isolator(parts, kit, parent, false, true); break;
                case ScenarioModel.BreathingSet: BreathingSet(parts, kit); break;
                case ScenarioModel.Stretcher: Stretcher(parts, kit); break;
            }
            parts.Commit(model.ToString());
            return model == ScenarioModel.FanRunning ? spinning : null;
        }

        /// <summary>Collects shapes by material, so that a model is one mesh per material.</summary>
        private sealed class Parts
        {
            private readonly ScenarioUiKit kit;
            private readonly List<Object> track;
            private readonly Transform parent;
            private readonly Dictionary<Material, ScenarioMeshWriter> writers = new Dictionary<Material, ScenarioMeshWriter>();

            public Parts(ScenarioUiKit kit, List<Object> track, Transform parent)
            {
                this.kit = kit;
                this.track = track;
                this.parent = parent;
            }

            public ScenarioMeshWriter In(Material material, Vector3 position = default, Vector3 euler = default, float scale = 1f)
            {
                ScenarioMeshWriter writer;
                if (!writers.TryGetValue(material, out writer))
                {
                    writer = new ScenarioMeshWriter();
                    writers.Add(material, writer);
                }
                return writer.At(position, euler, scale);
            }

            public void Commit(string name)
            {
                foreach (KeyValuePair<Material, ScenarioMeshWriter> pair in writers)
                    kit.NewMesh(name + " " + pair.Key.name, parent, pair.Value.ToMesh(track, name + "_" + pair.Key.name), pair.Key);
            }
        }

        private static readonly Vector3 FaceTrainee = new Vector3(-90f, 0f, 0f); // turned parts: up becomes -Z

        private static Vector2 P(float radius, float height) => new Vector2(radius, height);

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static void Label(ScenarioUiKit kit, Transform parent, string text, float size, Color color, Vector3 center, float width)
        {
            TextMeshPro label = kit.NewText(parent, text, size, color, true, TextAlignmentOptions.Center, kit.PlainText);
            ScenarioUiKit.PlaceText(label, center, width, size * 2.6f);
        }

        // ------------------------------------------------------------------
        //  Ventilation fan
        // ------------------------------------------------------------------
        private static Transform Fan(Parts parts, ScenarioUiKit kit, List<Object> track, Transform parent)
        {
            Vector3 center = V(0f, 0.215f, 0f);

            // Casing with a flange at each end; turned about the fan axis.
            parts.In(kit.AmberPaint, center, FaceTrainee).Lathe(new[]
            {
                P(0.174f, -0.085f), P(0.200f, -0.085f), P(0.200f, -0.073f), P(0.180f, -0.070f), P(0.180f, 0.070f), P(0.200f, 0.073f),
                P(0.200f, 0.085f), P(0.176f, 0.085f), P(0.169f, 0.062f), P(0.169f, -0.070f), P(0.174f, -0.085f)
            }, 40);
            for (int i = 0; i < 12; i++)
            {
                float angle = (i + 0.5f) / 12f * Mathf.PI * 2f;
                Vector3 bolt = center + V(Mathf.Cos(angle) * 0.191f, Mathf.Sin(angle) * 0.191f, -0.085f);
                parts.In(kit.Steel, bolt, FaceTrainee).Lathe(new[] { P(0.0055f, 0f), P(0.0055f, 0.005f), P(0f, 0.005f) }, 6);
            }

            // Motor and its supports, behind the blades.
            parts.In(kit.Dark, center, FaceTrainee).Lathe(new[]
            {
                P(0f, -0.082f), P(0.040f, -0.078f), P(0.050f, -0.066f), P(0.050f, -0.012f), P(0f, -0.012f)
            }, 24);
            for (int i = 0; i < 4; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 0.5f;
                Vector3 direction = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                parts.In(kit.Dark, center).Tube(new[] { direction * 0.045f + V(0f, 0f, 0.045f), direction * 0.172f + V(0f, 0f, 0.045f) }, 0.007f, 6);
            }

            // Wire guard at the inlet.
            for (int ring = 1; ring <= 4; ring++) parts.In(kit.Steel, center).Tube(Circle(ring * 0.042f, -0.083f, 32), 0.0022f, 5, true);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                Vector3 direction = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                parts.In(kit.Steel, center).Tube(new[] { direction * 0.042f + V(0f, 0f, -0.083f), direction * 0.176f + V(0f, 0f, -0.083f) }, 0.0022f, 5);
            }

            // Stand and terminal box.
            parts.In(kit.Dark, V(0f, 0.008f, -0.055f)).Box(0.30f, 0.016f, 0.034f, 0.003f);
            parts.In(kit.Dark, V(0f, 0.008f, 0.055f)).Box(0.30f, 0.016f, 0.034f, 0.003f);
            foreach (float x in new[] { -0.105f, 0.105f })
                foreach (float z in new[] { -0.055f, 0.055f })
                    parts.In(kit.Dark, V(x, 0.040f, z)).Box(0.024f, 0.060f, 0.022f, 0.003f);
            parts.In(kit.GreyPaint, V(0.128f, 0.372f, 0f), V(0f, 0f, -45f)).Box(0.060f, 0.030f, 0.070f, 0.004f);

            // Rotor: nose and seven twisted blades.
            Transform rotor = kit.NewObject("Rotor", parent, center);
            ScenarioMeshWriter writer = new ScenarioMeshWriter();
            writer.At(Vector3.zero, FaceTrainee).Lathe(new[]
            {
                P(0.052f, -0.010f), P(0.052f, 0.022f), P(0.047f, 0.038f), P(0.034f, 0.052f), P(0.016f, 0.060f), P(0f, 0.062f)
            }, 24, true);
            const int blades = 7;
            for (int i = 0; i < blades; i++)
            {
                writer.At(Vector3.zero, V(0f, 0f, i * 360f / blades));
                List<Vector3[]> sections = new List<Vector3[]>();
                for (int s = 0; s <= 5; s++)
                {
                    float along = s / 5f;
                    float pitch = Mathf.Lerp(52f, 24f, along) * Mathf.Deg2Rad;
                    float chord = Mathf.Lerp(0.052f, 0.078f, along);
                    Vector3 across = V(0f, Mathf.Cos(pitch), Mathf.Sin(pitch));
                    Vector3 normal = V(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch));
                    Vector3 middle = V(Mathf.Lerp(0.046f, 0.162f, along), 0f, -0.004f);
                    float thick = Mathf.Lerp(0.0050f, 0.0028f, along);
                    sections.Add(new[]
                    {
                        middle - across * chord * 0.5f, middle - across * chord * 0.2f + normal * thick, middle + across * chord * 0.2f + normal * thick,
                        middle + across * chord * 0.5f, middle + across * chord * 0.2f - normal * thick * 0.4f, middle - across * chord * 0.2f - normal * thick * 0.4f
                    });
                }
                writer.Loft(sections);
            }
            kit.NewMesh("Blades", rotor, writer.ToMesh(track, "FanRotor"), kit.Steel);
            return rotor;
        }

        private static List<Vector3> Circle(float radius, float z, int points)
        {
            List<Vector3> path = new List<Vector3>(points);
            for (int i = 0; i < points; i++)
            {
                float angle = (float)i / points * Mathf.PI * 2f;
                path.Add(V(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z));
            }
            return path;
        }

        // ------------------------------------------------------------------
        //  Gas detector: existing MineHardware meshes, enlarged
        // ------------------------------------------------------------------
        private static void GasDetector(Parts parts, ScenarioUiKit kit, Transform parent)
        {
            const float scale = 2.4f;
            Vector3 origin = V(0f, 0.079f * scale + 0.020f, 0f); // the housing reaches 0.079 below its origin
            float front = -0.020f * scale;

            Existing("DetectorHousing", kit, parent, kit.AmberPaint, origin, scale);
            Existing("FlexibleProbe", kit, parent, kit.Dark, origin, scale);
            for (int i = -1; i <= 1; i++)
                Existing("DetectorKey", kit, parent, kit.Dark, origin + V(i * 0.026f, -0.050f, -0.0355f), 1.1f);

            parts.In(kit.Dark, V(0f, 0.012f, 0f)).Box(0.20f, 0.024f, 0.14f, 0.004f);
            parts.In(kit.Dark, origin + V(0f, 0.076f, front)).Plate(0.118f, 0.088f, 0.012f, 0.003f, -0.006f, 0.004f);
            parts.In(kit.ScreenGlow, origin + V(0f, 0.076f, front)).Plate(0.100f, 0.070f, 0.006f, 0.0005f, -0.0068f, -0.005f);
            // Level bars instead of readings, because no gas values are approved for this content.
            for (int i = 0; i < 4; i++)
            {
                float height = 0.010f + i * 0.008f;
                parts.In(kit.Dark, origin + V(-0.030f + i * 0.020f, 0.052f + height * 0.5f, front)).Plate(0.013f, height, 0.002f, 0.0004f, -0.0080f, -0.0066f);
            }
            Label(kit, parent, "GAS", 0.022f, ScenarioUiKit.Graphite, origin + V(0f, 0.099f, front - 0.0095f), 0.09f);
        }

        private static void Existing(string model, ScenarioUiKit kit, Transform parent, Material material, Vector3 position, float scale)
        {
            GameObject source = Resources.Load<GameObject>("MineHardware/" + model);
            MeshFilter filter = source != null ? source.GetComponentInChildren<MeshFilter>() : null;
            if (filter == null)
            {
                Debug.LogWarning("[ScenarioModels] Model not found: MineHardware/" + model);
                return;
            }
            kit.NewMesh(model, parent, filter.sharedMesh, material, position).localScale = Vector3.one * scale;
        }

        // ------------------------------------------------------------------
        //  Alarm point
        // ------------------------------------------------------------------
        private static void AlarmPoint(Parts parts, ScenarioUiKit kit, Transform parent)
        {
            parts.In(kit.Dark, V(0f, 0.010f, 0f)).Box(0.26f, 0.020f, 0.18f, 0.004f);
            parts.In(kit.Dark, V(0f, 0.045f, 0.030f)).Box(0.060f, 0.060f, 0.050f, 0.003f);
            parts.In(kit.RedPaint, V(0f, 0.180f, 0.020f)).Box(0.200f, 0.220f, 0.080f, 0.008f);

            // Horn
            parts.In(kit.GreyPaint, V(0f, 0.206f, -0.020f), FaceTrainee, 0.8f).Lathe(new[]
            {
                P(0.020f, 0f), P(0.022f, 0.022f), P(0.030f, 0.042f), P(0.046f, 0.060f), P(0.060f, 0.068f), P(0.060f, 0.072f),
                P(0.043f, 0.062f), P(0.026f, 0.042f), P(0.016f, 0.012f), P(0f, 0.012f)
            }, 28);

            // Call button in a guard ring
            parts.In(kit.Dark, V(0f, 0.112f, -0.020f), FaceTrainee).Lathe(new[]
            {
                P(0.034f, 0f), P(0.034f, 0.014f), P(0.030f, 0.017f), P(0.026f, 0.014f), P(0.026f, 0f)
            }, 24);
            parts.In(kit.AmberPaint, V(0f, 0.112f, -0.020f), FaceTrainee).Lathe(new[] { P(0.022f, 0f), P(0.022f, 0.010f), P(0.018f, 0.014f), P(0f, 0.016f) }, 24);

            // Beacon: base, lens and cage
            parts.In(kit.Dark, V(0f, 0.290f, 0.020f)).Lathe(new[] { P(0.050f, 0f), P(0.050f, 0.016f), P(0.044f, 0.022f), P(0f, 0.022f) }, 24);
            parts.In(kit.AmberPaint, V(0f, 0.312f, 0.020f)).Lathe(new[]
            {
                P(0.036f, 0f), P(0.036f, 0.034f), P(0.032f, 0.050f), P(0.020f, 0.061f), P(0f, 0.065f)
            }, 24, true);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 side = V(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                parts.In(kit.Steel, V(0f, 0.310f, 0.020f)).Tube(new[]
                {
                    side * 0.043f, side * 0.043f + V(0f, 0.045f, 0f), side * 0.030f + V(0f, 0.066f, 0f), side * 0.004f + V(0f, 0.073f, 0f)
                }, 0.0028f, 6);
            }

            parts.In(kit.Dark, V(0.115f, 0.110f, 0.020f), V(0f, 0f, -90f)).Lathe(new[] { P(0.016f, -0.016f), P(0.016f, 0.010f), P(0.011f, 0.014f), P(0f, 0.014f) }, 8);
            parts.In(kit.Rubber).Tube(new[] { V(0.120f, 0.110f, 0.020f), V(0.150f, 0.105f, 0.020f), V(0.162f, 0.075f, 0.022f), V(0.160f, 0.030f, 0.030f), V(0.150f, 0.010f, 0.050f) }, 0.009f, 8);
            Label(kit, parent, "ALARM", 0.026f, ScenarioUiKit.OffWhite, V(0f, 0.270f, -0.0225f), 0.18f);
        }

        // ------------------------------------------------------------------
        //  Damaged trailing cable under a fallen rock
        // ------------------------------------------------------------------
        private static void TrailingCable(Parts parts, ScenarioUiKit kit, List<Object> track, Transform parent)
        {
            const float radius = 0.021f;

            // Spare turns at the back, then the run across the front with the outer cover torn open.
            for (int turn = 0; turn < 3; turn++)
            {
                List<Vector3> loop = new List<Vector3>();
                for (int i = 0; i < 28; i++)
                {
                    float angle = i / 28f * Mathf.PI * 2f;
                    float r = 0.118f - turn * 0.004f;
                    loop.Add(V(Mathf.Cos(angle) * r - 0.030f + turn * 0.006f, radius + turn * 0.040f, Mathf.Sin(angle) * r + 0.075f));
                }
                parts.In(kit.Rubber).Tube(loop, radius, 12, true);
            }
            parts.In(kit.Rubber).Tube(new[] { V(-0.240f, radius, -0.060f), V(-0.200f, radius, -0.095f), V(-0.150f, radius, -0.115f), V(-0.105f, radius, -0.120f) }, radius, 12);
            parts.In(kit.Rubber).Tube(new[] { V(-0.015f, radius, -0.120f), V(0.050f, radius, -0.120f), V(0.130f, radius, -0.112f), V(0.190f, radius, -0.095f), V(0.235f, radius, -0.065f) }, radius, 12);

            Core(parts, kit.CoreRed, V(-0.120f, 0.030f, -0.120f), V(-0.060f, 0.052f, -0.128f), V(0f, 0.030f, -0.120f), 0.0065f);
            Core(parts, kit.CoreBlue, V(-0.120f, 0.018f, -0.130f), V(-0.060f, 0.016f, -0.150f), V(0f, 0.018f, -0.130f), 0.0065f);
            // One core is broken: two stubs with bare copper ends.
            Core(parts, kit.AmberPaint, V(-0.120f, 0.018f, -0.112f), V(-0.100f, 0.030f, -0.106f), V(-0.082f, 0.046f, -0.098f), 0.0065f);
            Core(parts, kit.AmberPaint, V(0f, 0.018f, -0.112f), V(-0.018f, 0.026f, -0.104f), V(-0.036f, 0.030f, -0.094f), 0.0065f);
            parts.In(kit.Brass).Tube(new[] { V(-0.084f, 0.044f, -0.099f), V(-0.071f, 0.062f, -0.092f) }, 0.0040f, 6);
            parts.In(kit.Brass).Tube(new[] { V(-0.034f, 0.030f, -0.095f), V(-0.050f, 0.034f, -0.086f) }, 0.0040f, 6);

            // The rock that traps it
            Transform rock = kit.NewMesh("Rock", parent, CmvrCaveKit.Rock(track, 23, 9), kit.Coal, V(0.115f, 0.085f, -0.090f));
            rock.localScale = V(0.190f, 0.165f, 0.180f);
            rock.localRotation = Quaternion.Euler(8f, 35f, -12f);
            Transform small = kit.NewMesh("Rock", parent, CmvrCaveKit.Rock(track, 31, 6), kit.Coal, V(0.010f, 0.022f, -0.190f));
            small.localScale = V(0.065f, 0.050f, 0.055f);
        }

        private static void Core(Parts parts, Material material, Vector3 from, Vector3 over, Vector3 to, float radius)
        {
            List<Vector3> path = new List<Vector3>();
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f;
                path.Add(Vector3.Lerp(Vector3.Lerp(from, over, t), Vector3.Lerp(over, to, t), t));
            }
            parts.In(material).Tube(path, radius, 8);
        }

        // ------------------------------------------------------------------
        //  Isolator switch, with optional lock and tag
        // ------------------------------------------------------------------
        private static void Isolator(Parts parts, ScenarioUiKit kit, Transform parent, bool on, bool locked)
        {
            const float front = -0.060f;
            Vector3 knob = V(0f, 0.225f, front);

            parts.In(kit.Dark, V(0f, 0.012f, 0f)).Box(0.32f, 0.024f, 0.20f, 0.004f);
            parts.In(kit.GreyPaint, V(0f, 0.205f, 0f)).Box(0.250f, 0.340f, 0.110f, 0.008f);
            parts.In(kit.GreyPaint, V(0f, 0.205f, front + 0.006f)).Plate(0.222f, 0.312f, 0.010f, 0.003f, -0.006f, 0.004f);
            foreach (float y in new[] { 0.110f, 0.300f })
                parts.In(kit.Dark, V(-0.128f, y, front + 0.008f)).Box(0.014f, 0.040f, 0.016f, 0.003f);

            // Cable entries on both sides
            foreach (float side in new[] { -1f, 1f })
            {
                parts.In(kit.Brass, V(side * 0.125f, 0.085f, 0.010f), V(0f, 0f, side * -90f)).Lathe(new[]
                {
                    P(0.022f, -0.004f), P(0.022f, 0.012f), P(0.017f, 0.016f), P(0.017f, 0.026f), P(0f, 0.026f)
                }, 8);
                parts.In(kit.Rubber).Tube(new[]
                {
                    V(side * 0.140f, 0.085f, 0.010f), V(side * 0.175f, 0.083f, 0.010f), V(side * 0.200f, 0.066f, 0.012f),
                    V(side * 0.212f, 0.040f, 0.016f), V(side * 0.222f, 0.014f, 0.024f), V(side * 0.236f, 0.011f, 0.050f)
                }, 0.0125f, 10);
            }

            // Rotary handle: upright is ON, across is OFF
            parts.In(kit.AmberPaint, knob, FaceTrainee).Lathe(new[] { P(0.052f, 0f), P(0.052f, 0.006f), P(0.049f, 0.009f), P(0f, 0.009f) }, 32);
            parts.In(kit.RedPaint, knob, FaceTrainee).Lathe(new[] { P(0.030f, 0.008f), P(0.030f, 0.024f), P(0.027f, 0.028f), P(0f, 0.028f) }, 24);
            parts.In(kit.RedPaint, knob + V(0f, 0f, -0.026f), V(0f, 0f, on ? 0f : 90f)).Box(0.022f, 0.104f, 0.016f, 0.004f);
            Label(kit, parent, "ON", 0.022f, ScenarioUiKit.OffWhite, knob + V(0f, 0.078f, -0.003f), 0.08f);
            Label(kit, parent, "OFF", 0.019f, ScenarioUiKit.OffWhite, knob + V(-0.090f, 0f, -0.003f), 0.07f);
            Label(kit, parent, "ISOLATOR", 0.024f, ScenarioUiKit.AmberLight, V(0f, 0.345f, front - 0.003f), 0.20f);

            if (!locked) return;

            // Padlock through the handle end and a fixed eye, with a tag on the shackle
            Vector3 hole = knob + V(0.040f, 0f, -0.026f);
            List<Vector3> shackle = new List<Vector3> { hole + V(-0.013f, -0.034f, -0.014f) };
            for (int i = 0; i <= 8; i++)
            {
                float angle = Mathf.PI * (1f - i / 8f);
                shackle.Add(hole + V(Mathf.Cos(angle) * 0.013f, Mathf.Sin(angle) * 0.013f, -0.014f));
            }
            shackle.Add(hole + V(0.013f, -0.034f, -0.014f));
            parts.In(kit.Steel).Tube(shackle, 0.0038f, 8);
            parts.In(kit.Brass, hole + V(0f, -0.050f, -0.014f)).Box(0.046f, 0.040f, 0.020f, 0.004f);
            parts.In(kit.Dark, hole + V(0f, -0.052f, -0.0235f), FaceTrainee).Lathe(new[] { P(0.0045f, 0f), P(0.0045f, 0.0015f), P(0f, 0.0015f) }, 12);

            Vector3 tag = V(-0.042f, 0.122f, front - 0.024f);
            parts.In(kit.Cloth, tag, V(0f, 0f, 6f)).Plate(0.092f, 0.112f, 0.010f, 0.001f, -0.0015f, 0.0015f, true);
            parts.In(kit.RedPaint, tag + V(-0.003f, 0.036f, 0f), V(0f, 0f, 6f)).Plate(0.080f, 0.026f, 0.004f, 0.0005f, -0.0028f, -0.001f);
            parts.In(kit.Steel).Tube(new[]
            {
                hole + V(-0.012f, -0.026f, -0.014f), hole + V(-0.040f, -0.034f, -0.012f), tag + V(-0.005f, 0.050f, -0.003f)
            }, 0.0014f, 5);
            Label(kit, parent, "LOCKED", 0.0165f, ScenarioUiKit.OffWhite, tag + V(-0.003f, 0.036f, -0.0045f), 0.09f);
            Label(kit, parent, "OUT OF\nUSE", 0.0190f, ScenarioUiKit.Graphite, tag + V(0.003f, -0.016f, -0.0045f), 0.09f);
        }

        // ------------------------------------------------------------------
        //  Breathing apparatus
        // ------------------------------------------------------------------
        private static void BreathingSet(Parts parts, ScenarioUiKit kit)
        {
            parts.In(kit.Dark, V(0f, 0.010f, 0.010f)).Box(0.34f, 0.020f, 0.26f, 0.004f);

            // Back case with ribs, and the cylinder beside it
            parts.In(kit.Dark, V(0f, 0.180f, 0.085f)).Box(0.220f, 0.310f, 0.095f, 0.020f);
            for (int i = 0; i < 4; i++)
                parts.In(kit.GreyPaint, V(0f, 0.085f + i * 0.050f, 0.040f)).Box(0.150f, 0.016f, 0.014f, 0.004f);
            parts.In(kit.AmberPaint, V(-0.152f, 0.036f, 0.085f)).Lathe(new[]
            {
                P(0f, 0f), P(0.022f, 0.003f), P(0.036f, 0.016f), P(0.038f, 0.030f), P(0.038f, 0.205f), P(0.034f, 0.222f), P(0.020f, 0.238f), P(0.012f, 0.242f), P(0f, 0.243f)
            }, 24, true);
            parts.In(kit.Brass, V(-0.152f, 0.276f, 0.085f)).Lathe(new[] { P(0.012f, 0f), P(0.012f, 0.030f), P(0.022f, 0.032f), P(0.022f, 0.044f), P(0f, 0.044f) }, 12);
            foreach (float y in new[] { 0.100f, 0.200f })
                parts.In(kit.Steel, V(-0.152f, y, 0.085f)).Lathe(new[] { P(0.0385f, -0.007f), P(0.0405f, -0.007f), P(0.0405f, 0.007f), P(0.0385f, 0.007f) }, 24);

            // Mask on a stand: rubber skirt, visor, and the breathing connector
            Vector3 mask = V(0f, 0.225f, -0.100f);
            parts.In(kit.Steel).Tube(new[] { V(0f, 0.018f, -0.075f), V(0f, 0.150f, -0.070f) }, 0.008f, 10);
            parts.In(kit.Rubber).Loft(new[]
            {
                Oval(mask + V(0f, 0f, 0.050f), 0.066f, 0.088f), Oval(mask + V(0f, 0f, 0.028f), 0.076f, 0.098f),
                Oval(mask, 0.071f, 0.092f), Oval(mask + V(0f, 0f, -0.016f), 0.058f, 0.078f)
            });
            parts.In(kit.Visor).Loft(new[]
            {
                Oval(mask + V(0f, 0.018f, -0.012f), 0.052f, 0.052f), Oval(mask + V(0f, 0.018f, -0.026f), 0.049f, 0.049f),
                Oval(mask + V(0f, 0.018f, -0.036f), 0.038f, 0.038f), Oval(mask + V(0f, 0.018f, -0.041f), 0.020f, 0.020f)
            });
            parts.In(kit.Dark, mask + V(0f, -0.054f, -0.012f), FaceTrainee).Lathe(new[]
            {
                P(0.028f, 0f), P(0.028f, 0.016f), P(0.023f, 0.022f), P(0.012f, 0.022f), P(0.012f, 0.026f), P(0f, 0.026f)
            }, 20);

            // Corrugated hoses from the case to both sides of the connector
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 a = V(side * 0.070f, 0.325f, 0.070f), b = V(side * 0.150f, 0.400f, -0.010f);
                Vector3 c = V(side * 0.165f, 0.170f, -0.140f), d = mask + V(side * 0.024f, -0.056f, -0.016f);
                List<Vector3> path = new List<Vector3>();
                for (int i = 0; i <= 44; i++)
                {
                    float t = i / 44f, u = 1f - t;
                    path.Add(a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t));
                }
                parts.In(kit.Rubber).Tube(path, 0.0145f, 10, false, 0.80f);
                parts.In(kit.Steel, a + V(0f, -0.004f, 0f)).Lathe(new[] { P(0.019f, -0.010f), P(0.019f, 0.012f), P(0f, 0.012f) }, 14);
            }

            // Head straps
            foreach (float side in new[] { -1f, 1f })
                parts.In(kit.Cloth).Tube(new[] { mask + V(side * 0.070f, 0.030f, 0.030f), mask + V(side * 0.058f, 0.042f, 0.072f), mask + V(0f, 0.048f, 0.092f) }, 0.0045f, 6);
        }

        private static Vector3[] Oval(Vector3 center, float halfWidth, float halfHeight)
        {
            const int points = 24;
            Vector3[] ring = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float angle = (float)i / points * Mathf.PI * 2f;
                ring[i] = center + V(Mathf.Cos(angle) * halfWidth, Mathf.Sin(angle) * halfHeight, 0f);
            }
            return ring;
        }

        // ------------------------------------------------------------------
        //  Stretcher
        // ------------------------------------------------------------------
        private static void Stretcher(Parts parts, ScenarioUiKit kit)
        {
            const float top = 0.170f, halfWidth = 0.082f;

            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * halfWidth;
                parts.In(kit.Steel).Tube(new[] { V(-0.235f, top, z), V(0.235f, top, z) }, 0.0075f, 10);
                parts.In(kit.Rubber).Tube(new[] { V(-0.262f, top, z), V(-0.205f, top, z) }, 0.0115f, 10);
                parts.In(kit.Rubber).Tube(new[] { V(0.205f, top, z), V(0.262f, top, z) }, 0.0115f, 10);
            }

            // Bed: hangs a little between the poles
            List<Vector3[]> bed = new List<Vector3[]>();
            for (int i = 0; i <= 8; i++)
            {
                float x = Mathf.Lerp(-0.195f, 0.195f, i / 8f);
                float sag = 0.022f + 0.006f * Mathf.Sin(i / 8f * Mathf.PI);
                bed.Add(new[]
                {
                    V(x, top + 0.008f, -halfWidth), V(x, top + 0.008f - sag * 0.75f, -halfWidth * 0.5f), V(x, top + 0.008f - sag, 0f),
                    V(x, top + 0.008f - sag * 0.75f, halfWidth * 0.5f), V(x, top + 0.008f, halfWidth), V(x, top - 0.004f - sag, halfWidth * 0.6f),
                    V(x, top - 0.006f - sag, 0f), V(x, top - 0.004f - sag, -halfWidth * 0.6f)
                });
            }
            parts.In(kit.Fabric).Loft(bed);

            // Head blocks and three straps with buckles
            foreach (float side in new[] { -1f, 1f })
                parts.In(kit.RedPaint, V(-0.150f, top + 0.018f, side * 0.044f)).Box(0.070f, 0.046f, 0.026f, 0.006f);
            foreach (float x in new[] { -0.070f, 0.030f, 0.130f })
            {
                parts.In(kit.Cloth).Loft(new[]
                {
                    StrapSection(x, top - 0.002f, -halfWidth - 0.009f), StrapSection(x, top + 0.013f, -halfWidth), StrapSection(x, top + 0.007f, 0f),
                    StrapSection(x, top + 0.013f, halfWidth), StrapSection(x, top - 0.002f, halfWidth + 0.009f)
                });
                parts.In(kit.Dark, V(x, top + 0.011f, -0.020f)).Box(0.034f, 0.008f, 0.024f, 0.002f);
            }

            // Folding legs with cross braces and feet
            foreach (float x in new[] { -0.140f, 0.140f })
            {
                parts.In(kit.Dark).Tube(new[] { V(x, top, -halfWidth), V(x, 0.008f, halfWidth) }, 0.0060f, 8);
                parts.In(kit.Dark).Tube(new[] { V(x + 0.013f, top, halfWidth), V(x + 0.013f, 0.008f, -halfWidth) }, 0.0060f, 8);
                foreach (float side in new[] { -1f, 1f })
                    parts.In(kit.Rubber, V(x + 0.006f, 0.007f, side * halfWidth)).Box(0.040f, 0.014f, 0.022f, 0.003f);
            }
        }

        private static Vector3[] StrapSection(float x, float y, float z)
        {
            const float half = 0.012f, thick = 0.0022f;
            return new[] { V(x - half, y - thick, z), V(x + half, y - thick, z), V(x + half, y + thick, z), V(x - half, y + thick, z) };
        }
    }
}

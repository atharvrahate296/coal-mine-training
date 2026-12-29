using System.Collections.Generic;
using UnityEngine;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>Walks in a straight line to a spot and then turns to the wanted direction. No Unity objects.</summary>
    public sealed class WalkerMotion
    {
        /// <summary>Longest time a walk may take, so nobody is left behind when the viewpoint moves on.</summary>
        public const float MaxSeconds = 3f;

        private const float NormalSpeed = 1.2f, TurnPerSecond = 220f, MetresPerCycle = 1.35f;
        private float speed = NormalSpeed;

        /// <summary>x is across the tunnel, y is along it.</summary>
        public Vector2 Position { get; private set; }
        public Vector2 Target { get; private set; }
        public float Yaw { get; private set; }
        public float TargetYaw { get; private set; }
        /// <summary>Position in the walking cycle, 0 to 1, and how far the legs swing, 0 to 1.</summary>
        public float Cycle { get; private set; }
        public float Stride { get; private set; }
        public bool Moving => (Target - Position).sqrMagnitude > 0.0001f;

        public void Place(Vector2 position, float yaw)
        {
            Position = Target = position;
            Yaw = TargetYaw = yaw;
            Stride = 0f;
        }

        public void GoTo(Vector2 target, float yaw)
        {
            Target = target;
            TargetYaw = yaw;
            speed = Mathf.Max(NormalSpeed, (target - Position).magnitude / MaxSeconds);
        }

        public void Step(float deltaTime)
        {
            Vector2 way = Target - Position;
            float left = way.magnitude;
            bool moving = Moving;
            Stride = Mathf.MoveTowards(Stride, moving ? 1f : 0f, deltaTime * 4f);
            float wanted = moving && left > 0.25f ? Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg : TargetYaw;
            Yaw = Mathf.MoveTowardsAngle(Yaw, wanted, TurnPerSecond * deltaTime);
            if (!moving) return;

            float step = Mathf.Min(left, speed * deltaTime);
            Position += way * (step / left);
            Cycle = Mathf.Repeat(Cycle + step / MetresPerCycle, 1f);
        }
    }

    internal enum WorkerArms { Relaxed, Carrying, HoldingDetector }

    /// <summary>
    /// A simple mine worker with nine moving parts. All are one skinned mesh in the painted material, so a
    /// worker is one draw call. Faces +Z with the feet on y = 0. The face is covered by a mask, so nobody
    /// in particular is shown.
    /// </summary>
    internal sealed class MineWorker
    {
        private const float HipX = 0.095f, HipY = 0.93f, Knee = 0.43f;
        private const float ShoulderX = 0.215f, ShoulderY = 1.41f, Elbow = 0.29f;

        private static readonly Color Coverall = new Color(0.86f, 0.36f, 0.06f), Trousers = new Color(0.10f, 0.15f, 0.26f);
        private static readonly Color Rubber = new Color(0.05f, 0.05f, 0.055f), Reflective = new Color(0.82f, 0.85f, 0.80f);
        private static readonly Color Skin = new Color(0.45f, 0.31f, 0.23f), Glass = new Color(0.10f, 0.20f, 0.26f);

        // Bones: 0 is the upper body, then four for the left side and four for the right side.
        private const int BoneCount = 9;

        /// <summary>
        /// Mesh of a worker, shared by all who look the same. Every vertex follows one bone and is stored in
        /// the space of that bone, so the bind poses are empty. The breathing set is worn on the back.
        /// </summary>
        public static Mesh BuildMesh(List<Object> assets, Color helmet, bool breathingSet)
        {
            ScenarioMeshWriter w = new ScenarioMeshWriter();
            List<BoneWeight> weights = new List<BoneWeight>();
            AddUpperBody(w, helmet, breathingSet);
            Assign(weights, w, 0);
            for (int side = 0; side < 2; side++)
            {
                int first = 1 + side * 4;
                MineTunnel.Paint(w, Trousers).Lathe(new[] { P(0f, -0.46f), P(0.055f, -0.44f), P(0.068f, -0.30f), P(0.086f, -0.06f), P(0.080f, 0.02f), P(0f, 0.05f) }, 12, true);
                Assign(weights, w, first); // thigh

                MineTunnel.Paint(w, Trousers).Lathe(new[] { P(0.048f, -0.36f), P(0.060f, -0.20f), P(0.060f, -0.02f), P(0f, 0.03f) }, 12, true);
                MineTunnel.Paint(w, Reflective).Lathe(new[] { P(0.064f, -0.24f), P(0.066f, -0.20f) }, 12);
                MineTunnel.Paint(w, Rubber).Lathe(new[] { P(0.055f, -0.46f), P(0.062f, -0.30f), P(0.052f, -0.29f) }, 12);
                MineTunnel.Paint(w, Rubber, new Vector3(0f, -0.45f, 0.045f)).Box(0.105f, 0.10f, 0.28f, 0.022f);
                Assign(weights, w, first + 1); // shin and boot

                MineTunnel.Paint(w, Coverall).Lathe(new[] { P(0f, -0.31f), P(0.044f, -0.29f), P(0.052f, -0.12f), P(0.060f, 0f), P(0.045f, 0.045f), P(0f, 0.06f) }, 12, true);
                Assign(weights, w, first + 2); // upper arm

                MineTunnel.Paint(w, Coverall).Lathe(new[] { P(0.034f, -0.21f), P(0.044f, -0.02f), P(0f, 0.02f) }, 12, true);
                MineTunnel.Paint(w, Reflective).Lathe(new[] { P(0.0405f, -0.15f), P(0.0425f, -0.11f) }, 12);
                MineTunnel.Paint(w, Rubber).Lathe(new[] { P(0f, -0.30f), P(0.034f, -0.285f), P(0.044f, -0.245f), P(0.036f, -0.20f), P(0f, -0.195f) }, 12, true);
                Assign(weights, w, first + 3); // forearm and glove
            }

            Mesh mesh = w.ToMesh(assets, "Worker");
            Matrix4x4[] poses = new Matrix4x4[BoneCount];
            for (int i = 0; i < poses.Length; i++) poses[i] = Matrix4x4.identity;
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = poses;
            return mesh;
        }

        /// <summary>Gives the vertices written since the last call to a bone.</summary>
        private static void Assign(List<BoneWeight> weights, ScenarioMeshWriter writer, int bone)
        {
            while (weights.Count < writer.VertexCount) weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
        }

        private static Vector2 P(float radius, float height) => new Vector2(radius, height);

        private static void AddUpperBody(ScenarioMeshWriter w, Color helmet, bool breathingSet)
        {
            MineTunnel.Paint(w, Coverall).Loft(new[]
            {
                Oval(0.88f, 0.150f, 0.110f), Oval(1.02f, 0.158f, 0.112f), Oval(1.22f, 0.175f, 0.120f),
                Oval(1.37f, 0.200f, 0.118f), Oval(1.45f, 0.160f, 0.095f), Oval(1.50f, 0.070f, 0.068f)
            });
            MineTunnel.Paint(w, Reflective).Loft(new[] { Oval(1.10f, 0.172f, 0.122f), Oval(1.15f, 0.176f, 0.124f) });
            MineTunnel.Paint(w, Rubber).Loft(new[] { Oval(0.92f, 0.162f, 0.120f), Oval(0.97f, 0.164f, 0.120f) });

            Vector3 head = new Vector3(0f, 1.50f, 0.01f);
            MineTunnel.Paint(w, Skin, head).Lathe(new[]
            {
                P(0.052f, -0.03f), P(0.055f, 0.02f), P(0.080f, 0.05f), P(0.096f, 0.11f), P(0.092f, 0.17f), P(0f, 0.21f)
            }, 16, true);
            MineTunnel.Paint(w, helmet, head + Vector3.up * 0.135f).Lathe(new[]
            {
                P(0.110f, -0.004f), P(0.142f, -0.006f), P(0.142f, 0.004f), P(0.118f, 0.014f), P(0.114f, 0.055f), P(0.090f, 0.098f), P(0.050f, 0.122f), P(0f, 0.130f)
            }, 20);
            MineTunnel.Paint(w, Reflective, head + new Vector3(0f, 0.185f, 0.118f)).Box(0.055f, 0.045f, 0.035f, 0.008f);
            // Mask: rubber edge, window and connector
            MineTunnel.Paint(w, Rubber, head + new Vector3(0f, 0.085f, 0.070f)).Box(0.142f, 0.130f, 0.070f, 0.024f);
            MineTunnel.Paint(w, Glass, head + new Vector3(0f, 0.105f, 0.092f)).Box(0.116f, 0.070f, 0.050f, 0.018f);
            MineTunnel.Paint(w, Rubber, head + new Vector3(0f, 0.045f, 0.110f)).Box(0.050f, 0.040f, 0.040f, 0.010f);

            if (breathingSet)
            {
                MineTunnel.Paint(w, new Color(0.13f, 0.15f, 0.18f), new Vector3(0f, 1.20f, -0.185f)).Box(0.31f, 0.46f, 0.14f, 0.030f);
                MineTunnel.Paint(w, ScenarioUiKit.Amber, new Vector3(0f, 1.03f, -0.275f)).Lathe(new[]
                {
                    P(0f, 0f), P(0.040f, 0.012f), P(0.052f, 0.040f), P(0.052f, 0.28f), P(0.036f, 0.315f), P(0f, 0.325f)
                }, 14, true);
                foreach (float side in new[] { -1f, 1f })
                {
                    MineTunnel.Paint(w, Rubber).Tube(new[]
                    {
                        new Vector3(side * 0.10f, 1.40f, -0.14f), new Vector3(side * 0.13f, 1.50f, -0.05f), new Vector3(side * 0.12f, 1.52f, 0.06f),
                        new Vector3(side * 0.07f, 1.52f, 0.14f), new Vector3(side * 0.02f, 1.545f, 0.145f)
                    }, 0.017f, 8);
                    MineTunnel.Paint(w, Rubber).Tube(new[]
                    {
                        new Vector3(side * 0.12f, 1.44f, -0.10f), new Vector3(side * 0.13f, 1.455f, 0.04f), new Vector3(side * 0.13f, 1.33f, 0.128f),
                        new Vector3(side * 0.14f, 1.10f, 0.115f), new Vector3(side * 0.18f, 1.00f, 0f)
                    }, 0.014f, 6);
                }
            }
        }

        private static Vector3[] Oval(float y, float halfWidth, float halfDepth)
        {
            Vector3[] ring = new Vector3[16];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = i / 16f * Mathf.PI * 2f;
                ring[i] = new Vector3(Mathf.Cos(angle) * halfWidth, y, Mathf.Sin(angle) * halfDepth);
            }
            return ring;
        }

        // Index 0 is the worker's left side, 1 the right side.
        private readonly Transform[] thighs = new Transform[2], shins = new Transform[2], upperArms = new Transform[2], forearms = new Transform[2];
        private readonly Transform body;

        public Transform Root { get; }
        public WorkerArms Arms { get; set; }
        public Transform RightHand => forearms[1];

        /// <param name="mesh">From BuildMesh.</param>
        public MineWorker(ScenarioUiKit kit, Transform parent, Mesh mesh, Material material)
        {
            Root = kit.NewObject("Worker", parent);
            body = kit.NewObject("Body", Root);
            Transform[] bones = new Transform[BoneCount];
            bones[0] = body;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                bones[1 + i * 4] = thighs[i] = kit.NewObject("Thigh", body, new Vector3(side * HipX, HipY, 0f));
                bones[2 + i * 4] = shins[i] = kit.NewObject("Shin", thighs[i], new Vector3(0f, -Knee, 0f));
                bones[3 + i * 4] = upperArms[i] = kit.NewObject("UpperArm", body, new Vector3(side * ShoulderX, ShoulderY, 0f));
                bones[4 + i * 4] = forearms[i] = kit.NewObject("Forearm", upperArms[i], new Vector3(0f, -Elbow, 0f));
            }
            kit.NewSkinnedMesh("Skin", Root, mesh, material, bones, new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(1.8f, 2.2f, 1.8f)));
            Pose(0f, 0f);
        }

        /// <param name="cycle">0 to 1, one step with each leg.</param>
        /// <param name="stride">0 stands still, 1 walks.</param>
        public void Pose(float cycle, float stride)
        {
            body.localPosition = new Vector3(0f, -0.022f * stride * Mathf.Abs(Mathf.Sin(cycle * Mathf.PI * 2f)), 0f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, phase = (cycle + i * 0.5f) * Mathf.PI * 2f;
                // Turning about X by a negative angle moves a hanging part forward.
                float swing = Mathf.Sin(phase) * stride;
                thighs[i].localRotation = Quaternion.Euler(-24f * swing, 0f, side * 1.5f);
                shins[i].localRotation = Quaternion.Euler(38f * stride * Mathf.Max(0f, Mathf.Cos(phase)), 0f, 0f);

                bool detector = Arms == WorkerArms.HoldingDetector && i == 1;
                bool carrying = Arms == WorkerArms.Carrying;
                upperArms[i].localRotation = Quaternion.Euler(detector ? -28f : carrying ? 0f : 18f * swing, 0f, side * (carrying ? 9f : 5f));
                forearms[i].localRotation = Quaternion.Euler(detector ? -72f : carrying ? -3f : -14f - 10f * stride, 0f, 0f);
            }
        }

        public void Follow(WalkerMotion motion, Vector3 ground)
        {
            Root.localPosition = ground;
            Root.localRotation = Quaternion.Euler(0f, motion.Yaw, 0f);
            Pose(motion.Cycle, motion.Stride);
        }
    }
}

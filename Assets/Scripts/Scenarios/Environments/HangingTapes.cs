using UnityEngine;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// Cloth tapes on the roof that stream towards the trainee in moving air and hang straight in still
    /// air. All are one mesh; its points are moved in place, without new memory.
    /// </summary>
    internal sealed class HangingTapes
    {
        private const int Rows = 9;
        private const float Length = 0.72f, Width = 0.055f;

        // x, height of the top, z. The nearer ones hang to the sides, clear of the open panel.
        private static readonly Vector3[] Tops =
        {
            new Vector3(1.05f, 3.12f, 4.3f), new Vector3(-0.95f, 3.16f, 5.1f), new Vector3(0.80f, 3.22f, 5.9f), new Vector3(-0.80f, 3.22f, 6.7f),
            new Vector3(1.10f, 3.10f, 7.2f), new Vector3(0.25f, 3.32f, 8.1f), new Vector3(-0.15f, 3.32f, 8.5f), new Vector3(-0.90f, 3.18f, 8.6f),
            new Vector3(0.45f, 3.3f, 9.6f), new Vector3(-0.30f, 3.3f, 10.2f)
        };

        private readonly Mesh mesh;
        private readonly Vector3[] points;
        private bool still;

        public HangingTapes(ScenarioUiKit kit, Transform root, Material painted)
        {
            CmvrCaveKit.MeshBuilder builder = new CmvrCaveKit.MeshBuilder(1);
            Color red = new Color(0.80f, 0.12f, 0.08f).linear, white = new Color(0.88f, 0.86f, 0.80f).linear;
            for (int tape = 0; tape < Tops.Length; tape++)
                for (int side = 0; side < 2; side++) // front and back, so each has its own normals
                {
                    int first = builder.v.Count;
                    for (int row = 0; row < Rows; row++)
                    {
                        Vector3 point = Tops[tape] + Vector3.down * (Length * row / (Rows - 1));
                        Color color = row / 2 % 2 == 0 ? red : white;
                        builder.Vert(point + Vector3.left * Width * 0.5f, Vector2.zero, color);
                        builder.Vert(point + Vector3.right * Width * 0.5f, Vector2.zero, color);
                    }
                    for (int row = 0; row < Rows - 1; row++)
                    {
                        int a = first + row * 2;
                        builder.QuadFacing(0, a, a + 1, a + 3, a + 2, side == 0 ? Vector3.back : Vector3.forward);
                    }
                }
            points = builder.v.ToArray();
            mesh = builder.ToMesh(kit.Assets, "HangingTapes");
            mesh.MarkDynamic();
            mesh.bounds = new Bounds(new Vector3(0f, 2.9f, 7f), new Vector3(3f, 2f, 9f)); // room for every pose
            kit.NewMesh("HangingTapes", root, mesh, painted);
        }

        /// <param name="airflow">0 is still air, 1 is the normal flow.</param>
        public void Move(float airflow, float clock)
        {
            if (still && airflow <= 0f) return;
            still = airflow <= 0f;
            int index = 0;
            for (int tape = 0; tape < Tops.Length; tape++)
            {
                int start = index;
                Vector3 point = Tops[tape];
                for (int row = 0; row < Rows; row++)
                {
                    points[index++] = point + new Vector3(-Width * 0.5f, 0f, 0f);
                    points[index++] = point + new Vector3(Width * 0.5f, 0f, 0f);
                    float flutter = Mathf.Sin(clock * 5.2f + tape * 1.7f - row * 0.8f) * (3f + row * 1.3f);
                    float angle = airflow * (38f + row * 3f + flutter) * Mathf.Deg2Rad;
                    point += new Vector3(0f, -Mathf.Cos(angle), -Mathf.Sin(angle)) * (Length / (Rows - 1));
                }
                for (int i = 0; i < Rows * 2; i++) points[index++] = points[start + i];
            }
            mesh.SetVertices(points);
            mesh.RecalculateNormals();
        }
    }
}

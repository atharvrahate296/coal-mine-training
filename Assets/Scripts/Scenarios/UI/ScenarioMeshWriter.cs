using System.Collections.Generic;
using UnityEngine;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// Builds the solid shapes of the scenario UI: beveled plates and frames, turned parts, tubes and
    /// lofts. Set Transform before each shape. Vertices are shared only along smooth directions, so
    /// recalculated normals keep bevels sharp. The front of flat shapes faces -Z, towards the trainee.
    /// </summary>
    internal sealed class ScenarioMeshWriter
    {
        private readonly int cornerSegments = ScenarioQuality.IsLow ? 3 : 5;

        private readonly CmvrCaveKit.MeshBuilder builder = new CmvrCaveKit.MeshBuilder(1);

        public Matrix4x4 Transform = Matrix4x4.identity;
        /// <summary>Vertex color of the next shapes, for materials that use it. White leaves the material color.</summary>
        public Color Tint = Color.white;

        /// <summary>Number of vertices so far.</summary>
        public int VertexCount => builder.v.Count;

        public ScenarioMeshWriter At(Vector3 position, Vector3 euler = default, float scale = 1f)
        {
            Transform = Matrix4x4.TRS(position, Quaternion.Euler(euler), Vector3.one * scale);
            return this;
        }

        public Mesh ToMesh(List<Object> track, string name)
        {
            return builder.ToMesh(track, name);
        }

        // ------------------------------------------------------------------
        //  Flat shapes in the XY plane
        // ------------------------------------------------------------------
        /// <summary>
        /// Sweeps a profile around a rounded rectangle. Profile x is the distance inwards from the
        /// outline (negative is outwards) and y is depth. List it from the outside back edge over the
        /// front to the inside. Optional colors are one per profile point.
        /// </summary>
        public void Ring(float width, float height, float radius, Vector2[] profile, Color[] colors = null)
        {
            int start = builder.v.Count;
            int count = 4 * (cornerSegments + 1);

            for (int j = 0; j < profile.Length - 1; j++)
            {
                Vector2 a = profile[j], b = profile[j + 1];
                int first = builder.v.Count;
                for (int i = 0; i < count; i++)
                {
                    builder.Vert(Outline(width, height, radius, a.x, a.y, i), Vector2.zero, colors != null ? colors[j] : Tint);
                    builder.Vert(Outline(width, height, radius, b.x, b.y, i), Vector2.zero, colors != null ? colors[j + 1] : Tint);
                }
                for (int i = 0; i < count; i++)
                {
                    int p = first + i * 2, q = first + (i + 1) % count * 2;
                    Vector2 n = (CornerNormal(i) + CornerNormal((i + 1) % count)) * 0.5f;
                    float across = b.y - a.y, inwards = b.x - a.x;
                    Vector3 facing = new Vector3(-n.x * across, -n.y * across, -inwards);
                    builder.QuadFacing(0, p, q, q + 1, p + 1, facing);
                }
            }
            Place(start);
        }

        /// <summary>Solid rounded plate with a beveled front edge.</summary>
        public void Plate(float width, float height, float radius, float bevel, float front, float back, bool closeBack = false)
        {
            Ring(width, height, radius, new[]
            {
                new Vector2(0f, back), new Vector2(0f, front + bevel), new Vector2(bevel, front)
            });
            Cap(width, height, radius, bevel, front, Vector3.back);
            if (closeBack) Cap(width, height, radius, 0f, back, Vector3.forward);
        }

        /// <summary>Box centered on the origin, beveled on the front and back edges.</summary>
        public void Box(float x, float y, float z, float bevel)
        {
            float half = z * 0.5f, radius = Mathf.Max(bevel, 0.0005f);
            Ring(x, y, radius, new[]
            {
                new Vector2(bevel, half), new Vector2(0f, half - bevel), new Vector2(0f, bevel - half), new Vector2(bevel, -half)
            });
            Cap(x, y, radius, bevel, -half, Vector3.back);
            Cap(x, y, radius, bevel, half, Vector3.forward);
        }

        /// <summary>Straight bar with round ends between two points of the XY plane.</summary>
        public void Stroke(Vector2 from, Vector2 to, float width, float depth)
        {
            Matrix4x4 outer = Transform;
            Vector2 delta = to - from;
            Vector2 middle = (from + to) * 0.5f;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            Transform = outer * Matrix4x4.TRS(middle, Quaternion.Euler(0f, 0f, angle), Vector3.one);
            Plate(delta.magnitude + width, width, width * 0.5f, width * 0.12f, -depth, 0f);
            Transform = outer;
        }

        private void Cap(float width, float height, float radius, float inset, float z, Vector3 facing)
        {
            int start = builder.v.Count;
            int count = 4 * (cornerSegments + 1);
            int center = builder.Vert(new Vector3(0f, 0f, z), Vector2.zero, Tint);
            for (int i = 0; i < count; i++) builder.Vert(Outline(width, height, radius, inset, z, i), Vector2.zero, Tint);
            for (int i = 0; i < count; i++)
                builder.TriFacing(0, center, center + 1 + i, center + 1 + (i + 1) % count, facing);
            Place(start);
        }

        private Vector2 CornerNormal(int index)
        {
            int corner = index / (cornerSegments + 1), step = index % (cornerSegments + 1);
            float angle = (corner + (float)step / cornerSegments) * Mathf.PI * 0.5f;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private Vector3 Outline(float width, float height, float radius, float inset, float z, int index)
        {
            int corner = index / (cornerSegments + 1);
            Vector2 n = CornerNormal(index);
            float edge = Mathf.Max(radius, inset);          // past the radius the corner is square
            float rest = Mathf.Max(radius - inset, 0f);
            float x = (corner == 0 || corner == 3 ? 1f : -1f) * (width * 0.5f - edge);
            float y = (corner < 2 ? 1f : -1f) * (height * 0.5f - edge);
            return new Vector3(x + n.x * rest, y + n.y * rest, z);
        }

        // ------------------------------------------------------------------
        //  Round and free shapes
        // ------------------------------------------------------------------
        /// <summary>
        /// Turns a profile (radius, height) around the Y axis. List it from the bottom up the outside.
        /// Smooth joins neighbouring steps, for domes; otherwise every step has a sharp edge.
        /// </summary>
        public void Lathe(Vector2[] profile, int sides, bool smooth = false)
        {
            int start = builder.v.Count;
            sides = ScenarioQuality.Sides(sides);
            int shared = 0;
            if (smooth)
            {
                shared = builder.v.Count;
                foreach (Vector2 point in profile) LatheRow(point, sides);
            }

            for (int j = 0; j < profile.Length - 1; j++)
            {
                Vector2 a = profile[j], b = profile[j + 1];
                int rowA = smooth ? shared + j * sides : LatheRow(a, sides);
                int rowB = smooth ? rowA + sides : LatheRow(b, sides);
                Vector2 normal = new Vector2(b.y - a.y, a.x - b.x);
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    float angle = (i + 0.5f) / sides * Mathf.PI * 2f;
                    Vector3 facing = new Vector3(Mathf.Cos(angle) * normal.x, normal.y, Mathf.Sin(angle) * normal.x);
                    if (a.x < 1e-5f) builder.TriFacing(0, rowA + i, rowB + i, rowB + next, facing);
                    else if (b.x < 1e-5f) builder.TriFacing(0, rowA + i, rowA + next, rowB + i, facing);
                    else builder.QuadFacing(0, rowA + i, rowA + next, rowB + next, rowB + i, facing);
                }
            }
            Place(start);
        }

        private int LatheRow(Vector2 point, int sides)
        {
            int first = builder.v.Count;
            for (int i = 0; i < sides; i++)
            {
                float angle = (float)i / sides * Mathf.PI * 2f;
                builder.Vert(new Vector3(Mathf.Cos(angle) * point.x, point.y, Mathf.Sin(angle) * point.x), Vector2.zero, Tint);
            }
            return first;
        }

        /// <summary>Round tube along a path. Ridge below 1 narrows every second ring, for corrugated hose.</summary>
        public void Tube(IList<Vector3> path, float radius, int sides, bool closed = false, float ridge = 1f)
        {
            int start = builder.v.Count;
            CmvrCaveKit.Sweep(builder, 0, CmvrCaveKit.Circle(ScenarioQuality.Sides(sides), radius), false, path, Vector3.up, closed, !closed, Tint,
                              i => Vector2.one * (i % 2 == 0 ? 1f : ridge));
            Place(start);
        }

        /// <summary>Joins rings that have the same number of points and closes both ends.</summary>
        public void Loft(IList<Vector3[]> rings)
        {
            int start = builder.v.Count;
            int sides = rings[0].Length;

            for (int r = 0; r < rings.Count - 1; r++)
            {
                // The ring's own direction gives the outside, also where the section is hollow.
                Vector3 axis = Vector3.zero;
                for (int i = 0; i < sides; i++) axis += Vector3.Cross(rings[r][i] - rings[r][0], rings[r][(i + 1) % sides] - rings[r][0]);
                axis = axis / axis.magnitude;
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    int a = builder.Vert(rings[r][i], Vector2.zero, Tint);
                    int b = builder.Vert(rings[r][next], Vector2.zero, Tint);
                    int c = builder.Vert(rings[r + 1][next], Vector2.zero, Tint);
                    int d = builder.Vert(rings[r + 1][i], Vector2.zero, Tint);
                    Vector3 facing = Vector3.Cross(rings[r][next] - rings[r][i] + rings[r + 1][next] - rings[r + 1][i], axis);
                    builder.QuadFacing(0, a, b, c, d, facing);
                }
            }
            LoftEnd(rings[0], Average(rings[0]) - Average(rings[1]));
            LoftEnd(rings[rings.Count - 1], Average(rings[rings.Count - 1]) - Average(rings[rings.Count - 2]));
            Place(start);
        }

        private void LoftEnd(Vector3[] ring, Vector3 facing)
        {
            int center = builder.Vert(Average(ring), Vector2.zero, Tint);
            foreach (Vector3 point in ring) builder.Vert(point, Vector2.zero, Tint);
            for (int i = 0; i < ring.Length; i++)
                builder.TriFacing(0, center, center + 1 + i, center + 1 + (i + 1) % ring.Length, facing);
        }

        /// <summary>Horizontal rectangle facing up, with texture coordinates in metres.</summary>
        public void Floor(float width, float length)
        {
            int start = builder.v.Count;
            float x = width * 0.5f, z = length * 0.5f;
            int a = builder.Vert(new Vector3(-x, 0f, -z), new Vector2(0f, 0f), Tint);
            int b = builder.Vert(new Vector3(x, 0f, -z), new Vector2(width, 0f), Tint);
            int c = builder.Vert(new Vector3(x, 0f, z), new Vector2(width, length), Tint);
            int d = builder.Vert(new Vector3(-x, 0f, z), new Vector2(0f, length), Tint);
            builder.QuadFacing(0, a, b, c, d, Vector3.up);
            Place(start);
        }

        private static Vector3 Average(Vector3[] points)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 point in points) sum += point;
            return sum / points.Length;
        }

        private void Place(int start)
        {
            for (int i = start; i < builder.v.Count; i++) builder.v[i] = Transform.MultiplyPoint3x4(builder.v[i]);
        }
    }
}

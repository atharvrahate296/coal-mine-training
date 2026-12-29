using System.Collections.Generic;
using UnityEngine;
using CoalMineVR.Scenarios.UI;

namespace CoalMineVR.Scenarios.Environments
{
    internal sealed class MineTunnelOptions
    {
        public float startZ, endZ;
        public int seed;
        public bool rails, ventDuct;
        /// <summary>No steel arches or roof mesh in this stretch. The environment dresses it as damaged.</summary>
        public float damagedFrom = float.MaxValue, damagedTo = float.MaxValue;
    }

    /// <summary>
    /// A straight piece of mine tunnel in the look of Scenario 1: displaced rock shell, steel arches with
    /// roof mesh, bolts, services and hanging lamps. It only arranges the parts of CmvrCaveKit, which
    /// Scenarios 1 and 2 use too. The tunnel runs along +Z with its floor at about y = 0.
    ///
    /// Put everything that never moves under Statics, then call Combine once. Combine joins it into one
    /// mesh per material and stretch of tunnel. Stretches matter because the phone lights each mesh with
    /// at most four lamps. Nothing here has a collider, so taps always reach the panel.
    /// </summary>
    internal sealed class MineTunnel
    {
        public const float HalfWidth = 2.38f;
        public const float RoofHeight = 3.4f;

        private const float ArchSpacing = 3f, ArchLeg = 2.25f, ArchHalfSpan = 2.2f;
        private const float LampSpacing = 5.5f, LampRange = 8f, LampIntensity = 2.1f;
        private const int MaxLamps = 4;
        private const float ShellStretch = 5f, PropStretch = 10f;
        private static readonly Color LensOn = new Color(1f, 0.86f, 0.6f), LensOff = new Color(0.12f, 0.11f, 0.1f); // as in Scenario 1

        private readonly ScenarioUiKit kit;
        private readonly MineTunnelOptions options;
        private readonly CmvrCaveKit.Tunnel shell;
        private readonly CmvrCaveKit.GlowSet glows = new CmvrCaveKit.GlowSet();
        private readonly List<Light> lamps = new List<Light>();
        private readonly Mesh[] rocks = new Mesh[5];
        private readonly Material lens;
        private readonly ScenarioMeshWriter paint = new ScenarioMeshWriter();
        private float lampLevel = 1f;

        public CmvrCaveKit.Library Library { get; }
        public CmvrCaveKit.Dresser Dresser { get; }
        /// <summary>Parent of everything that never moves. Emptied by Combine.</summary>
        public Transform Statics { get; }
        /// <summary>Lit material that takes its color from the mesh, so all painted parts can share it.</summary>
        public Material Painted { get; }

        public MineTunnel(ScenarioUiKit kit, Transform root, MineTunnelOptions options)
        {
            this.kit = kit;
            this.options = options;
            List<Object> assets = kit.Assets;
            Library = CmvrCaveKit.BuildLibrary(assets);
            Painted = CmvrCaveKit.Pbr(assets, "MinePaint", null, Color.white, 1f, 0.38f, 0f, true);
            lens = kit.Unlit("RoofLampLens", LensOn);
            Statics = kit.NewObject("Statics", root);
            Dresser = new CmvrCaveKit.Dresser(assets, Library, Statics);
            for (int i = 0; i < rocks.Length; i++) rocks[i] = CmvrCaveKit.Rock(assets, options.seed + i * 17, ScenarioQuality.IsLow ? 4 : 6);

            shell = new CmvrCaveKit.Tunnel
            {
                origin = new Vector3(0f, 0f, options.startZ),
                length = options.endZ - options.startZ,
                halfWidth = HalfWidth,
                crownY = RoofHeight + 0.12f,
                seed = options.seed,
                step = ScenarioQuality.IsLow ? 0.35f : 0.25f,
                capStart = true,
                capEnd = true,
                drainOffset = -2f,
                ballastHalfWidth = options.rails ? 0.95f : 0.6f
            };
            CmvrCaveKit.Spawn("Shell", Statics, shell.Build(assets, "TunnelShell"), Library.Shell(), Vector3.zero, Quaternion.identity, Vector3.one);

            BuildSupports();
            BuildServices();
            BuildDebris();
            BuildLamps(root);
        }

        // ------------------------------------------------------------------
        //  Placement helpers
        // ------------------------------------------------------------------
        /// <summary>Point on the uneven floor.</summary>
        public Vector3 Ground(float x, float z)
        {
            return shell.FloorPoint(z - options.startZ, x);
        }

        /// <summary>Writer for painted parts that never move. Set the shape right after the call.</summary>
        public ScenarioMeshWriter Paint(Color color, Vector3 position = default, Vector3 euler = default, float scale = 1f)
        {
            return Paint(paint, color, position, euler, scale);
        }

        /// <summary>Same for a writer of a moving part. Vertex colors are not converted by Unity, so it is done here.</summary>
        public static ScenarioMeshWriter Paint(ScenarioMeshWriter writer, Color color, Vector3 position = default, Vector3 euler = default, float scale = 1f)
        {
            writer.Tint = color.linear;
            return writer.At(position, euler, scale);
        }

        /// <summary>Broken rock or coal resting on the floor.</summary>
        public void Rock(float x, float z, Vector3 size, float turn, bool coal, int variant)
        {
            Vector3 position = Ground(x, z) + Vector3.up * size.y * 0.36f;
            CmvrCaveKit.Spawn("Rock", Statics, rocks[variant % rocks.Length], new[] { coal ? Library.coalM : Library.rockM },
                              position, Quaternion.Euler(variant * 31f % 24f - 12f, turn, variant * 53f % 30f - 15f), size);
        }

        public void Model(string resource, Material material, Vector3 position, Vector3 euler)
        {
            CmvrCaveKit.Spawn(resource, Statics, CmvrCaveKit.ResourceMesh(resource), material, position, Quaternion.Euler(euler));
        }

        /// <summary>Sign board on two hangers. The text goes 0.034 m in front of its center.</summary>
        public void HangingBoard(Vector3 center, float width, float height)
        {
            float hanger = RoofHeight - center.y - height * 0.5f + 0.05f;
            foreach (float side in new[] { -1f, 1f })
                Paint(ScenarioUiKit.Raised, center + new Vector3(side * width * 0.34f, height * 0.5f + hanger * 0.5f - 0.02f, 0.01f)).Box(0.02f, hanger, 0.02f, 0.002f);
            Paint(ScenarioUiKit.Raised, center).Box(width, height, 0.05f, 0.012f);
            Paint(ScenarioUiKit.Graphite, center).Plate(width - 0.06f, height - 0.06f, 0.02f, 0.002f, -0.031f, -0.025f);
        }

        private bool IsDamaged(float z) => z > options.damagedFrom && z < options.damagedTo;

        // ------------------------------------------------------------------
        //  Fixed parts
        // ------------------------------------------------------------------
        private void BuildSupports()
        {
            float rise = RoofHeight - ArchLeg - 0.12f;
            Mesh arch = CmvrCaveKit.IBeamArch(kit.Assets, ArchHalfSpan, ArchLeg, rise);
            Mesh mesh = CmvrCaveKit.MeshLagging(kit.Assets, ArchHalfSpan, ArchLeg, rise, 0.085f, 1.65f, ArchSpacing);

            for (float z = options.startZ + 1f; z < options.endZ - 0.4f; z += ArchSpacing)
            {
                if (IsDamaged(z)) continue;
                CmvrCaveKit.Spawn("Arch", Statics, arch, Library.steelM, new Vector3(0f, 0f, z), Quaternion.identity);
                foreach (float side in new[] { -1f, 1f })
                {
                    Dresser.Box("FootPlate", new Vector3(side * ArchHalfSpan, 0.03f, z), Quaternion.identity, new Vector3(0.32f, 0.06f, 0.28f), Library.darkM);
                    Dresser.Box("Splice", new Vector3(side * ArchHalfSpan, ArchLeg + 0.05f, z), Quaternion.identity, new Vector3(0.19f, 0.26f, 0.15f), Library.darkM);
                }

                float middle = z + ArchSpacing * 0.5f;
                if (middle > options.endZ - 0.4f || IsDamaged(middle)) continue;
                if (z + ArchSpacing < options.endZ && !IsDamaged(z + ArchSpacing))
                    CmvrCaveKit.Spawn("RoofMesh", Statics, mesh, Library.galvMesh, new Vector3(0f, 0f, z), Quaternion.identity);
                foreach (int side in new[] { -1, 1 })
                    Dresser.RockBolt(shell.RibPoint(middle - options.startZ, side, 1.95f) - Vector3.right * (side * 0.02f), Vector3.left * side);
            }
            if (options.rails) Dresser.Railway(new Vector3(0f, 0f, options.startZ + 0.1f), Vector3.forward, options.endZ - options.startZ - 0.8f, 1.1f, options.seed);
        }

        private void BuildServices()
        {
            float from = options.startZ + 0.3f, to = options.endZ - 0.3f;
            List<Vector3> hangers = new List<Vector3>(), anchors = new List<Vector3>();
            for (float z = from + 0.4f; z < to; z += 2f)
            {
                hangers.Add(new Vector3(2.08f, 2.6f, z));
                anchors.Add(shell.RibPoint(z - options.startZ, 1, 2.6f) + Vector3.left * 0.01f);
            }
            Dresser.Cable(hangers, anchors, 0.09f);
            Dresser.PipeRun("AirMain", new Vector3(-2.02f, 0.55f, from), new Vector3(-2.02f, 0.55f, to), 0.06f, Library.airPipeM, 4f, Vector3.left);
            Dresser.PipeRun("WaterMain", new Vector3(-2.04f, 0.86f, from), new Vector3(-2.04f, 0.86f, to), 0.042f, Library.waterPipeM, 6f, Vector3.left);

            if (!options.ventDuct) return;
            List<float> straps = new List<float>();
            for (float along = 1f; along < to - from; along += ArchSpacing) straps.Add(along);
            Dresser.Duct(new Vector3(-1.45f, 2.6f, from), new Vector3(-1.45f, 2.6f, to), 0.22f, 4f, straps, 3f);
        }

        // Coal beds in the ribs and small rock along both sides, clear of the walkway.
        private void BuildDebris()
        {
            float length = options.endZ - options.startZ;
            Model("Geology/FracturedCoalRib", Library.coalM, new Vector3(HalfWidth - 0.02f, 0.02f, options.startZ + length * 0.42f), Vector3.zero);
            Model("Geology/ThinCoalSeam", Library.coalM, new Vector3(-HalfWidth, 0.95f, options.startZ + length * 0.55f), new Vector3(0f, 180f, 0f));

            int count = Mathf.FloorToInt(length * 1.6f * ScenarioQuality.Amount);
            for (int i = 0; i < count; i++)
            {
                float spread = CmvrCaveKit.Hash01(i, 1, options.seed), width = Mathf.Lerp(0.32f, 0.10f, spread);
                float side = CmvrCaveKit.Hash01(i, 2, options.seed) < 0.5f ? -1f : 1f;
                float z = options.startZ + 0.5f + (length - 1f) * CmvrCaveKit.Hash01(i, 3, options.seed);
                Rock(side * (HalfWidth - 0.10f - 0.34f * spread), z, new Vector3(width, width * 0.5f, width * 1.3f),
                     CmvrCaveKit.Hash01(i, 4, options.seed) * 180f, i % 3 != 0, i);
            }
        }

        private void BuildLamps(Transform root)
        {
            for (float z = options.startZ + 2.6f; z < options.endZ - 0.8f && lamps.Count < MaxLamps; z += LampSpacing)
            {
                Vector3 position = new Vector3(0.9f, 3.04f, z);
                Light light = kit.NewObject("RoofLight", root, position + Vector3.down * 0.2f).gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = LampRange;
                light.intensity = LampIntensity;
                light.color = CmvrCaveKit.Kelvin(2700f);
                light.shadows = LightShadows.None;
                lamps.Add(light);
                Dresser.Lamp(root, position, 3.26f, lens, light, light.color, glows, 0.38f);
            }
        }

        // ------------------------------------------------------------------
        //  Motion
        // ------------------------------------------------------------------
        /// <param name="level">1 is normal light.</param>
        public void Tick(Camera camera, float level)
        {
            if (!Mathf.Approximately(level, lampLevel))
            {
                lampLevel = level;
                foreach (Light lamp in lamps) lamp.intensity = LampIntensity * level;
                CmvrCaveKit.SetColor(lens, Color.Lerp(LensOff, LensOn, level));
            }
            glows.Update(camera, 1f);
        }

        // ------------------------------------------------------------------
        //  Combining
        // ------------------------------------------------------------------
        private sealed class Source
        {
            public readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector4> tangents = new List<Vector4>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color> colors = new List<Color>();
            public readonly int[][] triangles;

            public Source(Mesh mesh)
            {
                mesh.GetVertices(vertices);
                mesh.GetNormals(normals);
                mesh.GetTangents(tangents);
                mesh.GetUVs(0, uv);
                mesh.GetColors(colors);
                Fill(normals, Vector3.up);
                Fill(tangents, new Vector4(1f, 0f, 0f, 1f));
                Fill(uv, Vector2.zero);
                Fill(colors, Color.white);
                triangles = new int[mesh.subMeshCount][];
                for (int i = 0; i < triangles.Length; i++) triangles[i] = mesh.GetTriangles(i);
            }

            // Imported models have no vertex colors.
            private void Fill<T>(List<T> list, T value)
            {
                if (list.Count == vertices.Count) return;
                list.Clear();
                for (int i = 0; i < vertices.Count; i++) list.Add(value);
            }
        }

        private sealed class Batch
        {
            public readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector4> tangents = new List<Vector4>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> triangles = new List<int>();
            public int visit = -1;
            public readonly Dictionary<int, int> added = new Dictionary<int, int>(); // source vertex to batch vertex

            public Mesh ToMesh(string name)
            {
                Mesh mesh = new Mesh { name = name };
                if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTangents(tangents);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>Joins everything under Statics. The separate objects and the meshes only they used are removed.</summary>
        public void Combine(Transform root)
        {
            kit.NewMesh("Painted", Statics, paint.ToMesh(kit.Assets, "PaintedParts"), Painted);

            Dictionary<Mesh, Source> sources = new Dictionary<Mesh, Source>();
            Dictionary<(Material, int), Batch> batches = new Dictionary<(Material, int), Batch>();
            int visit = 0;
            foreach (MeshFilter filter in Statics.GetComponentsInChildren<MeshFilter>())
            {
                Source source;
                if (!sources.TryGetValue(filter.sharedMesh, out source))
                    sources.Add(filter.sharedMesh, source = new Source(filter.sharedMesh));

                Material[] materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                Matrix4x4 matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Matrix4x4 normalMatrix = matrix.inverse.transpose;
                for (int part = 0; part < source.triangles.Length; part++)
                    Add(batches, source, source.triangles[part], materials[Mathf.Min(part, materials.Length - 1)], matrix, normalMatrix, visit++);
            }

            Transform combined = kit.NewObject("Combined", root);
            foreach (KeyValuePair<(Material material, int stretch), Batch> pair in batches)
            {
                Mesh mesh = CmvrCaveKit.Track(kit.Assets, pair.Value.ToMesh(pair.Key.material.name + "_" + pair.Key.stretch));
                if (Application.isPlaying) mesh.UploadMeshData(true); // the copy in main memory is no longer needed
                kit.NewMesh(mesh.name, combined, mesh, pair.Key.material);
            }

            Statics.gameObject.SetActive(false);
            Statics.SetParent(null, false);
            ScenarioUiKit.Release(Statics.gameObject);
            ReleaseUnused(sources.Keys, root);
        }

        private void Add(Dictionary<(Material, int), Batch> batches, Source source, int[] triangles, Material material,
                         Matrix4x4 matrix, Matrix4x4 normalMatrix, int visit)
        {
            bool isShell = System.Array.IndexOf(Library.Shell(), material) >= 0;
            float stretch = isShell ? ShellStretch : PropStretch;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 center = (source.vertices[triangles[i]] + source.vertices[triangles[i + 1]] + source.vertices[triangles[i + 2]]) / 3f;
                int index = Mathf.FloorToInt((matrix.MultiplyPoint3x4(center).z - options.startZ) / stretch);

                Batch batch;
                if (!batches.TryGetValue((material, index), out batch)) batches.Add((material, index), batch = new Batch());
                if (batch.visit != visit)
                {
                    batch.visit = visit;
                    batch.added.Clear();
                }
                for (int corner = 0; corner < 3; corner++)
                {
                    int from = triangles[i + corner], to;
                    if (!batch.added.TryGetValue(from, out to))
                    {
                        to = batch.vertices.Count;
                        batch.added.Add(from, to);
                        Vector4 tangent = source.tangents[from];
                        Vector3 direction = matrix.MultiplyVector(new Vector3(tangent.x, tangent.y, tangent.z)).normalized;
                        batch.vertices.Add(matrix.MultiplyPoint3x4(source.vertices[from]));
                        batch.normals.Add(normalMatrix.MultiplyVector(source.normals[from]).normalized);
                        batch.tangents.Add(new Vector4(direction.x, direction.y, direction.z, tangent.w));
                        batch.uv.Add(source.uv[from]);
                        batch.colors.Add(source.colors[from]);
                    }
                    batch.triangles.Add(to);
                }
            }
        }

        // Meshes loaded from Resources are not in the kit's list, so they are never destroyed here.
        private void ReleaseUnused(ICollection<Mesh> candidates, Transform root)
        {
            HashSet<Object> unused = new HashSet<Object>(candidates);
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true)) unused.Remove(filter.sharedMesh);
            unused.IntersectWith(kit.Assets);
            kit.Assets.RemoveAll(unused.Contains);
            foreach (Object mesh in unused) ScenarioUiKit.Release(mesh);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using CoalMineVR.Scenarios;
using Object = UnityEngine.Object;

namespace CoalMineVR.Conveyor
{
    /// <summary>
    /// Tuning fields of the conveyor. They set how it looks and sounds and are not mine data.
    /// Values are also limited in code, so a value set from a script is safe too.
    /// </summary>
    [Serializable]
    public sealed class CoalConveyorSettings
    {
        [Range(0f, 3f), Tooltip("Belt speed in metres per second. Coal, rollers, drums and sound follow it.")]
        public float beltSpeed = 1f;
        [Range(0f, 20f), Tooltip("Lumps loaded per second. Loading waits when there is no free space or no free lump.")]
        public float spawnRate = 5f;
        [Range(10, 150), Tooltip("Size of the lump pool. The number of lump objects never changes while running. Low quality uses half.")]
        public int maximumPieces = 90;
        [Range(0.3f, 0.6f), Tooltip("Belt width in metres. Narrowed automatically if it does not fit beside the walkway.")]
        public float beltWidth = 0.5f;
        [Range(0.5f, 0.9f), Tooltip("Height of the loaded belt above the floor in metres.")]
        public float beltHeight = 0.8f;
        [Range(-0.2f, 0.2f), Tooltip("Moves the belt sideways, positive towards the rib. Limited to the reserved space.")]
        public float sideOffset = 0f;
        [Range(0.06f, 0.25f), Tooltip("Smallest lump, longest dimension in metres.")]
        public float pieceSizeMin = 0.1f;
        [Range(0.06f, 0.25f), Tooltip("Largest lump, longest dimension in metres.")]
        public float pieceSizeMax = 0.2f;
        [Tooltip("The belt is already running when the drill starts.")]
        public bool runAtStart = true;
        [Range(0f, 10f), Tooltip("Seconds to reach full speed.")]
        public float startRampSeconds = 4f;
        [Range(0f, 10f), Tooltip("Seconds to stop. An emergency stop is quicker by a fixed factor.")]
        public float stopRampSeconds = 3f;
        [Range(0f, 1f), Tooltip("Volume of the motor and roller sound beside the belt.")]
        public float soundVolume = 0.5f;
    }

    /// <summary>Floor space reserved for the conveyor, in the local space of its parent. Coal runs towards endZ.</summary>
    public readonly struct ConveyorSpace
    {
        public readonly float StartZ, EndZ, WalkwayX, RibX;

        public ConveyorSpace(float startZ, float endZ, float walkwayX, float ribX)
        {
            StartZ = startZ;
            EndZ = endZ;
            WalkwayX = walkwayX;
            RibX = ribX;
        }

        public float Length => EndZ - StartZ;
        public float Width => RibX - WalkwayX;
    }

    /// <summary>Cross-section of the troughed belt: a flat middle third and two raised wings.</summary>
    public readonly struct BeltShape
    {
        /// <summary>Space needed beyond the belt edge, for the pull-cord and for the drive guard.</summary>
        public const float WalkwayMargin = 0.17f, RibMargin = 0.12f;
        public const float WingAngle = 30f * Mathf.Deg2Rad;

        public readonly float Width;
        /// <summary>Belt centre line, measured from the middle of the reserved space.</summary>
        public readonly float Centre;

        private BeltShape(float width, float centre)
        {
            Width = width;
            Centre = centre;
        }

        /// <summary>Fits the wanted width and offset into the reserved space.</summary>
        public static BeltShape Fit(float wantedWidth, float wantedOffset, float spaceWidth)
        {
            float room = spaceWidth - WalkwayMargin - RibMargin;
            float width = Mathf.Min(ConveyorMath.Limit(wantedWidth, 0.3f, 0.6f), room);
            float low = WalkwayMargin + width * 0.5f - spaceWidth * 0.5f;
            float high = spaceWidth * 0.5f - RibMargin - width * 0.5f;
            return new BeltShape(width, ConveyorMath.Limit((low + high) * 0.5f + wantedOffset, low, high));
        }

        public float Half => Width * 0.5f;
        public float Flat => Width / 6f;
        public float Wing => Width / 3f;
        public float TroughHalf => Flat + Wing * Mathf.Cos(WingAngle);

        /// <summary>Position of a point of the belt. Trough is 0 for a flat belt and 1 for the full trough.</summary>
        public Vector2 Point(float across, float trough)
        {
            float beyond = Mathf.Max(Mathf.Abs(across) - Flat, 0f);
            float angle = WingAngle * trough;
            float x = Mathf.Min(Mathf.Abs(across), Flat) + beyond * Mathf.Cos(angle);
            return new Vector2(across < 0f ? -x : x, beyond * Mathf.Sin(angle));
        }

        /// <summary>Height of the belt surface above its middle.</summary>
        public float Surface(float x, float trough)
        {
            return Mathf.Max(Mathf.Abs(x) - Flat, 0f) * Mathf.Tan(WingAngle * trough);
        }
    }

    public static class ConveyorMath
    {
        /// <summary>Clamp that also turns "not a number" into the lower limit.</summary>
        public static float Limit(float value, float min, float max)
        {
            return value >= min ? Mathf.Min(value, max) : min;
        }
    }

    /// <summary>
    /// Speed ramp and travelled distance. Belt, rollers, drums, coal and sound all read this one
    /// distance and speed, so they cannot drift apart.
    /// </summary>
    public sealed class BeltDrive
    {
        public const float MaxSpeed = 3f;
        private const float EmergencyRampFactor = 0.35f;

        private float ramp;

        public bool Running { get; private set; }
        public bool EmergencyStopped { get; private set; }
        /// <summary>0 at rest, 1 at full speed.</summary>
        public float Throttle { get; private set; }
        public float Speed { get; private set; }
        public double Travel { get; private set; }

        public void Start(bool atFullSpeed)
        {
            Running = true;
            EmergencyStopped = false;
            if (atFullSpeed) ramp = 1f;
        }

        public void Stop()
        {
            Running = false;
        }

        public void EmergencyStop()
        {
            Running = false;
            EmergencyStopped = true;
        }

        /// <summary>Returns the distance the belt moved.</summary>
        public float Advance(float deltaTime, float beltSpeed, float startSeconds, float stopSeconds)
        {
            float target = Running ? 1f : 0f;
            float seconds = Running ? startSeconds : EmergencyStopped ? stopSeconds * EmergencyRampFactor : stopSeconds;
            ramp = seconds > 0f ? Mathf.MoveTowards(ramp, target, deltaTime / seconds) : target;
            Throttle = Mathf.SmoothStep(0f, 1f, ramp);
            Speed = ConveyorMath.Limit(beltSpeed, 0f, MaxSpeed) * Throttle;
            float distance = Speed * deltaTime;
            Travel += distance;
            return distance;
        }

        /// <summary>Turn of a drum whose surface moves with the belt. Positive X rotation carries the top towards +Z.</summary>
        public float Degrees(float radius)
        {
            return (float)(Travel / radius * (180.0 / Math.PI) % 360.0);
        }

        /// <summary>
        /// Texture offset for a surface whose V coordinate grows along the travel, one unit per tile.
        /// Stays between -1 and 0: a whole tile is the same picture, so the wrap is invisible.
        /// </summary>
        public float Scroll(float tileLength)
        {
            double tiles = Travel / tileLength;
            return (float)(Math.Floor(tiles) - tiles);
        }
    }

    /// <summary>Irregular coal lumps built from a subdivided icosahedron with flat fracture faces.</summary>
    public static class CoalLumps
    {
        public const int ShapeCount = 8;

        /// <summary>Three vertex indices per face, shared by all lumps.</summary>
        public static readonly int[] Faces;
        /// <summary>The same without the subdivision, for low quality. Uses only the first vertices of a shape.</summary>
        public static readonly int[] CoarseFaces;
        public const int CoarseVertices = 12;
        private static readonly Vector3[] Directions;

        static CoalLumps()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> points = new List<Vector3>
            {
                new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
                new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
                new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
            };
            int[] coarse =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            CoarseFaces = coarse;

            Dictionary<int, int> middles = new Dictionary<int, int>();
            List<int> fine = new List<int>();
            for (int i = 0; i < coarse.Length; i += 3)
            {
                int a = coarse[i], b = coarse[i + 1], c = coarse[i + 2];
                int ab = Middle(points, middles, a, b), bc = Middle(points, middles, b, c), ca = Middle(points, middles, c, a);
                fine.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            Faces = fine.ToArray();
            Directions = new Vector3[points.Count];
            for (int i = 0; i < Directions.Length; i++) Directions[i] = points[i].normalized;
        }

        private static int Middle(List<Vector3> points, Dictionary<int, int> middles, int a, int b)
        {
            int key = Mathf.Min(a, b) * 100 + Mathf.Max(a, b);
            if (middles.TryGetValue(key, out int index)) return index;
            points.Add((points[a] + points[b]) * 0.5f);
            middles[key] = points.Count - 1;
            return points.Count - 1;
        }

        /// <summary>Vertices of one lump. The farthest vertex is 0.5 from the centre, so size is the longest dimension.</summary>
        public static Vector3[] Shape(int index)
        {
            int seed = 710 + index * 13;
            Vector3 offset = new Vector3(seed * 0.37f, seed * 0.71f, seed * 0.13f);
            Vector3 stretch = new Vector3(1f, Mathf.Lerp(0.62f, 0.85f, Hash(1, seed)), Mathf.Lerp(0.7f, 0.95f, Hash(2, seed)));
            Vector3[] shape = new Vector3[Directions.Length];
            for (int i = 0; i < shape.Length; i++)
                shape[i] = Vector3.Scale(Directions[i] * (0.8f + 0.4f * CmvrCaveKit.Fbm3(Directions[i] * 1.6f + offset, 2, seed)), stretch);

            for (int cut = 0; cut < 7; cut++)
            {
                Vector3 normal = new Vector3(Hash(cut + 10, seed) - 0.5f, Hash(cut + 20, seed) - 0.5f, Hash(cut + 30, seed) - 0.5f).normalized;
                float limit = Mathf.Lerp(0.55f, 0.72f, Hash(cut + 40, seed));
                for (int i = 0; i < shape.Length; i++)
                    shape[i] -= normal * Mathf.Max(Vector3.Dot(shape[i], normal) - limit, 0f);
            }

            Vector3 middle = Vector3.zero;
            foreach (Vector3 point in shape) middle += point / shape.Length;
            float reach = 0f;
            for (int i = 0; i < shape.Length; i++)
            {
                shape[i] -= middle;
                reach = Mathf.Max(reach, shape[i].magnitude);
            }
            for (int i = 0; i < shape.Length; i++) shape[i] *= 0.5f / reach;
            return shape;
        }

        private static float Hash(int index, int seed)
        {
            return CmvrCaveKit.Hash01(index, 3, seed);
        }

        /// <summary>Height of the lump's centre at which it touches the belt without cutting into it.</summary>
        public static float Seat(Vector3[] shape, Quaternion rotation, float size, float lateral, BeltShape belt, float trough)
        {
            float height = float.MinValue;
            for (int i = 0; i < shape.Length; i++)
            {
                Vector3 point = rotation * shape[i] * size;
                height = Mathf.Max(height, belt.Surface(lateral + point.x, trough) - point.y);
            }
            return height;
        }
    }

    /// <summary>
    /// Pool of coal lumps on the belt. A lump is loaded at distance 0, rides to the head drum, drops
    /// inside the closed chute and returns to the pool. One loop moves all lumps and nothing is
    /// allocated while running.
    /// </summary>
    public sealed class CoalFlow
    {
        public enum State { Pooled, Riding, Falling }

        public struct Piece
        {
            public State state;
            /// <summary>Times this lump was loaded. Also tells the view when to refresh size and rotation.</summary>
            public int uses;
            public float size, lateral, distance;
            /// <summary>Centre height above the belt middle, on the full trough and on the flat belt.</summary>
            public float seatTrough, seatFlat;
            public float fallTime, fallSpeed;
            public Quaternion rotation;
        }

        /// <summary>Smallest gap kept between the bounding spheres of two lumps, in metres.</summary>
        public const float Clearance = 0.015f;
        /// <summary>Depth below the head drum at which a lump is well inside the closed chute.</summary>
        public const float FallDepth = 0.5f;
        public const float Gravity = 9.81f;
        private const float StepLength = 0.05f;
        private const int MaxSubSteps = 64;

        private readonly Piece[] pieces;
        private readonly Vector3[][] shapes;
        private readonly BeltShape belt;
        private readonly float rideLength, sizeMin, sizeMax, fallSeconds;

        // Pooled lumps wait in a ring, so all of them take turns.
        private readonly int[] pool;
        private int poolHead;

        private uint random;
        private float feed;
        private float nextSize;
        private int nextLane, nextTurn;

        public CoalFlow(int count, float rideLength, BeltShape belt, float sizeMin, float sizeMax, Vector3[][] shapes, uint seed = 2027)
        {
            this.rideLength = rideLength;
            this.belt = belt;
            this.shapes = shapes;
            // A lump may cover at most about half of the trough.
            float largest = belt.TroughHalf * 1.1f;
            this.sizeMin = ConveyorMath.Limit(sizeMin, 0.04f, largest);
            this.sizeMax = ConveyorMath.Limit(sizeMax, this.sizeMin, largest);
            fallSeconds = Mathf.Sqrt(2f * FallDepth / Gravity);
            random = seed | 1u;

            pieces = new Piece[Mathf.Clamp(count, 1, 500)];
            pool = new int[pieces.Length];
            for (int i = 0; i < pool.Length; i++) pool[i] = i;
            Pooled = pool.Length;
            DrawNext();
        }

        public int Count => pieces.Length;
        public int Pooled { get; private set; }
        public int Falling { get; private set; }
        public int Recycled { get; private set; }
        public float RideLength => rideLength;

        public ref readonly Piece this[int index] => ref pieces[index];

        public Vector3[] ShapeOf(int index)
        {
            return shapes[index % shapes.Length];
        }

        /// <summary>Lumps per metre of belt, limited to what the pool can cover so that they stay evenly spread.</summary>
        public float Density(float spawnRate, float beltSpeed)
        {
            float speed = ConveyorMath.Limit(beltSpeed, 0.1f, BeltDrive.MaxSpeed);
            float wanted = ConveyorMath.Limit(spawnRate, 0f, 1000f) / speed;
            return Mathf.Min(wanted, pieces.Length / (rideLength + speed * fallSeconds + StepLength));
        }

        /// <summary>Loads the belt as if it had been running for one full pass.</summary>
        public void Prefill(float density)
        {
            for (float done = 0f; done < rideLength; done += StepLength) Step(StepLength, StepLength, 1f, density);
        }

        /// <summary>Moves everything. Long frames are split so that loading stays even.</summary>
        public void Step(float distance, float deltaTime, float speed, float density)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt(distance / StepLength), 1, MaxSubSteps);
            for (int i = 0; i < steps; i++)
            {
                Move(distance / steps, deltaTime / steps, speed);
                Feed(distance / steps * density);
            }
        }

        private void Move(float distance, float deltaTime, float speed)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                ref Piece piece = ref pieces[i];
                if (piece.state == State.Riding)
                {
                    piece.distance += distance;
                    if (piece.distance < rideLength) continue;
                    piece.state = State.Falling;
                    piece.fallTime = 0f;
                    piece.fallSpeed = speed;
                    Falling++;
                }
                else if (piece.state == State.Falling)
                {
                    piece.fallTime += deltaTime;
                    if (piece.fallTime < fallSeconds) continue;
                    piece.state = State.Pooled;
                    pool[(poolHead + Pooled) % pool.Length] = i;
                    Pooled++;
                    Falling--;
                    Recycled++;
                }
            }
        }

        private void Feed(float amount)
        {
            // At most one lump is owed, so a blocked belt is not followed by a burst.
            feed = Mathf.Min(feed + amount, 2f);
            if (feed >= 1f && TryLoad()) feed -= 1f;
        }

        private bool TryLoad()
        {
            if (Pooled == 0) return false;
            float radius = nextSize * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                int lane = (nextLane + i * nextTurn) % 3 - 1;
                float lateral = lane * Mathf.Max(belt.TroughHalf - 0.01f - radius, 0f);
                if (!IsClear(lateral, radius)) continue;
                Load(lateral);
                return true;
            }
            return false; // no room yet: the same lump is tried again after the belt has moved on
        }

        private bool IsClear(float lateral, float radius)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].state != State.Riding) continue;
                float across = pieces[i].lateral - lateral;
                float along = pieces[i].distance;
                float reach = pieces[i].size * 0.5f + radius + Clearance;
                if (across * across + along * along < reach * reach) return false;
            }
            return true;
        }

        private void Load(float lateral)
        {
            int index = pool[poolHead];
            poolHead = (poolHead + 1) % pool.Length;
            Pooled--;

            ref Piece piece = ref pieces[index];
            piece.state = State.Riding;
            piece.uses++;
            piece.size = nextSize;
            piece.lateral = lateral;
            piece.distance = 0f;
            piece.rotation = RandomRotation();
            piece.seatTrough = CoalLumps.Seat(ShapeOf(index), piece.rotation, piece.size, lateral, belt, 1f);
            piece.seatFlat = CoalLumps.Seat(ShapeOf(index), piece.rotation, piece.size, lateral, belt, 0f);
            DrawNext();
        }

        private void DrawNext()
        {
            float pick = Random01();
            nextSize = Mathf.Lerp(sizeMin, sizeMax, pick * pick); // more small lumps than large ones
            nextLane = (int)(Random01() * 2.999f);
            nextTurn = Random01() < 0.5f ? 1 : 2;
        }

        private Quaternion RandomRotation()
        {
            float a = Random01(), b = Random01() * Mathf.PI * 2f, c = Random01() * Mathf.PI * 2f;
            float low = Mathf.Sqrt(1f - a), high = Mathf.Sqrt(a);
            return new Quaternion(low * Mathf.Sin(b), low * Mathf.Cos(b), high * Mathf.Sin(c), high * Mathf.Cos(c));
        }

        private float Random01()
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return (random & 0xffffff) / (float)0x1000000;
        }

        /// <summary>Smallest free distance between any two riding lumps. For tests.</summary>
        public float SmallestGap()
        {
            float smallest = float.MaxValue;
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].state != State.Riding) continue;
                for (int j = i + 1; j < pieces.Length; j++)
                {
                    if (pieces[j].state != State.Riding) continue;
                    Vector2 apart = new Vector2(pieces[i].lateral - pieces[j].lateral, pieces[i].distance - pieces[j].distance);
                    smallest = Mathf.Min(smallest, apart.magnitude - (pieces[i].size + pieces[j].size) * 0.5f);
                }
            }
            return smallest;
        }
    }

    /// <summary>
    /// Geometry of the conveyor in its own space: X across (negative is the walkway side), Y up from the
    /// floor, Z along the travel. Parts are cut into segments because the phone lights each object with
    /// only a few lamps, so one 16 m object would be lit wrongly.
    /// </summary>
    internal sealed class ConveyorBody
    {
        public enum Part { Steel, Dark, Paint, Red, Mesh, Belt, Fines, Rollers, Lens }

        public const int Segments = 4;
        public const float DrumRadius = 0.15f;
        /// <summary>A third of the drum radius, so that one texture tile fits both circumferences exactly.</summary>
        public const float RollerRadius = DrumRadius / 3f;
        public const float RollerTile = 2f * Mathf.PI * RollerRadius;
        public const float FinesTile = 0.6f;
        /// <summary>Centre of the tail drum, start and end of the loading box, and the point where lumps are loaded.</summary>
        public const float TailZ = 0.25f, BoxStart = 0.55f, BoxEnd = 1.55f, LoadZ = 0.95f;

        private const float Thickness = 0.008f;
        private const float WrapRadius = DrumRadius + Thickness;
        private const float CoverHeight = 0.34f;   // covers above the belt
        private const float Buried = -0.06f;       // the floor is uneven, so feet reach a little below it
        private const float FinesDepth = 0.03f;

        private readonly CmvrCaveKit.MeshBuilder[,] builders;
        private readonly BeltShape belt;
        private readonly float length, height, half;

        public ConveyorBody(BeltShape belt, float length, float height)
        {
            this.belt = belt;
            this.length = length;
            this.height = height;
            half = belt.Half;
            builders = new CmvrCaveKit.MeshBuilder[Segments, Enum.GetValues(typeof(Part)).Length];

            float loop = 2f * (HeadZ - TailZ) + 2f * Mathf.PI * WrapRadius;
            BeltTile = loop / Mathf.Max(1, Mathf.RoundToInt(loop / 3f));

            BuildBelt();
            BuildFines();
            BuildFrame();
            BuildIdlers();
            BuildTailGuard();
            BuildLoadingBox();
            BuildDischarge();
            BuildDrive();
            BuildPullCord();
        }

        public float Height => height;
        public float HeadZ => length - 0.55f;
        public float HoodStart => length - 1.15f;
        public float DrumY => height - WrapRadius;
        /// <summary>Length of one belt texture tile. The whole loop holds a whole number of tiles.</summary>
        public float BeltTile { get; }
        public Bounds HeapSpace => new Bounds(new Vector3(0f, height + CoverHeight + 0.22f, (BoxStart + BoxEnd) * 0.5f),
                                              new Vector3(2f * (half + 0.073f), 0.16f, BoxEnd - BoxStart + 0.02f));

        /// <summary>Null when the segment has no such part.</summary>
        public CmvrCaveKit.MeshBuilder Get(int segment, Part part)
        {
            return builders[segment, (int)part];
        }

        /// <summary>1 on the troughed run, falling to 0 where the belt flattens towards the drums.</summary>
        public float Trough(float z)
        {
            return Mathf.Min(Mathf.InverseLerp(TailZ, LoadZ - 0.1f, z), Mathf.InverseLerp(HeadZ, HeadZ - 0.8f, z));
        }

        // ------------------------------------------------------------------
        //  Belt and fine coal
        // ------------------------------------------------------------------
        private struct Ring
        {
            public Vector3 centre, outward;
            public float trough, v;
        }

        /// <summary>Belt loop by distance: loaded run, head drum, return run, tail drum.</summary>
        private Ring RingAt(float distance)
        {
            float run = HeadZ - TailZ, wrap = Mathf.PI * WrapRadius;
            Ring ring = new Ring { v = distance / BeltTile, outward = Vector3.up };
            if (distance <= run)
            {
                ring.centre = new Vector3(0f, height, TailZ + distance);
                ring.trough = Trough(TailZ + distance);
            }
            else if (distance <= run + wrap)
            {
                float angle = (distance - run) / WrapRadius;
                ring.outward = new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle));
                ring.centre = new Vector3(0f, DrumY, HeadZ) + ring.outward * WrapRadius;
            }
            else if (distance <= 2f * run + wrap)
            {
                ring.outward = Vector3.down;
                ring.centre = new Vector3(0f, height - 2f * WrapRadius, HeadZ - (distance - run - wrap));
            }
            else
            {
                float angle = (distance - 2f * run - wrap) / WrapRadius;
                ring.outward = new Vector3(0f, -Mathf.Cos(angle), -Mathf.Sin(angle));
                ring.centre = new Vector3(0f, DrumY, TailZ) + ring.outward * WrapRadius;
            }
            return ring;
        }

        private void BuildBelt()
        {
            float run = HeadZ - TailZ, wrap = Mathf.PI * WrapRadius;
            for (int s = 0; s < Segments; s++)
            {
                float from = Mathf.Max(SegmentStart(s), TailZ), to = Mathf.Min(SegmentStart(s + 1), HeadZ);
                BeltStrip(from - TailZ, to - TailZ, 0.2f);
                BeltStrip(run + wrap + HeadZ - to, run + wrap + HeadZ - from, 1f);
            }
            BeltStrip(run, run + wrap, wrap / 12f);
            BeltStrip(2f * run + wrap, 2f * (run + wrap), wrap / 12f);
        }

        private void BeltStrip(float from, float to, float step)
        {
            const float fold = 0.015f;
            float[] across = { -half, -belt.Flat - fold, -belt.Flat + fold, belt.Flat - fold, belt.Flat + fold, half };
            int rings = Mathf.Max(1, Mathf.CeilToInt((to - from) / step - 0.001f)) + 1;
            CmvrCaveKit.MeshBuilder b = Builder(Part.Belt, RingAt((from + to) * 0.5f).centre.z);

            // Outer face, inner face, then the two edges.
            for (int face = 0; face < 2; face++)
            {
                int first = b.v.Count;
                for (int i = 0; i < rings; i++)
                {
                    Ring ring = RingAt(Mathf.Lerp(from, to, (float)i / (rings - 1)));
                    foreach (float u in across) b.Vert(OnBelt(ring, u, face == 1), new Vector2(u / belt.Width + 0.5f, ring.v), Color.white);
                }
                for (int i = 0; i < rings - 1; i++)
                {
                    Vector3 outward = RingAt(Mathf.Lerp(from, to, (i + 0.5f) / (rings - 1))).outward;
                    for (int k = 0; k < across.Length - 1; k++)
                    {
                        int a = first + i * across.Length + k;
                        b.QuadFacing(0, a, a + 1, a + across.Length + 1, a + across.Length, face == 0 ? outward : -outward);
                    }
                }
            }
            foreach (float u in new[] { -half, half })
            {
                int first = b.v.Count;
                for (int i = 0; i < rings; i++)
                {
                    Ring ring = RingAt(Mathf.Lerp(from, to, (float)i / (rings - 1)));
                    b.Vert(OnBelt(ring, u, false), new Vector2(u / belt.Width + 0.5f, ring.v), Color.white);
                    b.Vert(OnBelt(ring, u, true), new Vector2(u / belt.Width + 0.5f, ring.v), Color.white);
                }
                for (int i = 0; i < rings - 1; i++)
                    b.QuadFacing(0, first + i * 2, first + i * 2 + 1, first + i * 2 + 3, first + i * 2 + 2, new Vector3(u, 0f, 0f));
            }
        }

        private Vector3 OnBelt(Ring ring, float across, bool inner)
        {
            Vector2 point = belt.Point(across, ring.trough);
            return ring.centre + Vector3.right * point.x + ring.outward * (point.y - (inner ? Thickness : 0f));
        }

        /// <summary>
        /// Thin bed of fine coal. Its section is the same everywhere and only the texture moves; bumps in
        /// the mesh would stand still while the coal runs.
        /// </summary>
        private void BuildFines()
        {
            const int columns = 8;
            float edge = belt.TroughHalf * 0.84f;
            for (int s = 0; s < Segments; s++)
            {
                float from = Mathf.Max(SegmentStart(s), LoadZ - 0.2f), to = Mathf.Min(SegmentStart(s + 1), HeadZ);
                int rings = Mathf.CeilToInt((to - from) / 0.2f) + 1;
                CmvrCaveKit.MeshBuilder b = Builder(Part.Fines, (from + to) * 0.5f);
                int first = b.v.Count;
                for (int i = 0; i < rings; i++)
                {
                    float z = Mathf.Lerp(from, to, (float)i / (rings - 1)), trough = Trough(z);
                    for (int k = 0; k <= columns; k++)
                    {
                        float t = (float)k / columns, x = Mathf.Lerp(-edge, edge, t), side = x / edge;
                        float y = Mathf.Lerp(FinesDepth, belt.Surface(edge, trough) + 0.002f, side * side);
                        b.Vert(new Vector3(x, height + Mathf.Max(y, belt.Surface(x, trough) + 0.002f), z), new Vector2(t, z / FinesTile), Color.white);
                    }
                }
                for (int i = 0; i < rings - 1; i++)
                    for (int k = 0; k < columns; k++)
                    {
                        int a = first + i * (columns + 1) + k;
                        b.QuadFacing(0, a, a + 1, a + columns + 2, a + columns + 1, Vector3.up);
                    }
            }
        }

        // ------------------------------------------------------------------
        //  Frame, legs and rollers
        // ------------------------------------------------------------------
        private float FrameX => half + 0.045f;
        private float FrameY => height - 0.16f;

        private void BuildFrame()
        {
            foreach (float side in Sides)
            {
                Run(Part.Steel, new Vector2(side * FrameX, FrameY), 0.06f, HoodStart, 0.016f, 0.1f);
                Run(Part.Steel, new Vector2(side * FrameX, FrameY + 0.045f), 0.06f, HoodStart, 0.04f, 0.01f);
                Run(Part.Steel, new Vector2(side * FrameX, FrameY - 0.045f), 0.06f, HoodStart, 0.04f, 0.01f);
            }
            foreach (float z in Legs())
            {
                foreach (float side in Sides)
                {
                    Box(Part.Steel, new Vector3(side * FrameX, (FrameY - 0.05f + Buried) * 0.5f, z), new Vector3(0.05f, FrameY - 0.05f - Buried, 0.05f));
                    Box(Part.Dark, new Vector3(side * FrameX, -0.025f, z), new Vector3(0.13f, 0.07f, 0.14f));
                }
                Box(Part.Steel, new Vector3(0f, 0.2f, z), new Vector3(2f * FrameX, 0.04f, 0.03f));
            }
        }

        private float[] Legs()
        {
            return Spread(0.35f, length - 1.95f, 1.9f);
        }

        private void BuildIdlers()
        {
            const float drop = RollerRadius + Thickness;
            float sin = Mathf.Sin(BeltShape.WingAngle), cos = Mathf.Cos(BeltShape.WingAngle);

            // Three-roller sets under the loaded run.
            foreach (float z in Spread(LoadZ - 0.1f, HeadZ - 0.85f, 1.2f))
            {
                Roller(new Vector3(0f, height - drop, z), Vector3.right, belt.Flat * 1.92f, 1f);
                Box(Part.Dark, new Vector3(0f, height - 0.145f, z), new Vector3(2f * FrameX, 0.03f, 0.045f));
                foreach (float side in Sides)
                {
                    Vector3 axis = new Vector3(side * cos, sin, 0f);
                    Vector3 start = new Vector3(side * (belt.Flat + sin * drop), height - cos * drop, z);
                    Roller(start + axis * (belt.Wing * 0.53f), axis, belt.Wing * 0.86f, 1f);

                    Vector3 end = start + axis * (belt.Wing * 0.99f);
                    Post(new Vector3(side * (belt.Flat + 0.012f), height - drop + 0.005f, z));
                    Post(end);
                }
            }
            // Single rollers under the return run, which moves the other way.
            foreach (float z in Spread(1.2f, length - 1.8f, 2.4f))
            {
                float y = height - 2f * WrapRadius - RollerRadius;
                Roller(new Vector3(0f, y, z), Vector3.right, belt.Width + 0.01f, -1f);
                foreach (float side in Sides)
                    Box(Part.Dark, new Vector3(side * (half + 0.03f), (y - 0.02f + FrameY) * 0.5f, z), new Vector3(0.008f, FrameY - y + 0.02f, 0.05f));
            }
        }

        private void Post(Vector3 top)
        {
            float bottom = height - 0.135f;
            Box(Part.Dark, new Vector3(top.x, (top.y + bottom) * 0.5f, top.z), new Vector3(0.01f, top.y - bottom, 0.035f));
        }

        /// <summary>
        /// Roller surface. The texture runs around it in the direction of turning, so scrolling the
        /// texture at belt speed is the same picture as turning the roller, without one object each.
        /// </summary>
        private void Roller(Vector3 centre, Vector3 axis, float rollerLength, float turn)
        {
            int sides = ScenarioQuality.IsLow ? 8 : 12;
            CmvrCaveKit.MeshBuilder b = Builder(Part.Rollers, centre.z);
            Vector3 up = Vector3.Cross(Vector3.forward, axis);
            if (up.y < 0f) up = -up;
            int first = b.v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float angle = ((float)i / sides - 0.5f) * Mathf.PI * 2f; // the seam is at the bottom
                Vector3 radial = up * Mathf.Cos(angle) + Vector3.forward * (turn * Mathf.Sin(angle));
                for (int end = -1; end <= 1; end += 2)
                    b.Vert(centre + axis * (end * rollerLength * 0.5f) + radial * RollerRadius,
                           new Vector2(end * rollerLength * 0.5f / RollerTile, (float)i / sides), Color.white);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = first + i * 2;
                Vector3 facing = (b.v[a] + b.v[a + 1] + b.v[a + 2] + b.v[a + 3]) * 0.25f - centre;
                b.QuadFacing(0, a, a + 1, a + 3, a + 2, facing);
            }
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 middle = centre + axis * (end * rollerLength * 0.5f);
                Tube(Part.Dark, middle - axis * (end * 0.004f), middle + axis * (end * 0.002f), RollerRadius * 0.98f, sides);
                Tube(Part.Dark, middle, middle + axis * (end * 0.012f), 0.012f, 6);
            }
        }

        // ------------------------------------------------------------------
        //  Guards, loading and discharge
        // ------------------------------------------------------------------
        private void BuildTailGuard()
        {
            float x = half + 0.08f, low = height - 2f * WrapRadius - 0.07f, high = height + 0.06f;
            const float from = 0.03f, to = 0.5f;
            foreach (float side in Sides)
            {
                Mesh(new Vector3(side * x, low, from), new Vector3(0f, high - low, 0f), new Vector3(0f, 0f, to - from));
                Frame(side * x, low, high, from, to);
                Box(Part.Dark, new Vector3(side * FrameX, DrumY, TailZ), new Vector3(0.045f, 0.12f, 0.12f)); // bearing
            }
            Mesh(new Vector3(-x, low, from), new Vector3(0f, high - low, 0f), new Vector3(2f * x, 0f, 0f));
            Mesh(new Vector3(-x, high, from), new Vector3(2f * x, 0f, 0f), new Vector3(0f, 0f, to - from));
            foreach (float y in new[] { low, high })
                Box(Part.Paint, new Vector3(0f, y, from), new Vector3(2f * x, 0.02f, 0.02f));
        }

        /// <summary>Closed box with a hopper on top. Lumps are loaded inside it, out of sight.</summary>
        private void BuildLoadingBox()
        {
            const float middle = (BoxStart + BoxEnd) * 0.5f, size = BoxEnd - BoxStart;
            float top = height + CoverHeight, low = FrameY + 0.05f;
            foreach (float side in Sides)
                Box(Part.Steel, new Vector3(side * FrameX, (low + top) * 0.5f, middle), new Vector3(0.012f, top - low, size));
            Box(Part.Steel, new Vector3(0f, (height + 0.02f + top) * 0.5f, BoxStart), new Vector3(2f * FrameX, CoverHeight - 0.02f, 0.012f));
            Curtain(BoxEnd, FrameX, top);

            // Hopper
            const float flare = 0.06f, rise = 0.26f;
            float x = FrameX + flare, z0 = BoxStart - flare, z1 = BoxEnd + flare, rim = top + rise;
            foreach (float side in Sides)
            {
                Sheet(new Vector3(side * FrameX, top, BoxStart), new Vector3(side * FrameX, top, BoxEnd), new Vector3(side * x, rim, z1), new Vector3(side * x, rim, z0));
                Box(Part.Paint, new Vector3(side * x, rim, middle), new Vector3(0.025f, 0.03f, z1 - z0 + 0.025f));
                Box(Part.Steel, new Vector3(side * (FrameX + 0.02f), top, middle), new Vector3(0.04f, 0.02f, size));
            }
            Sheet(new Vector3(-FrameX, top, BoxStart), new Vector3(FrameX, top, BoxStart), new Vector3(x, rim, z0), new Vector3(-x, rim, z0));
            Sheet(new Vector3(-FrameX, top, BoxEnd), new Vector3(FrameX, top, BoxEnd), new Vector3(x, rim, z1), new Vector3(-x, rim, z1));
            foreach (float z in new[] { z0, z1 })
                Box(Part.Paint, new Vector3(0f, rim, z), new Vector3(2f * x, 0.03f, 0.025f));
            Lamp(-FrameX - 0.006f, top - 0.07f, middle);
        }

        /// <summary>Hood over the head drum and a closed chute to the floor. Lumps return to the pool inside it.</summary>
        private void BuildDischarge()
        {
            const float window = 0.17f;
            float x = half + 0.075f, top = height + CoverHeight, split = height + 0.03f;
            float low = height - 2f * WrapRadius - 0.07f;
            float back = HeadZ - window, front = HeadZ + window;
            foreach (float side in Sides)
            {
                Plate(side * x, split, top, HoodStart, length);
                Plate(side * x, low, split, HoodStart, back);
                Plate(side * x, Buried, split, front, length);
                Plate(side * x, Buried, low, back, front);
                Box(Part.Dark, new Vector3(side * (x + 0.004f), DrumY, HeadZ), new Vector3(0.02f, 0.05f, 2f * window)); // bearing beam
            }
            // The drum is guarded by mesh on the walkway side and by plate on the rib side.
            Mesh(new Vector3(-x, low, back), new Vector3(0f, split - low, 0f), new Vector3(0f, 0f, 2f * window));
            Frame(-x, low, split, back, front);
            Plate(x, low, split, back, front);

            Box(Part.Steel, new Vector3(0f, (top + Buried) * 0.5f, length - 0.007f), new Vector3(2f * x, top - Buried, 0.012f));
            Box(Part.Steel, new Vector3(0f, (low + Buried) * 0.5f, back), new Vector3(2f * x, low - Buried, 0.012f));
            Box(Part.Steel, new Vector3(0f, top, (HoodStart + length) * 0.5f), new Vector3(2f * x + 0.012f, 0.014f, length - HoodStart));
            Curtain(HoodStart, x, top);
            Lamp(-x - 0.006f, top - 0.07f, HoodStart + 0.35f);
        }

        private void Plate(float x, float y0, float y1, float z0, float z1)
        {
            Box(Part.Steel, new Vector3(x, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.012f, y1 - y0, z1 - z0));
        }

        /// <summary>Rubber strips that hide the inside of a cover. Lumps pass below and between them.</summary>
        private void Curtain(float z, float x, float top)
        {
            const int strips = 7;
            Box(Part.Paint, new Vector3(0f, top - 0.04f, z), new Vector3(2f * x + 0.012f, 0.08f, 0.02f));
            float width = 2f * x / strips, low = height + 0.075f;
            for (int i = 0; i < strips; i++)
                Box(Part.Dark, new Vector3(-x + width * (i + 0.5f), (low + top - 0.08f) * 0.5f, z + (i % 2) * 0.006f),
                    new Vector3(width - 0.004f, top - 0.08f - low, 0.005f));
        }

        private void Lamp(float x, float y, float z)
        {
            Box(Part.Dark, new Vector3(x - 0.02f, y, z), new Vector3(0.04f, 0.07f, 0.24f));
            Box(Part.Lens, new Vector3(x - 0.043f, y, z), new Vector3(0.012f, 0.045f, 0.2f));
            foreach (float shift in Sides) Box(Part.Dark, new Vector3(x - 0.05f, y, z + shift * 0.045f), new Vector3(0.008f, 0.07f, 0.008f));
        }

        private void BuildDrive()
        {
            float z = length - 1.55f, end = half + 0.1f;
            const float y = 0.2f;
            Tube(Part.Steel, new Vector3(-0.12f, y, z), new Vector3(half + 0.05f, y, z), 0.1f, 16);
            Tube(Part.Dark, new Vector3(-0.17f, y, z), new Vector3(-0.12f, y, z), 0.105f, 16);
            for (int i = 0; i < 6; i++)
                Tube(Part.Dark, new Vector3(-0.08f + i * 0.045f, y, z), new Vector3(-0.072f + i * 0.045f, y, z), 0.108f, 16);
            Box(Part.Dark, new Vector3(0.03f, (y - 0.09f + Buried) * 0.5f, z), new Vector3(0.36f, y - 0.09f - Buried, 0.22f));
            Beam(Part.Paint, new Vector3(end, y, z), new Vector3(end, DrumY, HeadZ), 0.16f, 0.03f, Vector3.right);
        }

        private void BuildPullCord()
        {
            float x = -half - 0.13f, y = height - 0.05f;
            List<float> supports = new List<float>(Legs()) { HoodStart, length - 0.15f };
            for (int i = 0; i < supports.Count; i++)
            {
                float z = supports[i];
                Beam(Part.Dark, new Vector3(-FrameX - 0.01f, i < supports.Count - 2 ? FrameY : y, z), new Vector3(x, y, z), 0.012f, 0.012f, Vector3.forward);
                Tube(Part.Dark, new Vector3(x, y, z - 0.008f), new Vector3(x, y, z + 0.008f), 0.014f, 8);
                if (i == 0) continue;
                Vector3 from = new Vector3(x, y, supports[i - 1]), to = new Vector3(x, y, z);
                List<Vector3> path = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                    path.Add(Vector3.Lerp(from, to, k / 6f) + Vector3.down * (0.02f * 4f * (k / 6f) * (1f - k / 6f)));
                CmvrCaveKit.Sweep(Builder(Part.Red, (from.z + to.z) * 0.5f), 0, CmvrCaveKit.Circle(5, 0.005f), false, path, Vector3.up, false, true, Color.white);
            }
            foreach (float z in new[] { 1.8f, length * 0.5f, HoodStart - 0.2f })
            {
                Box(Part.Paint, new Vector3(x, y - 0.07f, z), new Vector3(0.05f, 0.1f, 0.09f));
                Box(Part.Red, new Vector3(x, y, z), new Vector3(0.012f, 0.05f, 0.03f));
                Beam(Part.Dark, new Vector3(-FrameX, y - 0.09f, z), new Vector3(x, y - 0.09f, z), 0.012f, 0.03f, Vector3.up);
            }
        }

        /// <summary>Head or tail drum, centred on the origin with its shaft along X.</summary>
        public static CmvrCaveKit.MeshBuilder Drum(float beltWidth)
        {
            CmvrCaveKit.MeshBuilder b = new CmvrCaveKit.MeshBuilder(1);
            float end = beltWidth * 0.5f + 0.01f;
            Sweep(b, new Vector3(-end, 0f, 0f), new Vector3(end, 0f, 0f), CmvrCaveKit.Circle(24, DrumRadius - 0.006f), false, Vector3.up);
            Sweep(b, new Vector3(-end - 0.055f, 0f, 0f), new Vector3(end + 0.055f, 0f, 0f), CmvrCaveKit.Circle(10, 0.022f), false, Vector3.up);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                Vector3 radial = new Vector3(0f, Mathf.Cos(angle), Mathf.Sin(angle));
                Vector3 bar = radial * (DrumRadius - 0.006f);
                Sweep(b, bar + Vector3.left * end, bar + Vector3.right * end, Rectangle(0.03f, 0.011f), true, radial);
                if (i % 2 != 0) continue;
                foreach (float side in Sides) // ribs on the end plates make the turning visible
                    Sweep(b, radial * 0.02f + Vector3.right * (side * end), radial * 0.135f + Vector3.right * (side * end), Rectangle(0.016f, 0.02f), true, Vector3.right);
            }
            return b;
        }

        // ------------------------------------------------------------------
        //  Shapes
        // ------------------------------------------------------------------
        private static readonly float[] Sides = { -1f, 1f };

        private float SegmentStart(int segment)
        {
            return length * segment / Segments;
        }

        private CmvrCaveKit.MeshBuilder Builder(Part part, float z)
        {
            int segment = Mathf.Clamp(Mathf.FloorToInt(z / length * Segments), 0, Segments - 1);
            return builders[segment, (int)part] ??= new CmvrCaveKit.MeshBuilder(1);
        }

        /// <summary>Even positions from first to last, no farther apart than the given spacing.</summary>
        private static float[] Spread(float first, float last, float spacing)
        {
            float[] positions = new float[Mathf.CeilToInt((last - first) / spacing) + 1];
            for (int i = 0; i < positions.Length; i++) positions[i] = Mathf.Lerp(first, last, (float)i / (positions.Length - 1));
            return positions;
        }

        private static Vector2[] Rectangle(float x, float y)
        {
            return new[] { new Vector2(-x, -y) * 0.5f, new Vector2(x, -y) * 0.5f, new Vector2(x, y) * 0.5f, new Vector2(-x, y) * 0.5f };
        }

        private static void Sweep(CmvrCaveKit.MeshBuilder b, Vector3 from, Vector3 to, Vector2[] profile, bool hard, Vector3 hint)
        {
            CmvrCaveKit.Sweep(b, 0, profile, hard, new[] { from, to }, hint, false, true, Color.white);
        }

        private void Box(Part part, Vector3 centre, Vector3 size)
        {
            Vector3 along = Vector3.forward * (size.z * 0.5f);
            Sweep(Builder(part, centre.z), centre - along, centre + along, Rectangle(size.x, size.y), true, Vector3.up);
        }

        /// <summary>Bar along the whole conveyor, cut at the segment borders.</summary>
        private void Run(Part part, Vector2 position, float from, float to, float width, float depth)
        {
            for (int s = 0; s < Segments; s++)
            {
                float a = Mathf.Max(from, SegmentStart(s)), b = Mathf.Min(to, SegmentStart(s + 1));
                if (b > a) Box(part, new Vector3(position.x, position.y, (a + b) * 0.5f), new Vector3(width, depth, b - a));
            }
        }

        /// <summary>The first size is measured along Cross(hint, direction), the second one across it.</summary>
        private void Beam(Part part, Vector3 from, Vector3 to, float first, float second, Vector3 hint)
        {
            Sweep(Builder(part, (from.z + to.z) * 0.5f), from, to, Rectangle(first, second), true, hint);
        }

        private void Tube(Part part, Vector3 from, Vector3 to, float radius, int sides)
        {
            Sweep(Builder(part, (from.z + to.z) * 0.5f), from, to, CmvrCaveKit.Circle(sides, radius), false, Vector3.up);
        }

        /// <summary>Wire mesh panel. The mesh material shows both sides.</summary>
        private void Mesh(Vector3 corner, Vector3 u, Vector3 v)
        {
            const float tiles = 8f; // per metre: openings of about 3 cm
            CmvrCaveKit.MeshBuilder b = Builder(Part.Mesh, corner.z + (u.z + v.z) * 0.5f);
            Vector2 size = new Vector2(u.magnitude, v.magnitude) * tiles;
            int a = b.Vert(corner, Vector2.zero, Color.white);
            b.Vert(corner + u, new Vector2(size.x, 0f), Color.white);
            b.Vert(corner + u + v, size, Color.white);
            b.Vert(corner + v, new Vector2(0f, size.y), Color.white);
            b.QuadFacing(0, a, a + 1, a + 2, a + 3, new Vector3(corner.x + u.x * 0.5f + v.x * 0.5f, 0.01f, 0f));
        }

        private void Frame(float x, float y0, float y1, float z0, float z1)
        {
            foreach (float y in new[] { y0, y1 }) Box(Part.Paint, new Vector3(x, y, (z0 + z1) * 0.5f), new Vector3(0.02f, 0.02f, z1 - z0));
            foreach (float z in new[] { z0, z1 }) Box(Part.Paint, new Vector3(x, (y0 + y1) * 0.5f, z), new Vector3(0.02f, y1 - y0, 0.02f));
        }

        /// <summary>Flat plate seen from both sides.</summary>
        private void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            CmvrCaveKit.MeshBuilder builder = Builder(Part.Steel, (a.z + b.z + c.z + d.z) * 0.25f);
            Vector3 normal = Vector3.Cross(b - a, c - a);
            for (int face = 0; face < 2; face++)
            {
                int first = builder.Vert(a, Vector2.zero, Color.white);
                builder.Vert(b, new Vector2((b - a).magnitude, 0f), Color.white);
                builder.Vert(c, new Vector2((b - a).magnitude, (c - b).magnitude), Color.white);
                builder.Vert(d, new Vector2(0f, (d - a).magnitude), Color.white);
                builder.QuadFacing(0, first, first + 1, first + 2, first + 3, face == 0 ? normal : -normal);
            }
        }
    }

    /// <summary>
    /// Coal conveyor of Scenario 1. MineSimulationManager creates it and starts and stops it; everything
    /// else is here. All motion is in local space, so it also works when AR marker mode moves the mine.
    /// </summary>
    public sealed class CoalConveyor : MonoBehaviour
    {
        private const float RebuildDelay = 0.25f;
        private const float DustPerSecond = 9f;
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly Color LensOn = new Color(1f, 0.86f, 0.6f), LensOff = new Color(0.12f, 0.11f, 0.1f); // same as the roof lamps

        private readonly BeltDrive drive = new BeltDrive();
        private readonly List<Object> assets = new List<Object>();      // live as long as the conveyor
        private readonly List<Object> bodyAssets = new List<Object>();  // replaced when the size changes

        private Func<CoalConveyorSettings> settings;
        private ConveyorSpace space;
        private CmvrCaveKit.Library library;
        private Material dustMaterial;
        private Transform listener;

        // Shared surfaces and lumps
        private Material beltMaterial, finesMaterial, rollerMaterial, lensMaterial;
        private readonly Material[] coalMaterials = new Material[3];
        private Vector3[][] lumpShapes;
        private Mesh[] lumpMeshes;

        // Rebuilt when a size changes
        private ConveyorBody body;
        private CoalFlow flow;
        private Transform bodyRoot, tailDrum, headDrum;
        private Transform[] pieces;
        private MeshRenderer[] pieceRenderers;
        private int[] shownUses;
        private ParticleSystem loadingDust, dischargeDust;
        private Sizes built, wanted;
        private float rebuildTimer;
        private float amount = 1f; // share of the lumps and the dust, from the quality level

        private AudioSource sound;
        private float lampPower = 1f;

        private readonly struct Sizes : IEquatable<Sizes>
        {
            private readonly float width, height, offset, pieceMin, pieceMax;
            private readonly int count;

            public Sizes(CoalConveyorSettings s)
            {
                width = s.beltWidth;
                height = s.beltHeight;
                offset = s.sideOffset;
                pieceMin = s.pieceSizeMin;
                pieceMax = s.pieceSizeMax;
                count = s.maximumPieces;
            }

            public bool Equals(Sizes other)
            {
                return width.Equals(other.width) && height.Equals(other.height) && offset.Equals(other.offset) &&
                       pieceMin.Equals(other.pieceMin) && pieceMax.Equals(other.pieceMax) && count == other.count;
            }
        }

        /// <param name="parent">Never the static root of the mine: static batching would freeze the belt.</param>
        /// <param name="settings">Read every frame, so changes in the Inspector take effect during Play.</param>
        /// <param name="listener">Camera. The sound comes from the part of the belt nearest to it.</param>
        internal static CoalConveyor Create(Transform parent, ConveyorSpace space, Func<CoalConveyorSettings> settings,
                                            CmvrCaveKit.Library library, Material dustMaterial, Transform listener)
        {
            GameObject go = new GameObject("CoalConveyor");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((space.WalkwayX + space.RibX) * 0.5f, 0f, space.StartZ);

            CoalConveyor conveyor = go.AddComponent<CoalConveyor>();
            conveyor.space = space;
            conveyor.settings = settings;
            conveyor.library = library;
            conveyor.dustMaterial = dustMaterial;
            conveyor.listener = listener;
            conveyor.amount = ScenarioQuality.Amount;
            conveyor.BuildSurfaces();
            conveyor.BuildSound();
            conveyor.Rebuild(settings());
            return conveyor;
        }

        /// <summary>Starts the belt with the start ramp. Also clears an earlier emergency stop.</summary>
        [ContextMenu("Start Belt")]
        public void StartBelt()
        {
            drive.Start(false);
        }

        /// <summary>For a belt that was already running before the trainee arrived.</summary>
        public void StartAtFullSpeed()
        {
            drive.Start(true);
        }

        [ContextMenu("Stop Belt")]
        public void StopBelt()
        {
            drive.Stop();
        }

        /// <summary>Quick stop that also switches off the conveyor lamps. Safe to call more than once.</summary>
        [ContextMenu("Emergency Stop")]
        public void EmergencyStop()
        {
            drive.EmergencyStop();
        }

        private void Update()
        {
            CoalConveyorSettings s = settings();
            RebuildIfChanged(s);

            // A long frame must not throw the coal forward.
            float deltaTime = Mathf.Min(Time.deltaTime, 0.1f);
            float distance = drive.Advance(deltaTime, s.beltSpeed, s.startRampSeconds, s.stopRampSeconds);
            if (distance > 0f || flow.Falling > 0)
            {
                flow.Step(distance, deltaTime, drive.Speed, flow.Density(s.spawnRate, s.beltSpeed));
                ShowPieces();
            }
            if (distance > 0f) ShowMotion();

            UpdateSound(s);
            UpdateDust(loadingDust);
            UpdateDust(dischargeDust);
            UpdateLamps(deltaTime);
        }

        private void OnDestroy()
        {
            Release(bodyAssets);
            Release(assets);
        }

        private static void Release(List<Object> items)
        {
            foreach (Object item in items) if (item != null) Destroy(item);
            items.Clear();
        }

        // ------------------------------------------------------------------
        //  Motion
        // ------------------------------------------------------------------
        private void ShowMotion()
        {
            beltMaterial.SetTextureOffset(BaseMap, new Vector2(0f, drive.Scroll(body.BeltTile)));
            finesMaterial.SetTextureOffset(BaseMap, new Vector2(0f, drive.Scroll(ConveyorBody.FinesTile)));
            rollerMaterial.SetTextureOffset(BaseMap, new Vector2(0f, drive.Scroll(ConveyorBody.RollerTile)));
            Quaternion turn = Quaternion.Euler(drive.Degrees(ConveyorBody.DrumRadius), 0f, 0f);
            tailDrum.localRotation = turn;
            headDrum.localRotation = turn;
        }

        private void ShowPieces()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                ref readonly CoalFlow.Piece piece = ref flow[i];
                bool visible = piece.state != CoalFlow.State.Pooled;
                if (pieceRenderers[i].enabled != visible) pieceRenderers[i].enabled = visible;
                if (!visible) continue;

                if (shownUses[i] != piece.uses)
                {
                    shownUses[i] = piece.uses;
                    pieces[i].localRotation = piece.rotation;
                    pieces[i].localScale = Vector3.one * piece.size;
                }

                float z = ConveyorBody.LoadZ + piece.distance;
                float y = body.Height + Mathf.Lerp(piece.seatFlat, piece.seatTrough, body.Trough(z));
                if (piece.state == CoalFlow.State.Falling)
                {
                    // Inside the closed chute: over the drum, then down, never through the front plate.
                    z = Mathf.Min(body.HeadZ + piece.fallSpeed * piece.fallTime, space.Length - 0.03f - piece.size * 0.5f);
                    y -= 0.5f * CoalFlow.Gravity * piece.fallTime * piece.fallTime;
                }
                pieces[i].localPosition = new Vector3(piece.lateral, y, z);
            }
        }

        private void UpdateSound(CoalConveyorSettings s)
        {
            float volume = Mathf.Clamp01(s.soundVolume) * drive.Throttle;
            bool audible = volume > 0.001f && drive.Speed > 0.001f;
            if (!audible)
            {
                if (sound.isPlaying) sound.Stop();
                return;
            }
            // Checked every frame because a source stops when AR marker mode hides the mine.
            if (!sound.isPlaying) sound.Play();
            sound.volume = volume;
            sound.pitch = Mathf.Clamp(0.45f + 0.55f * drive.Speed, 0.45f, 1.8f);
            if (listener == null) return;
            float z = transform.InverseTransformPoint(listener.position).z;
            sound.transform.localPosition = new Vector3(0f, 0.7f, Mathf.Clamp(z, 0f, space.Length));
        }

        private void UpdateDust(ParticleSystem dust)
        {
            ParticleSystem.EmissionModule emission = dust.emission;
            emission.rateOverTimeMultiplier = DustPerSecond * amount * Mathf.Min(drive.Speed, 1.5f);
            if (drive.Speed > 0f && !dust.isPlaying) dust.Play();
        }

        private void UpdateLamps(float deltaTime)
        {
            float target = drive.EmergencyStopped ? 0f : 1f;
            if (Mathf.Approximately(lampPower, target)) return;
            lampPower = Mathf.MoveTowards(lampPower, target, deltaTime * 2f);
            CmvrCaveKit.SetColor(lensMaterial, Color.Lerp(LensOff, LensOn, lampPower));
        }

        // ------------------------------------------------------------------
        //  Building
        // ------------------------------------------------------------------
        /// <summary>Waits until a slider rests, so that dragging it does not rebuild every frame.</summary>
        private void RebuildIfChanged(CoalConveyorSettings s)
        {
            Sizes now = new Sizes(s);
            if (now.Equals(built)) return;
            if (!now.Equals(wanted))
            {
                wanted = now;
                rebuildTimer = RebuildDelay;
            }
            rebuildTimer -= Time.unscaledDeltaTime;
            if (rebuildTimer <= 0f) Rebuild(s);
        }

        private void Rebuild(CoalConveyorSettings s)
        {
            if (bodyRoot != null)
            {
                bodyRoot.gameObject.SetActive(false);
                Destroy(bodyRoot.gameObject);
                Release(bodyAssets);
            }
            built = wanted = new Sizes(s);

            float height = ConveyorMath.Limit(s.beltHeight, 0.5f, 0.9f);
            BeltShape belt = BeltShape.Fit(s.beltWidth, s.sideOffset, space.Width);
            body = new ConveyorBody(belt, space.Length, height);
            bodyRoot = NewObject("Body", transform, new Vector3(belt.Centre, 0f, 0f));

            Material[] materials =
            {
                library.steelM, library.darkM, library.airPipeM, library.redPaintM, library.galvMesh,
                beltMaterial, finesMaterial, rollerMaterial, lensMaterial
            };
            for (int segment = 0; segment < ConveyorBody.Segments; segment++)
                for (int part = 0; part < materials.Length; part++)
                {
                    CmvrCaveKit.MeshBuilder builder = body.Get(segment, (ConveyorBody.Part)part);
                    if (builder == null) continue;
                    string partName = (ConveyorBody.Part)part + "_" + segment;
                    CmvrCaveKit.Spawn(partName, bodyRoot, builder.ToMesh(bodyAssets, partName), materials[part], Vector3.zero, Quaternion.identity);
                }

            Mesh drum = ConveyorBody.Drum(belt.Width).ToMesh(bodyAssets, "ConveyorDrum");
            tailDrum = CmvrCaveKit.Spawn("TailDrum", bodyRoot, drum, library.steelM, new Vector3(0f, body.DrumY, ConveyorBody.TailZ), Quaternion.identity).transform;
            headDrum = CmvrCaveKit.Spawn("HeadDrum", bodyRoot, drum, library.steelM, new Vector3(0f, body.DrumY, body.HeadZ), Quaternion.identity).transform;

            BuildHeap();
            BuildCollider(belt, height);
            loadingDust = BuildDust("LoadingDust", new Vector3(0f, height + 0.12f, ConveyorBody.BoxEnd + 0.1f), belt.Width);
            dischargeDust = BuildDust("DischargeDust", new Vector3(0f, height + 0.12f, body.HoodStart - 0.05f), belt.Width);
            BuildPieces(s, belt);
            ShowMotion();
            ShowPieces();
        }

        private void BuildPieces(CoalConveyorSettings s, BeltShape belt)
        {
            flow = new CoalFlow(Mathf.RoundToInt(Mathf.Clamp(s.maximumPieces, 10, 150) * amount), body.HeadZ - ConveyorBody.LoadZ, belt, s.pieceSizeMin, s.pieceSizeMax, lumpShapes);
            flow.Prefill(flow.Density(s.spawnRate, s.beltSpeed));

            pieces = new Transform[flow.Count];
            pieceRenderers = new MeshRenderer[flow.Count];
            shownUses = new int[flow.Count];
            Transform root = NewObject("Coal", bodyRoot, Vector3.zero);
            for (int i = 0; i < pieces.Length; i++)
            {
                GameObject lump = CmvrCaveKit.Spawn("Lump", root, lumpMeshes[i % lumpMeshes.Length], coalMaterials[i / lumpMeshes.Length % coalMaterials.Length],
                                                    Vector3.zero, Quaternion.identity);
                pieces[i] = lump.transform;
                pieceRenderers[i] = lump.GetComponent<MeshRenderer>();
                pieceRenderers[i].enabled = false;
            }
        }

        /// <summary>Coal waiting in the hopper: the load of the mine car, scaled to fit.</summary>
        private void BuildHeap()
        {
            Mesh load = CmvrCaveKit.ResourceMesh("Geology/TubLoad");
            Bounds from = load.bounds, to = body.HeapSpace;
            Vector3 scale = new Vector3(to.size.x / from.size.x, to.size.y / from.size.y, to.size.z / from.size.z);
            CmvrCaveKit.Spawn("HopperCoal", bodyRoot, load, new[] { library.coalM }, to.center - Vector3.Scale(from.center, scale), Quaternion.identity, scale);
        }

        /// <summary>
        /// Catches the loose rocks of the roof fall. Layer 2 (Ignore Raycast) keeps it out of the way of
        /// taps and of the focus reticle.
        /// </summary>
        private void BuildCollider(BeltShape belt, float height)
        {
            Transform block = NewObject("RockStop", bodyRoot, new Vector3(0f, (height + 0.05f) * 0.5f, space.Length * 0.5f));
            block.gameObject.layer = 2;
            block.gameObject.AddComponent<BoxCollider>().size = new Vector3(belt.Width + 0.1f, height + 0.05f, space.Length);
        }

        private ParticleSystem BuildDust(string objectName, Vector3 position, float width)
        {
            ParticleSystem dust = NewObject(objectName, bodyRoot, position).gameObject.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = dust.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.2f, 0.185f, 0.165f, 0.16f);
            main.gravityModifier = -0.004f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 30;

            ParticleSystem.EmissionModule emission = dust.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width, 0.1f, 0.35f);
            shape.randomDirectionAmount = 1f;

            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = dust.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            ParticleSystem.SizeOverLifetimeModule size = dust.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));

            ParticleSystemRenderer dustRenderer = dust.GetComponent<ParticleSystemRenderer>();
            dustRenderer.sharedMaterial = dustMaterial;
            dustRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dustRenderer.receiveShadows = false;
            return dust;
        }

        private static Transform NewObject(string objectName, Transform parent, Vector3 position)
        {
            Transform item = new GameObject(objectName).transform;
            item.SetParent(parent, false);
            item.localPosition = position;
            return item;
        }

        // ------------------------------------------------------------------
        //  Surfaces, lumps and sound
        // ------------------------------------------------------------------
        private void BuildSurfaces()
        {
            beltMaterial = CmvrCaveKit.Pbr(assets, "ConveyorBelt", null, Color.white, 1f, 0.38f, 0f, false);
            beltMaterial.SetTexture(BaseMap, BuildBeltTexture());

            // Fine coal with ragged, see-through edges.
            CmvrCaveKit.Surface fines = CmvrCaveKit.MakeSurface(assets, "ConveyorFines", 128, 6f,
                (float u, float v, int x, int y, out float height, out Color color, out float smooth, out float metal) =>
                {
                    float grain = 1f - CmvrCaveKit.Worley(u, v, 18, 211, out float tone);
                    float drift = CmvrCaveKit.TileFbm(u, v, 5, 3, 213);
                    float shade = 0.045f + 0.075f * grain * (0.5f + tone) + 0.03f * drift;
                    float inside = Mathf.Min(u, 1f - u) - 0.02f - 0.2f * CmvrCaveKit.TileFbm(u, v, 9, 2, 217);
                    height = grain * 0.7f + drift * 0.3f;
                    color = new Color(shade, shade * 1.02f, shade * 1.06f, Mathf.Clamp01(0.5f + inside * 14f));
                    smooth = 0.35f + 0.4f * tone * grain;
                    metal = 0f;
                });
            finesMaterial = CmvrCaveKit.Pbr(assets, "ConveyorFines", fines, Color.white, 1f, 0.6f, 1.2f, false);
            CmvrCaveKit.MakeCutout(finesMaterial, 0.5f);

            // One tile is one roller circumference. The polished band and the weld line show the turning.
            CmvrCaveKit.Surface roller = CmvrCaveKit.MakeSurface(assets, "ConveyorRoller", 64, 2.5f,
                (float u, float v, int x, int y, out float height, out Color color, out float smooth, out float metal) =>
                {
                    float rust = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.65f, CmvrCaveKit.TileFbm(u, v, 4, 3, 223)));
                    bool weld = v < 0.06f;
                    bool caked = v > 0.45f && v < 0.68f;
                    Color steel = Color.Lerp(new Color(0.36f, 0.37f, 0.38f), new Color(0.30f, 0.17f, 0.09f), rust);
                    color = steel * (weld ? 1.5f : caked ? 0.45f : 1f);
                    color.a = 1f;
                    height = weld ? 0.8f : 0.4f + 0.1f * rust;
                    smooth = caked ? 0.2f : Mathf.Lerp(0.8f, 0.35f, rust);
                    metal = caked ? 0f : Mathf.Lerp(0.7f, 0.1f, rust);
                });
            rollerMaterial = CmvrCaveKit.Pbr(assets, "ConveyorRoller", roller, Color.white, 1f, 0.6f, 0.8f, false);

            lensMaterial = CmvrCaveKit.Track(assets, new Material(CmvrCaveKit.FindShader("Universal Render Pipeline/Unlit", "Sprites/Default")));
            CmvrCaveKit.SetColor(lensMaterial, LensOn);

            for (int i = 0; i < coalMaterials.Length; i++)
            {
                float shade = 0.6f + 0.2f * i;
                coalMaterials[i] = CmvrCaveKit.Pbr(assets, "ConveyorCoal" + i, library.coal, new Color(shade, shade, shade * 1.03f), 1f, 0.6f, 1f, false);
            }

            lumpShapes = new Vector3[CoalLumps.ShapeCount][];
            lumpMeshes = new Mesh[lumpShapes.Length];
            bool low = ScenarioQuality.IsLow;
            for (int i = 0; i < lumpShapes.Length; i++)
            {
                lumpShapes[i] = CoalLumps.Shape(i);
                // The shape also seats the lump on the belt, so it must have the same corners as the mesh.
                if (low) Array.Resize(ref lumpShapes[i], CoalLumps.CoarseVertices);
                lumpMeshes[i] = BuildLump(lumpShapes[i], low ? CoalLumps.CoarseFaces : CoalLumps.Faces).ToMesh(assets, "CoalLump" + i);
            }
        }

        /// <summary>Corners are not shared between faces, so every fracture face stays flat and catches light.</summary>
        internal static CmvrCaveKit.MeshBuilder BuildLump(Vector3[] shape, int[] faces)
        {
            CmvrCaveKit.MeshBuilder b = new CmvrCaveKit.MeshBuilder(1);
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 p = shape[faces[i]], q = shape[faces[i + 1]], r = shape[faces[i + 2]];
                Vector3 middle = (p + q + r) / 3f;
                Vector3 side = new Vector3(Mathf.Abs(middle.x), Mathf.Abs(middle.y), Mathf.Abs(middle.z));
                int first = b.v.Count;
                foreach (Vector3 point in new[] { p, q, r })
                {
                    Vector2 uv = side.y > side.x && side.y > side.z ? new Vector2(point.x, point.z)
                               : side.x > side.z ? new Vector2(point.z, point.y) : new Vector2(point.x, point.y);
                    b.Vert(point, uv * 0.7f, Color.white);
                }
                b.TriFacing(0, first, first + 1, first + 2, middle);
            }
            return b;
        }

        /// <summary>Worn rubber: long scuffs, dust patches, frayed edges and two bolted splices per tile.</summary>
        private Texture2D BuildBeltTexture()
        {
            const int width = 128, length = 512;
            Color32[] pixels = new Color32[width * length];
            for (int y = 0; y < length; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = BeltColor((x + 0.5f) / width, (y + 0.5f) / length);

            Texture2D texture = CmvrCaveKit.Track(assets, new Texture2D(width, length, TextureFormat.RGBA32, true));
            texture.name = "ConveyorBelt";
            texture.wrapModeU = TextureWrapMode.Clamp;
            texture.wrapModeV = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        internal static Color BeltColor(float u, float v)
        {
            float scuff = CmvrCaveKit.TileNoise(u * 40f, v * 6f, 48, 231);
            float patch = CmvrCaveKit.TileNoise(u * 4f, v * 24f, 24, 233) * 0.65f + CmvrCaveKit.TileNoise(u * 16f, v * 96f, 96, 235) * 0.35f;
            float edge = Mathf.InverseLerp(0.06f, 0f, Mathf.Min(u, 1f - u));
            float shade = 0.10f + 0.05f * scuff;
            Color color = Color.Lerp(new Color(shade, shade, shade * 1.04f), new Color(0.27f, 0.25f, 0.22f),
                                     Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.8f, patch)) * 0.7f);
            color = Color.Lerp(color, new Color(0.30f, 0.28f, 0.25f), edge * 0.6f);

            // Splices: a dark joint with a row of steel fasteners on both sides.
            float along = Mathf.Repeat(v * 2f - 0.5f, 1f) - 0.5f; // half a tile is one unit
            if (Mathf.Abs(along) < 0.004f) color = new Color(0.03f, 0.03f, 0.03f);
            else if (Mathf.Abs(along) < 0.022f && Mathf.Repeat(u * 14f, 1f) < 0.6f) color = new Color(0.46f, 0.45f, 0.43f) * (0.8f + 0.4f * scuff);
            color.a = 1f;
            return color;
        }

        private void BuildSound()
        {
            Transform source = NewObject("ConveyorSound", transform, Vector3.zero);
            sound = source.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.loop = true;
            sound.spatialBlend = 1f;
            sound.dopplerLevel = 0f; // the source slides along the belt beside the trainee
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 1.2f;
            sound.maxDistance = 14f;

            const int rate = 22050;
            float[] samples = SoundLoop(rate, 3);
            AudioClip clip = CmvrCaveKit.Track(assets, AudioClip.Create("ConveyorLoop", samples.Length, 1, rate, false));
            clip.SetData(samples, 0);
            sound.clip = clip;
        }

        /// <summary>Motor hum, roller rumble and soft bearing ticks. Every part repeats exactly with the loop.</summary>
        internal static float[] SoundLoop(int rate, int seconds)
        {
            int count = rate * seconds, fade = rate / 4;
            float[] rumble = new float[count + fade];
            uint random = 97531;
            float low = 0f, slow = 0f;
            for (int i = 0; i < rumble.Length; i++)
            {
                random ^= random << 13;
                random ^= random >> 17;
                random ^= random << 5;
                float white = random / (float)uint.MaxValue * 2f - 1f;
                low += 0.09f * (white - low);
                slow += 0.006f * (white - slow);
                rumble[i] = low - slow;
            }

            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                // The tail runs into the head, so there is no click.
                float blend = Mathf.Clamp01((float)i / fade);
                float noise = i < fade ? rumble[i] * Mathf.Sqrt(blend) + rumble[count + i] * Mathf.Sqrt(1f - blend) : rumble[i];
                float hum = Tone(49f, t) * 0.10f + Tone(98f, t) * 0.09f + Tone(147f, t) * 0.04f + Tone(294f, t) * 0.02f;
                float tick = Mathf.Exp(-Mathf.Repeat(t * 7f, 1f) * 22f) * Tone(420f, t) * 0.035f;
                samples[i] = Mathf.Clamp(noise * (0.75f + 0.15f * Tone(2f, t)) + hum + tick, -1f, 1f);
            }
            return samples;
        }

        private static float Tone(float hertz, float t)
        {
            return Mathf.Sin(2f * Mathf.PI * hertz * t);
        }
    }
}

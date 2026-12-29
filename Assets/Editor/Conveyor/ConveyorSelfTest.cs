using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CoalMineVR.Conveyor.Editor
{
    /// <summary>
    /// Checks the conveyor logic without a scene: the same classes that run in the drill are stepped by
    /// hand. It cannot judge how the belt looks or sounds.
    /// </summary>
    public static class ConveyorSelfTest
    {
        private const float SpaceWidth = 0.85f;
        private const float RideLength = 15f;
        private const float FrameTime = 1f / 30f;

        [MenuItem("CoalMineVR/VR/Run Conveyor Self-Test")]
        public static void Run()
        {
            int pass = 0, total = 0;
            foreach ((string name, bool ok, string detail) in Results())
            {
                total++;
                if (ok) pass++;
                string line = "[Conveyor Self-Test] " + (ok ? "PASS" : "FAIL") + " - " + name + " (" + detail + ")";
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }
            string summary = "[Conveyor Self-Test] Total: " + pass + "/" + total + " passed.";
            if (pass == total) Debug.Log(summary);
            else Debug.LogError(summary);
        }

        public static IEnumerable<(string name, bool ok, string detail)> Results()
        {
            Vector3[][] shapes = new Vector3[CoalLumps.ShapeCount][];
            for (int i = 0; i < shapes.Length; i++) shapes[i] = CoalLumps.Shape(i);

            yield return LumpShapes(shapes);
            yield return BeltFits();
            foreach ((string, bool, string) result in LongRun(shapes)) yield return result;
            yield return Seating("Lumps rest on the belt", shapes);
            yield return TightLoading(shapes);
            foreach ((string, bool, string) result in LowQuality(shapes)) yield return result;
            foreach ((string, bool, string) result in DriveChecks()) yield return result;
            yield return Extremes(shapes);
        }

        private static CoalFlow NewFlow(CoalConveyorSettings s, Vector3[][] shapes)
        {
            BeltShape belt = BeltShape.Fit(s.beltWidth, s.sideOffset, SpaceWidth);
            return new CoalFlow(s.maximumPieces, RideLength, belt, s.pieceSizeMin, s.pieceSizeMax, shapes);
        }

        // ------------------------------------------------------------------
        //  Shapes and space
        // ------------------------------------------------------------------
        private static (string, bool, string) LumpShapes(Vector3[][] shapes)
        {
            bool ok = shapes.Length >= 6 && shapes.Length <= 10;
            float thinnest = 1f;
            foreach (Vector3[] shape in shapes)
            {
                float reach = 0f;
                Vector3 low = shape[0], high = shape[0];
                foreach (Vector3 point in shape)
                {
                    reach = Mathf.Max(reach, point.magnitude);
                    low = Vector3.Min(low, point);
                    high = Vector3.Max(high, point);
                }
                Vector3 size = high - low;
                thinnest = Mathf.Min(thinnest, Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
                ok &= Mathf.Abs(reach - 0.5f) < 0.001f;
            }
            return ("Lump shapes are normalised and solid", ok && thinnest > 0.3f, shapes.Length + " shapes, thinnest side " + thinnest.ToString("F2") + " of the size");
        }

        private static (string, bool, string) BeltFits()
        {
            bool ok = true;
            float narrowest = float.MaxValue;
            foreach (float width in new[] { -1f, 0.3f, 0.5f, 0.6f, 5f, float.NaN })
                foreach (float offset in new[] { -9f, -0.2f, 0f, 0.2f, 9f })
                {
                    BeltShape belt = BeltShape.Fit(width, offset, SpaceWidth);
                    ok &= belt.Centre - belt.Half - BeltShape.WalkwayMargin >= -SpaceWidth * 0.5f - 0.0001f;
                    ok &= belt.Centre + belt.Half + BeltShape.RibMargin <= SpaceWidth * 0.5f + 0.0001f;
                    narrowest = Mathf.Min(narrowest, belt.Width);
                }
            return ("Belt stays inside its floor space at every width and offset", ok && narrowest >= 0.299f, "narrowest belt " + narrowest.ToString("F2") + " m");
        }

        // ------------------------------------------------------------------
        //  Coal flow
        // ------------------------------------------------------------------
        private static IEnumerable<(string, bool, string)> LongRun(Vector3[][] shapes)
        {
            const int minutes = 10;
            CoalConveyorSettings s = new CoalConveyorSettings();
            CoalFlow flow = NewFlow(s, shapes);
            flow.Prefill(flow.Density(s.spawnRate, s.beltSpeed));
            int prefilled = flow.Count - flow.Pooled;

            BeltDrive drive = new BeltDrive();
            drive.Start(true);
            float gap = float.MaxValue;
            bool constant = true;
            int fewest = int.MaxValue, frames = (int)(minutes * 60 / FrameTime);
            for (int frame = 0; frame < frames; frame++)
            {
                Advance(flow, drive, s, FrameTime);
                constant &= PoolIsComplete(flow);
                fewest = Mathf.Min(fewest, flow.Count - flow.Pooled);
                if (frame % 5 == 0) gap = Mathf.Min(gap, flow.SmallestGap());
            }

            int leastUsed = int.MaxValue;
            for (int i = 0; i < flow.Count; i++) leastUsed = Mathf.Min(leastUsed, flow[i].uses);

            yield return ("Belt is loaded at the start", prefilled > flow.Count / 2, prefilled + " of " + flow.Count + " lumps on the belt");
            yield return ("Lumps never overlap in a " + minutes + " minute run", gap >= CoalFlow.Clearance - 0.001f, "smallest gap " + (gap * 100f).ToString("F2") + " cm");
            yield return ("Pool size never changes", constant, flow.Count + " lumps in every frame");
            yield return ("Every lump is recycled", leastUsed >= 5, flow.Recycled + " returns, least used lump loaded " + leastUsed + " times");
            yield return ("Belt never runs empty", fewest > flow.Count / 2, "at least " + fewest + " lumps in use");
        }

        private static void Advance(CoalFlow flow, BeltDrive drive, CoalConveyorSettings s, float deltaTime)
        {
            float distance = drive.Advance(deltaTime, s.beltSpeed, s.startRampSeconds, s.stopRampSeconds);
            flow.Step(distance, deltaTime, drive.Speed, flow.Density(s.spawnRate, s.beltSpeed));
        }

        private static bool PoolIsComplete(CoalFlow flow)
        {
            int pooled = 0, falling = 0;
            for (int i = 0; i < flow.Count; i++)
            {
                if (flow[i].state == CoalFlow.State.Pooled) pooled++;
                if (flow[i].state == CoalFlow.State.Falling) falling++;
            }
            return pooled == flow.Pooled && falling == flow.Falling;
        }

        /// <summary>The lowest contact of every lump is exactly on the belt: no gap below it and no cut into it.</summary>
        private static (string, bool, string) Seating(string name, Vector3[][] shapes)
        {
            CoalConveyorSettings s = new CoalConveyorSettings();
            BeltShape belt = BeltShape.Fit(s.beltWidth, s.sideOffset, SpaceWidth);
            CoalFlow flow = NewFlow(s, shapes);
            flow.Prefill(flow.Density(s.spawnRate, s.beltSpeed));

            float worst = 0f, deepest = 0f, outside = 0f;
            int seen = 0;
            for (int i = 0; i < flow.Count; i++)
            {
                CoalFlow.Piece piece = flow[i];
                if (piece.state != CoalFlow.State.Riding) continue;
                seen++;
                for (int step = 0; step <= 4; step++)
                {
                    float trough = step / 4f, lowest = float.MaxValue;
                    float centre = Mathf.Lerp(piece.seatFlat, piece.seatTrough, trough);
                    foreach (Vector3 vertex in flow.ShapeOf(i))
                    {
                        Vector3 point = piece.rotation * vertex * piece.size;
                        lowest = Mathf.Min(lowest, centre + point.y - belt.Surface(piece.lateral + point.x, trough));
                        outside = Mathf.Max(outside, Mathf.Abs(piece.lateral + point.x) - belt.TroughHalf);
                    }
                    if (step == 0 || step == 4) worst = Mathf.Max(worst, Mathf.Abs(lowest));
                    deepest = Mathf.Min(deepest, lowest);
                }
            }
            return (name, seen > 0 && worst < 0.0005f && deepest > -0.003f && outside <= 0f,
                    seen + " lumps, contact error " + (worst * 1000f).ToString("F2") + " mm, " + (-deepest * 1000f).ToString("F2") + " mm where the belt flattens");
        }

        /// <summary>Half the lumps, with 12 corners each, as CoalConveyor builds them for low quality.</summary>
        private static IEnumerable<(string, bool, string)> LowQuality(Vector3[][] shapes)
        {
            Vector3[][] coarse = new Vector3[shapes.Length][];
            for (int i = 0; i < coarse.Length; i++)
            {
                coarse[i] = new Vector3[CoalLumps.CoarseVertices];
                Array.Copy(shapes[i], coarse[i], coarse[i].Length);
            }
            int highest = 0;
            foreach (int index in CoalLumps.CoarseFaces) highest = Mathf.Max(highest, index);
            yield return ("Low quality lumps use only their own corners", highest < CoalLumps.CoarseVertices && CoalLumps.CoarseFaces.Length == 60, CoalLumps.CoarseFaces.Length / 3 + " faces");
            yield return Seating("Low quality lumps rest on the belt", coarse);

            CoalConveyorSettings s = new CoalConveyorSettings();
            s.maximumPieces /= 2;
            CoalFlow flow = NewFlow(s, coarse);
            flow.Prefill(flow.Density(s.spawnRate, s.beltSpeed));
            BeltDrive drive = new BeltDrive();
            drive.Start(true);
            float gap = float.MaxValue;
            int fewest = int.MaxValue;
            for (int frame = 0; frame < 3600; frame++)
            {
                Advance(flow, drive, s, FrameTime);
                fewest = Mathf.Min(fewest, flow.Count - flow.Pooled);
                if (frame % 5 == 0) gap = Mathf.Min(gap, flow.SmallestGap());
            }
            yield return ("Low quality belt stays loaded without overlaps", gap >= CoalFlow.Clearance - 0.001f && fewest > flow.Count / 2,
                          "at least " + fewest + " of " + flow.Count + " lumps in use, smallest gap " + (gap * 100f).ToString("F2") + " cm");
        }

        private static (string, bool, string) TightLoading(Vector3[][] shapes)
        {
            // Far more coal than fits: loading must wait instead of overlapping.
            CoalConveyorSettings s = new CoalConveyorSettings
            {
                spawnRate = 20f, beltSpeed = 0.1f, maximumPieces = 150, pieceSizeMin = 0.25f, pieceSizeMax = 0.25f
            };
            CoalFlow flow = NewFlow(s, shapes);
            BeltDrive drive = new BeltDrive();
            drive.Start(true);
            float gap = float.MaxValue;
            for (int frame = 0; frame < 9000; frame++)
            {
                Advance(flow, drive, s, FrameTime);
                if (frame % 5 == 0) gap = Mathf.Min(gap, flow.SmallestGap());
            }
            int loaded = flow.Count - flow.Pooled + flow.Recycled;
            float asked = flow.Density(s.spawnRate, s.beltSpeed) * (float)drive.Travel;
            return ("Loading waits when there is no space", gap >= CoalFlow.Clearance - 0.001f && loaded > 10 && loaded < asked,
                    loaded + " of " + asked.ToString("F0") + " wanted lumps loaded, smallest gap " + (gap * 100f).ToString("F2") + " cm");
        }

        // ------------------------------------------------------------------
        //  Drive
        // ------------------------------------------------------------------
        private static IEnumerable<(string, bool, string)> DriveChecks()
        {
            float worst = 0f, jump = 0f;
            foreach (float speed in new[] { 0.1f, 1f, 3f })
                foreach (float radius in new[] { 0.05f, 0.15f })
                {
                    BeltDrive drive = new BeltDrive();
                    drive.Start(true);
                    float tile = 2f * Mathf.PI * radius;
                    for (int i = 0; i < 20000; i++) drive.Advance(FrameTime, speed, 0f, 0f);
                    for (int i = 0; i < 500; i++)
                    {
                        float degrees = drive.Degrees(radius), scroll = drive.Scroll(tile);
                        float distance = drive.Advance(FrameTime, speed, 0f, 0f);
                        float turned = Mathf.Repeat(drive.Degrees(radius) - degrees, 360f) * Mathf.Deg2Rad * radius;
                        float scrolled = Mathf.Repeat(scroll - drive.Scroll(tile), 1f) * tile;
                        worst = Mathf.Max(worst, Mathf.Abs(turned - distance) / FrameTime);
                        jump = Mathf.Max(jump, Mathf.Abs(scrolled - distance));
                    }
                }
            yield return ("Drum surface speed matches belt speed", worst < 0.005f, "largest difference " + worst.ToString("F4") + " m/s after 11 minutes");
            yield return ("Belt and roller texture wraps without a jump", jump < 0.0005f, "largest step error " + (jump * 1000f).ToString("F3") + " mm");

            CoalConveyorSettings s = new CoalConveyorSettings();
            BeltDrive ramp = new BeltDrive();
            ramp.Start(false);
            float startTime = Settle(ramp, s, s.beltSpeed, out bool startSmooth);
            ramp.Stop();
            float stopTime = Settle(ramp, s, 0f, out bool stopSmooth);
            double rest = ramp.Travel;
            for (int i = 0; i < 100; i++) ramp.Advance(FrameTime, s.beltSpeed, s.startRampSeconds, s.stopRampSeconds);
            bool still = ramp.Travel == rest;

            ramp.Start(true);
            ramp.Advance(FrameTime, s.beltSpeed, s.startRampSeconds, s.stopRampSeconds);
            ramp.EmergencyStop();
            ramp.EmergencyStop();
            float emergencyTime = Settle(ramp, s, 0f, out bool emergencySmooth);

            yield return ("Start and stop ramps are smooth and reach their end",
                          startSmooth && stopSmooth && still && Near(startTime, s.startRampSeconds) && Near(stopTime, s.stopRampSeconds),
                          "start " + startTime.ToString("F1") + " s, stop " + stopTime.ToString("F1") + " s, no movement afterwards");
            yield return ("Emergency stop is quicker and safe to call twice",
                          emergencySmooth && emergencyTime < stopTime && ramp.EmergencyStopped && ramp.Speed == 0f, emergencyTime.ToString("F1") + " s");
        }

        private static bool Near(float time, float wanted)
        {
            return Mathf.Abs(time - wanted) < 0.1f;
        }

        /// <summary>Seconds until the wanted speed is reached. Smooth means no speed step above 15 % in one frame.</summary>
        private static float Settle(BeltDrive drive, CoalConveyorSettings s, float wanted, out bool smooth)
        {
            smooth = true;
            float speed = drive.Speed;
            for (int frame = 1; frame <= 1000; frame++)
            {
                drive.Advance(FrameTime, s.beltSpeed, s.startRampSeconds, s.stopRampSeconds);
                smooth &= Mathf.Abs(drive.Speed - speed) < s.beltSpeed * 0.15f;
                speed = drive.Speed;
                if (speed == wanted) return frame * FrameTime;
            }
            return float.PositiveInfinity;
        }

        // ------------------------------------------------------------------
        //  Extreme settings
        // ------------------------------------------------------------------
        private static (string, bool, string) Extremes(Vector3[][] shapes)
        {
            int runs = 0;
            string problem = null;
            foreach (float speed in new[] { -1f, 0f, 0.1f, 3f, 1000f, float.NaN, float.PositiveInfinity })
                foreach (float rate in new[] { -5f, 0f, 20f, 100000f, float.NaN })
                    foreach (int count in new[] { 0, 10, 150 })
                    {
                        CoalConveyorSettings s = new CoalConveyorSettings
                        {
                            beltSpeed = speed, spawnRate = rate, maximumPieces = count,
                            pieceSizeMin = 0.25f, pieceSizeMax = 0.06f, startRampSeconds = 0f, stopRampSeconds = float.NaN
                        };
                        runs++;
                        problem ??= Try(s, shapes);
                    }
            return ("Extreme speed, loading and pool settings are safe", problem == null, problem ?? runs + " combinations with uneven frame times");
        }

        private static string Try(CoalConveyorSettings s, Vector3[][] shapes)
        {
            string label = "speed " + s.beltSpeed + ", rate " + s.spawnRate + ", pool " + s.maximumPieces + ": ";
            try
            {
                CoalFlow flow = NewFlow(s, shapes);
                flow.Prefill(flow.Density(s.spawnRate, s.beltSpeed));
                BeltDrive drive = new BeltDrive();
                drive.Start(true);
                for (int frame = 0; frame < 240; frame++)
                {
                    if (frame == 200) drive.EmergencyStop();
                    Advance(flow, drive, s, frame % 7 == 0 ? 0.1f : frame % 5 == 0 ? 0f : FrameTime);
                    if (!PoolIsComplete(flow)) return label + "pool count changed";
                    if (!(drive.Speed >= 0f && drive.Speed <= BeltDrive.MaxSpeed)) return label + "belt speed " + drive.Speed;
                    if (frame % 10 == 0 && flow.SmallestGap() < CoalFlow.Clearance - 0.001f) return label + "lumps overlap";
                }
                for (int i = 0; i < flow.Count; i++)
                    if (!(flow[i].distance >= 0f && flow[i].distance < RideLength + 0.5f)) return label + "lump at " + flow[i].distance + " m";
                return null;
            }
            catch (Exception e)
            {
                return label + e.Message;
            }
        }
    }
}

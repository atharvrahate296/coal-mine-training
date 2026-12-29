using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using CoalMineVR.Scenarios;
using CoalMineVR.Scenarios.Environments;
using CoalMineVR.Scenarios.UI;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.Editor
{
    /// <summary>
    /// Checks the mine environments without Play: the story for every phase and answer, the walks of the
    /// rescue team, the sounds, the built objects in both quality levels, and that three visits leave
    /// nothing behind. It cannot judge how the mine looks or runs on a phone.
    /// </summary>
    public static class ScenarioEnvironmentSelfTest
    {
        // Targets of the plan, for the mine and the panel together
        private const int MaxDrawsInView = 150, MaxTrianglesInView = 300000, MaxLights = 8;
        private const float PhoneAspect = 9f / 19.5f;
        private const int Visits = 3, GarbageFrames = 300;
        private const float FrameTime = 1f / 30f;
        private const float PanelDistance = 2.25f; // farthest, on a tall phone
        private const float GlideMetresPerSecond = 2.5f, MinGlideSeconds = 0.9f; // as in ScenarioView

        private static readonly string[] AllowedShaders =
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Particles/Lit", "Universal Render Pipeline/Particles/Unlit"
        };

        [MenuItem("CoalMineVR/VR/Scenarios/Run Environment Self-Test")]
        public static void Run()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[Environment Self-Test] Stop Play first.");
                return;
            }

            int pass = 0, total = 0;
            foreach ((string name, bool ok, string detail) in Results())
            {
                total++;
                if (ok) pass++;
                string line = "[Environment Self-Test] " + (ok ? "PASS" : "FAIL") + " - " + name + " (" + detail + ")";
                if (ok) Debug.Log(line);
                else Debug.LogError(line);
            }
            string summary = "[Environment Self-Test] Total: " + pass + "/" + total + " passed.";
            if (pass == total) Debug.Log(summary);
            else Debug.LogError(summary);
        }

        public static IEnumerable<(string name, bool ok, string detail)> Results()
        {
            foreach (string id in ScenarioUiPreviewWindow.ScenarioIds) yield return StoryRules(id);
            yield return VentilationStory();
            yield return ElectricalStory();
            yield return RescueStory();
            yield return Sounds();
            foreach (string id in ScenarioUiPreviewWindow.ScenarioIds)
                foreach (DetailLevel level in new[] { DetailLevel.High, DetailLevel.Low })
                    foreach ((string, bool, string) result in Built(id, level)) yield return result;
        }

        private static (string, bool, string) Result(string name, List<string> problems, string detail)
        {
            return (name, problems.Count == 0, problems.Count == 0 ? detail : string.Join("; ", problems));
        }

        // ------------------------------------------------------------------
        //  Story
        // ------------------------------------------------------------------
        private static (string, bool, string) StoryRules(string id)
        {
            List<string> problems = new List<string>();
            ScenarioDefinition definition = ScenarioDefinitionLoader.Load(id).definition;
            EnvironmentState unknown = ScenarioStory.For(id, "not a phase", StoryMoment.Waiting);
            int critical = 0;
            foreach (ScenarioPhase phase in definition.phases)
            {
                EnvironmentState waiting = ScenarioStory.For(id, phase.id, StoryMoment.Waiting);
                EnvironmentState correct = ScenarioStory.For(id, phase.id, StoryMoment.Correct);
                EnvironmentState wrong = ScenarioStory.For(id, phase.id, StoryMoment.Incorrect);
                EnvironmentState mistake = ScenarioStory.For(id, phase.id, StoryMoment.CriticalMistake);

                if (phase.id != "debrief" && waiting.Equals(unknown)) problems.Add(phase.id + " has no story of its own");
                if (waiting.Alarm || correct.Alarm || wrong.Alarm) problems.Add(phase.id + " raises the alarm without a critical mistake");
                if (!wrong.Equals(waiting)) problems.Add(phase.id + ": a wrong answer must hold the mine back");

                if (!ScenarioUiPreviewWindow.CheckOf(definition, definition.phases.IndexOf(phase)).critical) continue;
                critical++;
                if (correct.Equals(waiting)) problems.Add(phase.id + ": the correct critical answer changes nothing");
                if (!mistake.Alarm || mistake.route != RouteStatus.Closed) problems.Add(phase.id + ": no alarm after a critical mistake");
                if (mistake.haze <= waiting.haze) problems.Add(phase.id + ": no thicker haze after a critical mistake");
            }
            return Result("Story rules " + id, problems, definition.phases.Count + " phases, " + critical + " critical");
        }

        private static EnvironmentState At(string id, string phase, StoryMoment moment = StoryMoment.Waiting) => ScenarioStory.For(id, phase, moment);

        private static (string, bool, string) VentilationStory()
        {
            const string id = "vent_failure";
            List<string> problems = new List<string>();
            if (!At(id, ScenarioStory.Intro).fanRunning) problems.Add("the fan does not run before the fault");
            foreach (string phase in new[] { "detect", "assess", "respond", "restore" })
                if (At(id, phase).fanRunning) problems.Add("the fan runs in " + phase);
            if (!(At(id, "detect").haze < At(id, "assess").haze && At(id, "assess").haze < At(id, "respond").haze)) problems.Add("the haze does not build up");
            EnvironmentState restored = At(id, "restore", StoryMoment.Correct);
            if (!restored.fanRunning || restored.haze >= At(id, "restore").haze) problems.Add("the airflow does not return");
            return Result("Ventilation story", problems, "stops, haze builds, returns after the correct answer");
        }

        private static (string, bool, string) ElectricalStory()
        {
            const string id = "electrical_fault";
            List<string> problems = new List<string>();
            if (!At(id, "detect").sparking || !At(id, "isolate").sparking) problems.Add("no sparks before isolation");
            EnvironmentState off = At(id, "isolate", StoryMoment.Correct), locked = At(id, "secure", StoryMoment.Correct);
            if (off.sparking || off.supplyOn || off.locked) problems.Add("wrong state after isolation");
            if (!locked.locked || locked.supplyOn) problems.Add("no lock after the lock-out answer");
            foreach (string phase in new[] { "detect", "isolate", "secure", "repair", "debrief" })
                foreach (StoryMoment moment in Enum.GetValues(typeof(StoryMoment)))
                {
                    // Only these two questions are critical.
                    if (moment == StoryMoment.CriticalMistake && phase != "isolate" && phase != "secure") continue;
                    EnvironmentState state = At(id, phase, moment);
                    if (state.sparking && !state.supplyOn) problems.Add(phase + " " + moment + ": sparks without supply");
                    if (state.locked && state.supplyOn) problems.Add(phase + " " + moment + ": locked but live");
                    if (state.electricianAtCable && !state.locked) problems.Add(phase + " " + moment + ": work on an unlocked cable");
                }
            return Result("Electrical story", problems, "isolate, lock, then repair");
        }

        private static (string, bool, string) RescueStory()
        {
            const string id = "rescue_team";
            List<string> problems = new List<string>();
            TeamStep last = TeamStep.AtBase;
            foreach (string phase in new[] { "mobilise", "approach", "locate", "evacuate" })
                foreach (StoryMoment moment in new[] { StoryMoment.Waiting, StoryMoment.Correct })
                {
                    TeamStep step = At(id, phase, moment).team;
                    if (step < last) problems.Add(phase + ": the team goes back to " + step);
                    last = step;
                }
            foreach (StoryMoment moment in new[] { StoryMoment.Waiting, StoryMoment.Incorrect, StoryMoment.CriticalMistake })
                if (At(id, "approach", moment).team > TeamStep.AtGate) problems.Add("the team enters before the correct answer");
            if (At(id, "debrief").team != TeamStep.BackAtBase) problems.Add("the team is not back at the end");
            return Result("Rescue story", problems, "the team moves on with the phases");
        }

        // ------------------------------------------------------------------
        //  Sounds
        // ------------------------------------------------------------------
        private static (string, bool, string) Sounds()
        {
            List<string> problems = new List<string>();
            foreach ((string name, float[] samples, bool loop) in new[]
            {
                ("fan", MineSounds.FanLoop(), true), ("alarm", MineSounds.AlarmLoop(), true), ("crackle", MineSounds.Crackle(), false)
            })
            {
                float peak = 0f, step = 0f;
                for (int i = 0; i < samples.Length; i++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
                    if (i > 0) step = Mathf.Max(step, Mathf.Abs(samples[i] - samples[i - 1]));
                }
                if (peak < 0.05f || peak > 1f) problems.Add(name + " has a peak of " + peak.ToString("0.00"));
                if (loop && Mathf.Abs(samples[0] - samples[samples.Length - 1]) > step) problems.Add(name + " clicks where it repeats");
                if (!loop && Mathf.Abs(samples[samples.Length - 1]) > 0.02f) problems.Add(name + " is cut off at the end");
            }
            return Result("Sounds", problems, "loops join, levels in range");
        }

        // ------------------------------------------------------------------
        //  Built environments
        // ------------------------------------------------------------------
        private static List<(string, bool, string)> Built(string id, DetailLevel level)
        {
            ScenarioQuality.Temporary = level;
            try
            {
                return BuiltNow(id, id + " " + level);
            }
            finally
            {
                ScenarioQuality.Temporary = null;
            }
        }

        private static List<(string, bool, string)> BuiltNow(string id, string label)
        {
            List<(string, bool, string)> results = new List<(string, bool, string)>();
            ScenarioDefinition definition = ScenarioDefinitionLoader.Load(id).definition;
            HashSet<Object> before = RuntimeAssets();
            GameObject cameraObject = new GameObject("EnvironmentTestCamera") { hideFlags = HideFlags.HideAndDontSave };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            ScenarioEnvironment environment = null;
            ScenarioUiRig rig = null;
            try
            {
                environment = ScenarioEnvironment.Create(id, null, true);
                rig = new ScenarioUiRig(null, true, false);
                rig.SetAspect(PhoneAspect);
                results.Add(Parts(label, environment, rig));
                results.Add(InView(label, environment, rig, definition, camera));
                results.Add(Garbage(label, environment, rig, camera));
                results.Add(ClosedPanel(label, rig));
                results.Add(PanelSpace(label, environment, definition, camera));
                if (id == "rescue_team" && !ScenarioQuality.IsLow) results.Add(TeamWalk(environment, definition)); // the walk has no quality
            }
            finally
            {
                if (rig != null) rig.Dispose();
                if (environment != null) environment.Dispose();
                Object.DestroyImmediate(cameraObject);
            }

            List<string> left = new List<string>();
            foreach (Object asset in RuntimeAssets())
                if (!before.Contains(asset)) left.Add(asset.GetType().Name + " " + asset.name);
            results.Add(Result("Cleanup " + label, left, "nothing left in memory"));
            results.Add(RepeatedVisits(label, id, definition));
            return results;
        }

        // Opens and leaves the scenario several times, and shows a question each time.
        private static (string, bool, string) RepeatedVisits(string label, string id, ScenarioDefinition definition)
        {
            List<string> problems = new List<string>();
            int assets = RuntimeAssets().Count, objects = SceneObjects();
            for (int visit = 1; visit <= Visits; visit++)
            {
                ScenarioEnvironment environment = ScenarioEnvironment.Create(id, null, true);
                ScenarioUiRig rig = new ScenarioUiRig(null, true, false);
                ShowStation(1, environment, rig, definition, null);
                rig.Dispose();
                environment.Dispose();
                int moreAssets = RuntimeAssets().Count - assets, moreObjects = SceneObjects() - objects;
                if (moreAssets > 0 || moreObjects > 0) problems.Add("visit " + visit + " left " + moreAssets + " assets and " + moreObjects + " objects");
            }
            return Result("Repeated visits " + label, problems, Visits + " visits, nothing added");
        }

        private static int SceneObjects()
        {
            int count = 0;
            foreach (Object item in Resources.FindObjectsOfTypeAll(typeof(GameObject)))
                if (!EditorUtility.IsPersistent(item)) count++;
            return count;
        }

        /// <summary>The mine and the panel as the trainee sees them at this viewpoint. Returns the name of the phase.</summary>
        private static string ShowStation(int station, ScenarioEnvironment environment, ScenarioUiRig rig, ScenarioDefinition definition, Camera camera)
        {
            bool isPhase = station > 0 && station <= definition.phases.Count;
            string phase = station == 0 ? ScenarioStory.Intro : isPhase ? definition.phases[station - 1].id : ScenarioStory.Results;
            environment.EnterPhase(phase);
            if (camera != null) environment.Settle(camera);
            rig.PlaceAt(environment.Station(station), 0f);
            if (isPhase)
            {
                ScenarioCheck check = ScenarioUiPreviewWindow.CheckOf(definition, station - 1);
                rig.ShowQuestion(definition, station - 1, check, check.options);
            }
            else
            {
                rig.ShowIntro(definition);
            }
            rig.Snap();
            return phase;
        }

        // Everything made in code. Files of the project stay loaded and do not count.
        private static HashSet<Object> RuntimeAssets()
        {
            HashSet<Object> found = new HashSet<Object>();
            foreach (Type type in new[] { typeof(Mesh), typeof(Material), typeof(Texture2D), typeof(AudioClip) })
                foreach (Object asset in Resources.FindObjectsOfTypeAll(type))
                    if (!EditorUtility.IsPersistent(asset)) found.Add(asset);
            return found;
        }

        private static (string, bool, string) Parts(string label, ScenarioEnvironment environment, ScenarioUiRig rig)
        {
            List<string> problems = new List<string>();
            int lights = 0;
            HashSet<Material> materials = new HashSet<Material>();
            foreach (GameObject root in new[] { environment.Root, rig.Root })
            {
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.GetComponent<TMP_Text>() != null) continue;
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null || Array.IndexOf(AllowedShaders, material.shader.name) < 0)
                            problems.Add(renderer.name + " uses " + (material == null ? "no material" : material.shader.name));
                        else materials.Add(material);
                    }
                }
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                {
                    lights++;
                    if (light.shadows != LightShadows.None) problems.Add(light.name + " casts shadows");
                }
            }
            if (lights > MaxLights) problems.Add(lights + " lights, more than " + MaxLights);
            if (environment.Root.GetComponentsInChildren<Collider>(true).Length > 0) problems.Add("colliders would block taps on the panel");
            return Result("Parts " + label, problems, materials.Count + " materials, " + lights + " lights without shadows");
        }

        // An upper estimate: every material of every visible renderer is one draw call. The Frame Debugger has the exact number.
        private static (string, bool, string) InView(string label, ScenarioEnvironment environment, ScenarioUiRig rig, ScenarioDefinition definition, Camera camera)
        {
            List<string> problems = new List<string>();
            int mostDraws = 0, mostTriangles = 0;
            string where = "";
            camera.fieldOfView = ScenarioUiRig.FieldOfView;
            camera.aspect = PhoneAspect;
            for (int station = 0; station < environment.StationCount; station++)
            {
                camera.transform.position = environment.Station(station);
                string phase = ShowStation(station, environment, rig, definition, camera);
                for (int turn = 0; turn < 360; turn += 30)
                {
                    camera.transform.rotation = Quaternion.Euler(0f, turn, 0f);
                    Plane[] view = GeometryUtility.CalculateFrustumPlanes(camera);
                    int draws = 0, triangles = 0;
                    foreach (GameObject root in new[] { environment.Root, rig.Root })
                        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                        {
                            if (!renderer.enabled) continue;
                            // Particles have no size yet, so they always count.
                            if (!(renderer is ParticleSystemRenderer) && !GeometryUtility.TestPlanesAABB(view, renderer.bounds)) continue;
                            draws += renderer.sharedMaterials.Length;
                            Mesh mesh = MeshOf(renderer);
                            for (int i = 0; mesh != null && i < mesh.subMeshCount; i++) triangles += (int)mesh.GetIndexCount(i) / 3;
                        }
                    if (draws > mostDraws)
                    {
                        mostDraws = draws;
                        where = phase + (turn == 0 ? "" : " turned " + turn + " degrees");
                    }
                    mostTriangles = Mathf.Max(mostTriangles, triangles);
                }
            }
            camera.transform.rotation = Quaternion.identity;
            if (mostDraws > MaxDrawsInView) problems.Add(mostDraws + " draw calls in " + where + ", more than " + MaxDrawsInView);
            if (mostTriangles > MaxTrianglesInView) problems.Add(mostTriangles + " triangles, more than " + MaxTrianglesInView);
            return Result("In view " + label, problems, "at most " + mostDraws + " draw calls (" + where + ") and " + mostTriangles + " triangles, panel included");
        }

        private static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            return filter != null ? filter.sharedMesh : null;
        }

        // While the trainee moves on, nothing of the panel may glow in the dark.
        private static (string, bool, string) ClosedPanel(string label, ScenarioUiRig rig)
        {
            rig.SetOpen(0.2f);
            rig.Tick(FrameTime);
            rig.SetOpen(0f);
            rig.Tick(FrameTime);
            List<string> problems = new List<string>();
            foreach (Renderer renderer in rig.Root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer.GetComponent<TMP_Text>() != null) continue;
                foreach (Material material in renderer.sharedMaterials)
                    if (material.HasProperty("_BaseColor") && material.GetColor("_BaseColor").maxColorComponent > 0.01f)
                        problems.Add(renderer.name + " stays visible");
            }
            rig.SetOpen(1f);
            return Result("Closed panel " + label, problems, "completely dark");
        }

        // The Editor can allocate a little on its own, so only garbage in every frame counts.
        private static (string, bool, string) Garbage(string label, ScenarioEnvironment environment, ScenarioUiRig rig, Camera camera)
        {
            for (int i = 0; i < 30; i++) Frame(environment, rig, camera);
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            for (int i = 0; i < GarbageFrames; i++) Frame(environment, rig, camera);
            recorder.enabled = false;
            int allocations = recorder.sampleBlockCount;
            recorder.CollectFromAllThreads();

            List<string> problems = new List<string>();
            if (allocations >= GarbageFrames) problems.Add(allocations + " allocations in " + GarbageFrames + " frames");
            return Result("Garbage " + label, problems, allocations + " allocations in " + GarbageFrames + " frames");
        }

        private static void Frame(ScenarioEnvironment environment, ScenarioUiRig rig, Camera camera)
        {
            rig.Tick(FrameTime);
            environment.Tick(FrameTime, camera);
            environment.ApplyAtmosphere(camera);
        }

        // Nothing may stand between the trainee and the panel, or in the panel, at any station and after any answer.
        private static (string, bool, string) PanelSpace(string label, ScenarioEnvironment environment, ScenarioDefinition definition, Camera camera)
        {
            List<string> problems = new List<string>();
            if (environment.StationCount != definition.phases.Count + 2) problems.Add("wrong number of viewpoints");
            int cases = 0;
            for (int station = 0; station < environment.StationCount; station++)
            {
                bool isPhase = station > 0 && station <= definition.phases.Count;
                string phase = station == 0 ? ScenarioStory.Intro : isPhase ? definition.phases[station - 1].id : ScenarioStory.Results;
                Vector3 eye = environment.Station(station);
                camera.transform.position = eye;
                foreach (StoryMoment moment in Enum.GetValues(typeof(StoryMoment)))
                {
                    if (moment != StoryMoment.Waiting && !isPhase) continue;
                    if (moment == StoryMoment.CriticalMistake && !ScenarioUiPreviewWindow.CheckOf(definition, station - 1).critical) continue;
                    environment.EnterPhase(phase);
                    if (moment != StoryMoment.Waiting) environment.React(moment == StoryMoment.Correct, moment == StoryMoment.CriticalMistake);
                    environment.Settle(camera);
                    cases++;
                    string blocking = FindInside(environment.Root, eye);
                    if (blocking != null) problems.Add(phase + " " + moment + ": " + blocking + " is in the way");
                }
            }
            return Result("Panel space " + label, problems, cases + " cases clear");
        }

        private static string FindInside(GameObject root, Vector3 eye)
        {
            List<Vector3> vertices = new List<Vector3>();
            Mesh posed = new Mesh();
            try
            {
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    Mesh mesh = MeshOf(renderer);
                    if (mesh == null || renderer.GetComponent<TMP_Text>() != null || renderer.sharedMaterial.renderQueue >= 3000) continue; // see-through glow
                    if (renderer is SkinnedMeshRenderer skinned)
                    {
                        skinned.BakeMesh(posed, true);
                        mesh = posed;
                    }
                    mesh.GetVertices(vertices);
                    Matrix4x4 matrix = renderer.transform.localToWorldMatrix;
                    foreach (Vector3 vertex in vertices)
                    {
                        Vector3 point = matrix.MultiplyPoint3x4(vertex) - eye;
                        float height = point.y + eye.y;
                        if (point.z > -0.2f && point.z < PanelDistance + 0.1f && Mathf.Abs(point.x) < 0.70f && height > 0.25f && height < 2.66f)
                            return renderer.name + " at " + matrix.MultiplyPoint3x4(vertex).ToString("0.00");
                    }
                }
                return null;
            }
            finally
            {
                Object.DestroyImmediate(posed);
            }
        }

        // Walks the team through a drill with correct answers, together with the camera.
        private static (string, bool, string) TeamWalk(ScenarioEnvironment environment, ScenarioDefinition definition)
        {
            List<string> problems = new List<string>();
            WalkerMotion[] team = new WalkerMotion[4];
            for (int i = 0; i < team.Length; i++)
            {
                Vector2 place = RescueFormation.Slot(TeamStep.AtBase, (TeamMember)i, out float yaw);
                team[i] = new WalkerMotion();
                team[i].Place(place, yaw);
            }

            float closest = 99f, tightest = 99f, longest = 0f;
            float eye = environment.Station(0).z;
            for (int station = 1; station <= definition.phases.Count + 1; station++)
            {
                bool isPhase = station <= definition.phases.Count;
                string phase = isPhase ? definition.phases[station - 1].id : ScenarioStory.Results;
                foreach (StoryMoment moment in isPhase ? new[] { StoryMoment.Waiting, StoryMoment.Correct } : new[] { StoryMoment.Waiting })
                {
                    TeamStep step = ScenarioStory.For(definition.id, phase, moment).team;
                    for (int i = 0; i < team.Length; i++)
                    {
                        Vector2 place = RescueFormation.Slot(step, (TeamMember)i, out float yaw);
                        team[i].GoTo(place, yaw);
                    }
                    float from = eye, to = environment.Station(station).z;
                    float seconds = Mathf.Max(MinGlideSeconds, Mathf.Abs(to - from) / GlideMetresPerSecond);
                    float walking = 0f, gap = 99f;
                    for (float time = 0f; time < WalkerMotion.MaxSeconds + 1f; time += FrameTime)
                    {
                        eye = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, time / seconds));
                        for (int i = 0; i < team.Length; i++)
                        {
                            if (team[i].Moving) walking = time;
                            team[i].Step(FrameTime);
                            closest = Mathf.Min(closest, team[i].Position.y - eye);
                            for (int j = 0; j < i; j++) gap = Mathf.Min(gap, (team[i].Position - team[j].Position).magnitude);
                        }
                        float span = (team[(int)TeamMember.FarBearer].Position - team[(int)TeamMember.NearBearer].Position).magnitude;
                        if (Mathf.Abs(span - RescueFormation.StretcherSpan) > 0.05f) problems.Add(phase + ": the bearers lose the stretcher");
                    }
                    tightest = Mathf.Min(tightest, gap);
                    if (gap < 0.55f) problems.Add("two workers come within " + gap.ToString("0.00") + " m on the way to " + step);
                    longest = Mathf.Max(longest, walking);
                    if (longest > WalkerMotion.MaxSeconds + 0.2f) problems.Add(phase + ": the walk takes too long");
                }
            }
            if (closest < PanelDistance + 0.3f) problems.Add("a worker comes within " + closest.ToString("0.00") + " m of the trainee");
            return Result("Rescue walk", problems, "nearest to the trainee " + closest.ToString("0.0") + " m, between workers " + tightest.ToString("0.00") +
                          " m, longest walk " + longest.ToString("0.0") + " s");
        }
    }
}

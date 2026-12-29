using System;
using UnityEngine;
using TMPro;
using CoalMineVR.Scenarios.ElectricalFault;
using CoalMineVR.Scenarios.RescueTeam;
using CoalMineVR.Scenarios.UI;
using CoalMineVR.Scenarios.VentilationFailure;
using Object = UnityEngine.Object;

namespace CoalMineVR.Scenarios.Environments
{
    /// <summary>
    /// The mine around the panel. ScenarioStory says what it shows for a phase and an answer; this class
    /// moves the shared parts there (haze, lamps, route gate, alarm) and a subclass moves its own.
    /// It has no flow and no input, so ScenarioView (in Play) and the Editor preview use the same object.
    /// </summary>
    public abstract class ScenarioEnvironment : IDisposable
    {
        // Seconds the panel stays closed after an answer, so that the trainee sees the mine react.
        private const float WatchCritical = 3f, WatchChange = 2.8f, WatchNothing = 0.6f;

        private const float ClearFog = 0.032f, ThickFog = 0.125f; // the panel is readable through the thickest haze
        private static readonly Color HazeColor = new Color(0.075f, 0.070f, 0.062f);
        private static readonly Color AlarmFog = new Color(0.045f, 0.004f, 0.003f), AlarmAmbient = new Color(0.16f, 0.018f, 0.012f);
        private const float AlarmVolume = 0.22f;

        private string scenarioId, phaseId;
        private StatusLamps statusLamps;
        private RouteGate gate;
        private Transform dustHost;
        private ParticleSystem dust;
        private AudioSource alarmSound;
        private float haze, alarm, pulse;

        internal ScenarioUiKit Kit { get; private set; }
        internal MineTunnel Tunnel { get; private set; }
        protected bool Preview { get; private set; }
        protected Transform World { get; private set; }

        /// <summary>Parent of every object of the environment.</summary>
        public GameObject Root { get; private set; }
        /// <summary>What the mine is showing or moving towards.</summary>
        public EnvironmentState State { get; private set; }

        // ------------------------------------------------------------------
        //  Building
        // ------------------------------------------------------------------
        /// <summary>Returns null for an unknown scenario.</summary>
        /// <param name="preview">True when shown by an Editor window outside Play.</param>
        public static ScenarioEnvironment Create(string scenarioId, Transform parent, bool preview = false)
        {
            ScenarioEnvironment environment;
            switch (scenarioId)
            {
                case VentilationFailureManager.ScenarioId: environment = new VentilationEnvironment(); break;
                case ElectricalFaultManager.ScenarioId: environment = new ElectricalEnvironment(); break;
                case RescueTeamManager.ScenarioId: environment = new RescueEnvironment(); break;
                default: return null;
            }
            environment.scenarioId = scenarioId;
            environment.Preview = preview;
            environment.BuildAll(parent);
            return environment;
        }

        private void BuildAll(Transform parent)
        {
            Kit = new ScenarioUiKit(Preview);
            World = Kit.NewObject("MineEnvironment", parent);
            Root = World.gameObject;
            Tunnel = new MineTunnel(Kit, World, Options);
            statusLamps = new StatusLamps(Kit, Tunnel);
            foreach (float z in StatusLampZ) statusLamps.Add(new Vector3(-0.45f, 3.2f, z));
            statusLamps.Commit(World);
            gate = new RouteGate(Kit, Tunnel, World, GateZ);
            alarmSound = Sound("AlarmSound", new Vector3(0f, 2.8f, GateZ), "AlarmLoop", MineSounds.AlarmLoop(), true, 30f);

            dustHost = Kit.NewObject("Dust", World);
            Material mote = CmvrCaveKit.Additive(Kit.Assets, "CoalDustMote", Tunnel.Library.soft, new Color(1f, 0.9f, 0.74f, 0.5f)); // as in Scenario 1
            dust = CmvrCaveKit.DustMotes(dustHost, mote, Mathf.RoundToInt(110 * ScenarioQuality.Amount));
            ParticleSystem.VelocityOverLifetimeModule drift = dust.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;

            Build();
            Tunnel.Combine(World);

            State = ScenarioStory.For(scenarioId, ScenarioStory.Intro, StoryMoment.Waiting);
            phaseId = ScenarioStory.Intro;
            haze = State.haze;
            gate.Show(State.route);
            Changed(true);

            // Objects of the shared cave kit do not carry the flag that keeps previews out of saved scenes.
            if (!Preview) return;
            foreach (Transform item in World.GetComponentsInChildren<Transform>(true)) item.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }

        internal abstract MineTunnelOptions Options { get; }
        /// <summary>Viewpoints along the tunnel: the intro, one for each phase, and the results.</summary>
        protected abstract float[] StationZ { get; }
        protected abstract float[] StatusLampZ { get; }
        protected abstract float GateZ { get; }

        protected abstract void Build();

        /// <summary>State has a new value. Immediate means there is nothing on screen yet to move from.</summary>
        protected abstract void Changed(bool immediate);

        protected abstract void Animate(float deltaTime);

        /// <summary>Speed of the dust towards the trainee, in metres per second.</summary>
        protected virtual float AirSpeed => 0.06f;

        /// <summary>Seconds to watch the start of a phase before its panel opens.</summary>
        protected virtual float OpeningSeconds(string phase) => 0f;

        public void Dispose()
        {
            ScenarioUiKit.Release(Root);
            Kit.Dispose();
        }

        // ------------------------------------------------------------------
        //  Story
        // ------------------------------------------------------------------
        public int StationCount => StationZ.Length;

        /// <summary>Eye position of a station. 0 is the intro, 1 to n the phases, n + 1 the results. All look along +Z.</summary>
        public Vector3 Station(int index)
        {
            return new Vector3(0f, ScenarioUiRig.EyeHeight, StationZ[Mathf.Clamp(index, 0, StationZ.Length - 1)]);
        }

        /// <summary>Shows the start of a phase, or ScenarioStory.Intro or Results. Returns the seconds worth watching.</summary>
        public float EnterPhase(string phase)
        {
            phaseId = phase;
            Set(ScenarioStory.For(scenarioId, phase, StoryMoment.Waiting));
            return OpeningSeconds(phase);
        }

        /// <summary>Reacts to an answer. Returns the seconds worth watching.</summary>
        public float React(bool correct, bool criticalMistake)
        {
            StoryMoment moment = correct ? StoryMoment.Correct : criticalMistake ? StoryMoment.CriticalMistake : StoryMoment.Incorrect;
            bool changed = Set(ScenarioStory.For(scenarioId, phaseId, moment));
            return criticalMistake ? WatchCritical : changed ? WatchChange : WatchNothing;
        }

        private bool Set(EnvironmentState next)
        {
            if (next.Equals(State)) return false;
            State = next;
            gate.Show(next.route);
            Changed(false);
            return true;
        }

        // ------------------------------------------------------------------
        //  Motion
        // ------------------------------------------------------------------
        public void Tick(float deltaTime, Camera camera)
        {
            haze = Mathf.MoveTowards(haze, State.haze, deltaTime * (State.Alarm ? 0.45f : 0.25f));
            alarm = Mathf.MoveTowards(alarm, State.Alarm ? 1f : 0f, deltaTime * 1.4f);
            pulse = statusLamps.Tick(deltaTime, State.route);
            gate.Tick(deltaTime);
            Tunnel.Tick(camera, 1f - 0.4f * alarm);
            SetLoop(alarmSound, alarm * AlarmVolume);

            dustHost.localPosition = new Vector3(0f, camera.transform.position.y, camera.transform.position.z);
            ParticleSystem.VelocityOverLifetimeModule drift = dust.velocityOverLifetime;
            drift.z = new ParticleSystem.MinMaxCurve(-AirSpeed);
            if (Preview) dust.Simulate(deltaTime, true, false);

            Animate(deltaTime);
        }

        /// <summary>Finishes every movement at once, for still previews and tests.</summary>
        public void Settle(Camera camera)
        {
            for (int i = 0; i < 100; i++) Tick(0.1f, camera);
        }

        /// <summary>Haze and ambient light. These are scene settings, so the caller decides when to change them.</summary>
        public void ApplyAtmosphere(Camera camera)
        {
            Color fog = Color.Lerp(ScenarioUiRig.Background, HazeColor, haze) + AlarmFog * (alarm * pulse);
            fog.a = 1f;
            camera.backgroundColor = fog;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = Mathf.Lerp(ClearFog, ThickFog, haze);

            // Same underground light as Scenarios 1 and 2. The alarm adds red here, not with one more lamp.
            Color red = AlarmAmbient * (alarm * pulse);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.15f, 0.17f) + red;
            RenderSettings.ambientEquatorColor = new Color(0.115f, 0.12f, 0.13f) + red;
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.055f, 0.05f) + red * 0.5f;
        }

        // ------------------------------------------------------------------
        //  Helpers for the environments
        // ------------------------------------------------------------------
        internal static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        internal AudioSource Sound(string name, Vector3 position, string clipName, float[] samples, bool loop, float reach)
        {
            AudioSource source = Kit.NewObject(name, World, position).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f; // the viewpoint glides between stations
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = reach;
            source.clip = MineSounds.Clip(Kit.Assets, clipName, samples);
            return source;
        }

        internal void SetLoop(AudioSource source, float volume)
        {
            source.volume = volume;
            bool audible = volume > 0.002f && !Preview;
            if (audible && !source.isPlaying) source.Play();
            else if (!audible && source.isPlaying) source.Stop();
        }

        /// <summary>Lit sign that hangs from the roof.</summary>
        internal void HangingSign(string text, Vector3 center, float width, Color color)
        {
            Tunnel.HangingBoard(center, width, 0.30f);
            TextMeshPro label = Kit.NewText(World, text, 0.095f, color, true, TextAlignmentOptions.Center, Kit.PlainText);
            ScenarioUiKit.PlaceText(label, center + Vector3.back * 0.034f, width - 0.12f, 0.20f);
        }
    }
}

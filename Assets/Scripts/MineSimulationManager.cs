// =====================================================================================
//  MineSimulationManager.cs
//  CoalMineVR - Industrial VR Disaster & Evacuation Simulation Engine
//  CoalMineVR industrial safety training platform
//
//  Engine  : Unity 6 (6000.x) + URP 17.x | Android 10+ (API 29+), IL2CPP, ARM64
//  Input   : New Input System only (Touchscreen / Pointer / Keyboard / Gyroscope)
//  Scene   : VRMode (Build index 2) -> returns to MainMenu
//
//  v6 CHANGES (hyper-real cave architecture pass)
//   - The box walls and floating cube "lumps" are gone. The intake drift and the T-junction
//     cross-cut are continuous vertex-displaced cave shells (CmvrCaveKit.Tunnel): multi-octave
//     3D noise, coal-seam strata ledges, rubble-filled rib/floor corners, a drainage channel
//     with wet seepage patches (smoothness 0.78), an arched fractured shale roof and a coal end
//     face. Normals + tangents are recalculated and ambient occlusion is baked into vertex
//     colours (crevices, floor/rib corners, roof shoulders down to 0.25 / 0.25 / 0.28).
//   - Every rock, coal, timber, steel, gravel, ballast, duct and pipe material now carries a
//     procedural normal map (_BumpMap, _NORMALMAP, _BumpScale 1.4) and a metallic/smoothness
//     map (_MetallicGlossMap). Coal and shale use bundled texture sets.
//   - Props: chamfered steel I-beam arches with fish-plate splices and crown wedges, weld-mesh
//     roof lagging, rock bolts with plates, rough-hewn notched timber sets with wedges in the
//     cross-cut, displaced rock boulders, swept rails on rough sleepers in crushed-stone ballast
//     with fishplates, corrugated vent duct with collars and straps, flanged air/water mains
//     with pressure gauges and isolation valves, sagging armoured cable on porcelain
//     insulators, reflective 10 m / 20 m / 30 m / 40 m distance boards.
//   - Atmosphere: 2700 K tungsten bulkhead lamps with soft halos, beacon and
//     station halos that follow the live strobe/flicker, floating coal-dust motes in the
//     cap-lamp beam, ExponentialSquared fog, tri-light ambient, a dim warm reflection cubemap,
//     and a 5500 K LED cap lamp that lags/sways like a helmet-mounted lamp (Quaternion.Slerp).
//   - Gameplay, questions, timers (decisionSeconds / caveInDecisionSeconds / oxygenSeconds),
//     controls, AR marker walk-through (arWalkMultiplier) and all keys are unchanged.
//
//  v5 CHANGES (Dispatch-console integration pass)
//   - Phase 3 gating: the blackout SMOKE MAZE (SmokeMazeController) starts only after WEAR MASK
//     has been donned. While it runs the main O2 HUD is hidden (one air timer, never two);
//     success unlocks the T-junction + cage, failure is recorded in C4 and ends in Fatal().
//     StopSmokeEvacuation() is called from Fatal(), ShowDebrief() and OnDestroy().
//   - Toast queue: "METHANE ALARM" and "TAP WEAR MASK" no longer overwrite each other.
//   - O2 HUD shows OxyTotal from the first frame (was a hard-coded "25.0 s").
//   - Trainee ID loaded from PlayerPrefs "CMVR_TraineeId"; scenario code written with results.
//   - Deprecated Find* calls removed (FindAnyObjectByType / scene-root traversal).
//   - Every runtime Texture2D, Sprite, Material and AudioClip is destroyed in OnDestroy().
//   - Unified dispatch palette, 0.96x press spring on all buttons, >= 110-unit touch targets,
//     DGMS Competency Assessment Certificate with PASS/FAIL stamp, [PASS]/[FAIL] badges and
//     a cloud/offline sync pill.
//
//  ENVIRONMENT ARCHITECTURE
//  The drill assembles procedural tunnels and equipment with bundled geology and hardware assets. Drop this component on an empty GameObject in
//  an empty scene and press Play.
//
//  DRILL FLOW (DGMS emergency evacuation, 4 scored competency checks)
//   Phase 1  Shift Walk-In & Strata Sounding     -> Check 1: sound the roof, support or advance
//   Phase 2  Strata Failure, Tremor & Cave-In     -> Check 2: retreat under supported roof
//   Phase 3  Toxic Gas, Blackout & Hypoxia Sprint -> Check 3: don the self-rescuer (25 s O2)
//   Phase 4  Cap-Lamp Navigation & T-Junction     -> Check 4: choose the intake escapeway
//   Phase 5  Shaft Cage, Ascent & DGMS Debrief    -> BackendSync + return to MainMenu
//
//  CONTROLS
//   Phone : left half = floating move joystick | right half = drag to look, tap to interact
//           gyroscope adds look on top | INTERACT button when an object is in focus
//           Android BACK twice = return to MainMenu
//   Editor: WASD / arrows move, Q/E or mouse-drag look, click or F to interact,
//           ESC twice = MainMenu, developer phase panel top-left
//
//  AR MARKER WALK-THROUGH MODE
//   The main menu can start this scene with PlayerPrefs "CMVR_UseMarker" = 1, meaning the
//   trainee printed the MineAnchorMarker image and put it on the floor. In that mode an
//   ARTrackedImageManager is created at runtime (AR Foundation 6 + ARCore): the on-screen
//   prompt asks the trainee to point the camera at the marker, and the first locked
//   detection parents MineEnvironment to the marker so the whole mine tunnel is anchored
//   to the printed image at true room scale (arMineScale = 1 by default). Physical walking
//   then translates the trainee through the tunnel via the XROrigin / TrackedPoseDriver
//   camera; the on-screen joystick & gyroscope become a fallback that slides the anchored
//   world under the camera. If AR is unsupported (editor play mode, no ARCore, missing
//   library, no camera permission) the scene cleanly falls back to the classic mode.
//   All 5 DGMS phases, the wear-mask button and every existing control are unchanged.
//
//  v2 UI / UX POLISH
//   - Critical-action pulse: UpdateCriticalPulse() drives a smooth, continuous breathing
//     scale from Mathf.Sin(Time.time * 6f) on the WEAR MASK button (plus a soft halo and a
//     brightening tint), with the amplitude rising as the breathable air runs out. The
//     context action button pulses only while it offers a life-saving interaction.
//   - Audio + haptic feedback: a dedicated PASS chime (clipPass) and equipment latch
//     (clipLatch) are synthesised alongside the existing bank, and Buzz(Haptic) plays
//     distinct amplitude-controlled vibration waveforms (Tick / Confirm / Success /
//     Warning / Failure / Impact) through android.os.VibrationEffect, falling back to
//     Handheld.Vibrate() on any device that refuses the service.
//   - UI scaling integrity: one balanced type scale across the HUD, the decision card and
//     the debrief certificate, with tight auto-size ranges so no label collapses to
//     unreadable or wraps awkwardly at 1080 x 1920 and up.
//   - All on-screen text is plain ASCII so it renders in the default TMP font.
//
//  BUILD NOTE: shaders are looked up with Shader.Find, so make sure
//  "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit" and "Sprites/Default"
//  are in Project Settings > Graphics > Always Included Shaders (or used by any material in
//  the build). For the full v6 look also include "Universal Render Pipeline/Particles/Lit"
//  (vertex-colour AO on the cave shell) and "Universal Render Pipeline/Particles/Unlit"
//  (additive halos and dust motes). Without them the code falls back to URP Lit /
//  Sprites/Default automatically - it still runs, just without baked AO and additive glow. TextMesh Pro Essentials must be imported (default font asset).
//  For the AR marker mode, enable ARCore in XR Plug-in Management and add the URP
//  "ARBackgroundRendererFeature" to your Universal Renderer so the camera feed is drawn.
// =====================================================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Unity.XR.CoreUtils;                              // XROrigin (AR marker mode)
using UnityEngine.InputSystem.XR;                     // TrackedPoseDriver (AR marker mode)
using UnityEngine.XR.ARFoundation;                    // ARSession / ARTrackedImageManager
using UnityEngine.XR.ARSubsystems;                    // XRReferenceImageLibrary / RuntimeReferenceImageLibrary
using TMPro;
using CoalMineVR.Conveyor;

public class MineSimulationManager : MonoBehaviour
{
    // ---------------------------------------------------------------- Inspector
    [Header("Trainee & Session")]
    [SerializeField] private string traineeId = "EMP-1042";
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField, Range(0.1f, 1f)] private float passPercent = 0.75f;

    [Header("Movement & Look")]
    [SerializeField] private float walkSpeed = 2.6f;
    [SerializeField] private float hypoxiaWalkSpeed = 1.8f;
    [SerializeField] private float touchLookSensitivity = 0.12f;
    [SerializeField] private float mouseLookSensitivity = 0.18f;
    [SerializeField] private float joystickRadius = 120f;
    [SerializeField] private bool useGyro = true;
    [SerializeField] private float gyroSensitivity = 1.0f;

    [Header("Emergency Timing")]
    [SerializeField] private float oxygenSeconds = 60f; // gas-leak reaction window (floored at 60 s in code so old scene values can't shorten it)
    [SerializeField] private float decisionSeconds = 30f;
    [SerializeField] private float caveInDecisionSeconds = 15f;
    [SerializeField, Range(0.1f, 1f)] private float respiratorFullCreditFraction = 0.5f;
    [SerializeField] private bool shuffleOptions = true;

    [Header("Developer")]
    [SerializeField] private bool showDebugPanel = false;

    [Header("Coal Conveyor")]
    [SerializeField] private CoalConveyorSettings conveyorSettings = new CoalConveyorSettings();

    // ---------------------------------------------------------------- AR marker walk-through mode
    // Player-driven: the main menu writes PlayerPrefs "CMVR_UseMarker" = 1 when the trainee
    // chose "START WITH AR MARKER". Everything below is only used in that mode.
[Header("AR Marker Mode (used when PlayerPrefs CMVR_UseMarker = 1)")]
    [Tooltip("Optional XR Reference Image Library containing an image named MineAnchorMarker. If empty, Resources/MineAnchorMarkerLibrary is tried, then arMarkerTexture.")]
    [SerializeField] private XRReferenceImageLibrary arMarkerLibrary;
    [Tooltip("Fallback: a readable (Read/Write enabled) texture of the printed marker. Used to build a runtime library when no arMarkerLibrary is assigned.")]
    [SerializeField] private Texture2D arMarkerTexture;
    [Tooltip("Must match the name of the image in the library / texture. This is what the trainee prints and puts on the floor.")]
    [SerializeField] private string arMarkerImageName = "MineAnchorMarker";
    [Tooltip("Physical width of the printed marker in metres. Must match the printed size, otherwise the room-scale tunnel is scaled wrong.")]
    [SerializeField, Range(0.05f, 1f)] private float arMarkerWidthMeters = 0.25f;
    [Tooltip("Uniform world scale applied to MineEnvironment when it is anchored to the marker. 1 = true room scale (walk the tunnel 1:1). Values other than 1 can trigger rigidbody scale warnings on the loose rocks.")]
    [SerializeField, Range(0.2f, 2f)] private float arMineScale = 1f;
    [Tooltip("Multiplies real-world horizontal walking distance in AR Marker mode (3 = 1 real meter moves 3 virtual meters).")]
    [SerializeField, Range(1f, 6f)] private float arWalkMultiplier = 3f;

    private Vector3 arWalkOriginLocalPos;
    private bool hasArWalkOrigin;

    // ---------------------------------------------------------------- Layout constants (metres)
    private const float DriftStartZ = -10f;
    private const float DriftEndZ = 34.5f;     // drift meets the cross-cut here
    private const float DriftHalfWidth = 2.5f;
    private const float RoofHeight = 3.4f;
    private const float WalkHalfWidth = 1.85f;
    private const float XcutZ = 37f;           // centre line of the T-junction cross-cut
    private const float XcutHalfDepth = 2.5f;
    private const float XcutMinX = -18f;
    private const float XcutMaxX = 17.5f;
    private const float SoundingGateZ = 4.3f;
    private const float SlabZ = 6.4f;
    private const float CaveTriggerZ = 15.5f;
    private const float CollapseZ = 12.2f;
    private const float StationZ = 27f;
    private const float ShaftX = 15.2f;
    private const float EyeHeight = 1.68f;

    // Floor space reserved for the coal conveyor on the right-hand side, and the walkway edge beside it.
    private const float ConveyorStartZ = 8f;
    private const float ConveyorEndZ = 24.5f;
    private const float ConveyorInnerX = 1.15f;
    private const float ConveyorOuterX = 2f;
    private const float ConveyorWalkMaxX = 0.85f;

    private const float GateRaisedY = 3.75f;
    private const float GateClosedY = 1.12f;

    private const int TotalDecisions = 4;
    private const float PointsPerCheck = 25f;

    // ---------------------------------------------------------------- Types
    private enum Phase { ShiftWalkIn, StrataFailure, ToxicGas, Wayfinding, Evacuation, Debrief }

    private static readonly string[] PhaseNames =
    {
        "PHASE 1  |  SHIFT WALK-IN",
        "PHASE 2  |  STRATA FAILURE",
        "PHASE 3  |  TOXIC GAS - BLACKOUT",
        "PHASE 4  |  ESCAPE WAYFINDING",
        "PHASE 5  |  SHAFT EVACUATION",
        "DEBRIEF"
    };

    private class Interactable
    {
        public string label;
        public string action;
        public Collider collider;
        public Material glowMat;
        public Color glowColor;
        public bool active = true;
        public float range = 4f;
        public System.Action onUse;
    }

    private class Competency
    {
        public string code;
        public string title;
        public bool done;
        public bool correct;
        public float points;
        public string note = "Not reached";
    }

    // ---------------------------------------------------------------- Runtime state
    private Phase phase = Phase.ShiftWalkIn;
    private float elapsed;
    private bool cinematicLock;
    private string outcomeReason = "";
    private bool survived;

    // Camera / player
    private Camera cam;
    private Light capLamp;
    private Vector3 basePos;
    private float yaw, pitch, bobPhase, shake, heightOffset;
    private float minZ = DriftStartZ + 1f, maxZ = SoundingGateZ;
    private Vector2 moveVec;

    // Input
    private UnityEngine.InputSystem.Gyroscope gyro;
    private int joyTouchId = -1, lookTouchId = -1;
    private Vector2 joyOrigin, joyCurrent, lookStart, lookLast;
    private float lookStartTime;
    private bool lookDragged;
    private bool mouseHeld, mouseDragged;
    private Vector2 mouseStart, mouseLast;
    private float mouseStartTime;
    private float lastBackPress = -10f;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    // Interactables
    private readonly Dictionary<Collider, Interactable> interactables = new Dictionary<Collider, Interactable>();
    private Interactable focused, slabIt, stationIt;

    // Competencies
    private Competency[] comps;

    // Hazard flags
    private bool soundingDone, caveInStarted, gasStarted, maskOn, cageEntered, gasArmed;
    private Button maskButton;
    private Coroutine capFailRoutine;
    private float maskNudgeTimer;
    private bool wayfindCommitted, leftWarned, resultsSynced;
    private float gasTimer, gasStartTime, maskDonFraction;
    private string syncStatus = "";

    // Scene references
    private Transform envRoot, staticRoot;
    private CoalConveyor conveyor;
    private readonly List<Light> roofLights = new List<Light>();
    private readonly List<Material> lampLensMats = new List<Material>();
    private Transform strataSlab;
    private GameObject soundingTape;
    private readonly List<Transform> rubble = new List<Transform>();
    private readonly List<Vector3> rubbleTargets = new List<Vector3>();
    private readonly List<Rigidbody> looseRocks = new List<Rigidbody>();
    private ParticleSystem dustBurst, gritFall, gasHaze, sparks, leftSmoke, slabDust;
    private readonly List<Light> beaconLights = new List<Light>();
    private readonly List<Material> beaconMats = new List<Material>();
    private Transform brattice;
    private Transform cage, cageGate;
    private Light stationLight, cageLight;

    // AR marker mode runtime state (all null/unused when not in marker mode).
    private const string UseMarkerPrefKey = "CMVR_UseMarker";
    private static readonly Vector3 ArStartLocal = new Vector3(0f, EyeHeight, -8f); // basePos expressed in mine-space (matches SetupCamera spawn)
    private bool arMarkerMode;      // true = started with marker, AR rig is being attempted
    private bool arRigBuilt;        // ARSession + TrackedPoseDriver live; never drive cam rotation/position directly
    private bool arAnchored;        // MineEnvironment successfully parented to the tracked marker
    private bool arScanSkipped;     // trainee tapped SKIP -> classic mode fallback
    private GameObject arRigRoot;   // "ARCameraRig" (XROrigin) - destroyed on fallback
    private GameObject arSessionGO; // "ARSession" - destroyed on fallback
    private ARSession arSession;
    private GameObject arScanOverlay; // transparent viewfinder overlay
    private RectTransform arScanSafeRT;
    private TextMeshProUGUI arScanStatus;
    private string lastARScanDiag;
    private XROrigin arOrigin;
    private ARTrackedImageManager arImageManager;
    private Transform arCameraOffset;
    private Camera arCamera;
    private Transform arAnchor;     // yaw-only upright parent representing the marker in the room
    private Vector3 arAnchorHomePos;
    private Quaternion arAnchorHomeRot = Quaternion.identity;
    private Vector3 arWorldDrift;   // accumulated slide applied to arAnchor (joystick fallback while anchored)
    private Color arSavedFogColor;
    private float arSavedFogDensity;
    private bool arSavedFog;
    private UnityEngine.Rendering.AmbientMode arSavedAmbientMode;
    private Color arSavedAmbient;
    private Color arSavedAmbientSky;
    private Color arSavedAmbientEquator;
    private Color arSavedAmbientGround;
    private bool arEnvSaved;        // fog/ambient snapshot taken before AR overrides them

    // Textures / materials / sprites
    private Texture2D texWood, texRust;
    private Material particleMat;
    private Sprite sprRound, sprRoundLine, sprCircle, sprRing, sprVignette, sprStripes, sprSoft;

    // Audio
    private AudioSource sfx, ambSrc, alarmSrc, breathSrc, winchSrc;
    private AudioClip clipVent, clipCreak, clipSnap, clipCaveIn, clipAlarm, clipBreathHeavy, clipRespirator,
                      clipChime, clipWinch, clipDrummy, clipClang, clipSpark, clipHiss, clipBeep, clipGood, clipBad, clipTick,
                      clipPass, clipLatch;

    // ---------------------------------------------------------------- UI palette
    // Unified "Mine Dispatch & Underground Telemetry" palette (shared with MainMenu, SmokeMaze, Blasting).
    private static readonly Color UIPanelBg = new Color(0.051f, 0.059f, 0.071f, 0.92f);    // #0D0F12 @ 92 %
    private static readonly Color UIPanelSolid = new Color(0.051f, 0.059f, 0.071f, 0.96f); // #0D0F12 @ 96 %
    private static readonly Color UILine = new Color(0.165f, 0.192f, 0.239f, 1f);          // #2A313D machined bevel
    private static readonly Color UIAmber = new Color(0.988f, 0.780f, 0.129f);             // #FCC721 safety amber
    private static readonly Color UIRed = new Color(0.922f, 0.302f, 0.294f);               // #EB4D4B hazard crimson
    private static readonly Color UIGreen = new Color(0.180f, 0.835f, 0.451f);             // #2ED573 verified / escape
    private static readonly Color UICyan = new Color(0.220f, 0.741f, 0.973f);              // #38BDF8 telemetry
    private static readonly Color UITextCol = new Color(0.90f, 0.93f, 0.96f);
    private static readonly Color UIMuted = new Color(0.58f, 0.63f, 0.70f);

    // PlayerPrefs keys shared with the Mine Dispatch Console / BackendSync.
    private const string TraineeIdPrefKey = "CMVR_TraineeId";
    private const string LastScenarioPrefKey = "CMVR_LastScenario";
    private const string ScenarioCode = "S01_ROOF_GAS_SMOKE";

    // Every runtime Texture2D / Sprite / Material / AudioClip, destroyed in OnDestroy().
    private readonly List<UnityEngine.Object> runtimeAssets = new List<UnityEngine.Object>();

    // Toasts raised while another toast is still on screen wait their turn instead of overwriting it.
    private struct PendingToast { public string text; public float seconds; public Color color; }
    private readonly Queue<PendingToast> toastQueue = new Queue<PendingToast>();

    // 0.96x press-down spring for every HUD button.
    private class PressFx { public RectTransform rt; public Selectable sel; public bool down; public float k = 1f, v; }
    private readonly List<PressFx> pressFx = new List<PressFx>();

    // Scenario 01 smoke-maze integration.
    private SmokeMazeController smokeMaze;
    private bool smokeMazeActive, smokeMazeCleared;

    // UI references
    private Canvas canvas;
    private CanvasScaler scaler;
    private RectTransform safeRoot;
    private Rect lastSafeArea;
    private Vector2Int lastScreen;
    private TextMeshProUGUI phaseText, timerText, objectiveText, toastText, hintText, focusLabel, actionLabel;
    private TextMeshProUGUI o2Text, ch4Text, coText, o2DetText, detStatusText;
    private Image vignette, alarmFlash, fadeImg, o2Fill, o2Frame, reticleRing, reticleDot, joyBase, joyKnob, detHeader;
    private Image hypoxiaDim;
    private TextMeshProUGUI o2Label;
    private RectTransform joyLayerRT;
    private RectTransform o2Group, joyBaseRT, joyKnobRT, reticleRT, toastRT;
    private Image toastBg;
    private Button actionButton;
    // Critical-action pulse: the WEAR MASK button and its soft halo breathe together so the
    // trainee's eye is pulled to the life-saving control while the screen is going dark.
    private Image maskHalo, maskBtnImg;
    private TextMeshProUGUI maskLabel;
    private Color maskBtnBase = new Color(0.1f, 0.62f, 0.32f, 0.97f);
    private float toastTimer, hintTimer = 16f;
    private Vector2 joyRestPos = new Vector2(230f, 230f);

    // Decision card
    private GameObject cardRoot, cardQuestionGroup, cardFeedbackGroup;
    private TextMeshProUGUI cardStep, cardTitle, cardBody, cardTimerText, optAText, optBText;
    private TextMeshProUGUI cardResultText, cardExplainText, cardRefText;
    private Image cardTimerFill, cardResultBanner;
    private Button optA, optB, cardContinue;
    private bool decisionOpen;
    private Coroutine decisionRoutine;

    // Debrief
    private GameObject debriefRoot;
    private TextMeshProUGUI dbStamp, dbOutcome, dbTime, dbDecisions, dbScore, dbO2, dbSync, dbMeta;
    private Image dbStampFrame, dbSyncLed;
    private RectTransform dbSyncPill;
    private bool lastSyncCloud;
    private readonly TextMeshProUGUI[] dbRowStatus = new TextMeshProUGUI[TotalDecisions];
    private readonly TextMeshProUGUI[] dbRowNote = new TextMeshProUGUI[TotalDecisions];
    private readonly Image[] dbRowChip = new Image[TotalDecisions];
    private bool debriefOpen;

    // =====================================================================================
    //  LIFECYCLE
    // =====================================================================================
    void CleanStraySceneObjects()
    {
        // Scene-root traversal (includes inactive objects) - no deprecated Find* API involved.
        List<MineSimulationManager> allManagers = new List<MineSimulationManager>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            allManagers.AddRange(root.GetComponentsInChildren<MineSimulationManager>(true));
        for (int i = 0; i < allManagers.Count; i++)
        {
            if (allManagers[i] != this)
            {
                Debug.LogWarning("[MineSimulationManager] Disabling duplicate manager on " + allManagers[i].gameObject.name);
                allManagers[i].enabled = false;
                allManagers[i].gameObject.SetActive(false);
            }
        }

        GameObject[] rootObjs = SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < rootObjs.Length; i++)
        {
            GameObject go = rootObjs[i];
            if (go == gameObject || go.name == "Main Camera" || go.name == "EventSystem" || go.name == "Directional Light" || go.name == "BackendManager")
                continue;

            string lower = go.name.ToLower();
            if (lower == "minemanager" || lower.StartsWith("cube") || lower.Contains("stray") || lower == "obstacle")
            {
                Debug.LogWarning("[MineSimulationManager] Disabling stray root scene object: " + go.name);
                go.SetActive(false);
            }
            else
            {
                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.ToLower().Contains("cube") && go.GetComponent<MineSimulationManager>() == null)
                {
                    Debug.LogWarning("[MineSimulationManager] Disabling stray root cube primitive: " + go.name);
                    go.SetActive(false);
                }
            }
        }
    }

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.targetFrameRate = 60;
        // The VRMode scene serialises showDebugPanel = 1, so the developer overlay would open
        // over the drill on every Play. Force the documented default here (scene files are
        // never modified by this script); F12 re-opens it from the UNITY_EDITOR OnGUI() panel.
        showDebugPanel = false;
        CleanStraySceneObjects();

        // AR marker mode is chosen in the main menu (PlayerPrefs). Default = classic mode.
        arMarkerMode = PlayerPrefs.GetInt(UseMarkerPrefKey, 0) == 1;

        // Active Trainee ID from the Mine Dispatch Console (shared with Scenario 02 and BackendSync).
        string fallbackId = string.IsNullOrEmpty(traineeId) ? "EMP-1042" : traineeId;
        traineeId = PlayerPrefs.GetString(TraineeIdPrefKey, fallbackId);
        if (string.IsNullOrEmpty(traineeId)) traineeId = fallbackId;
        smokeMaze = GetComponent<SmokeMazeController>();

        // Recorded session: reuse the id started by the dispatch menu, or start one if this
        // scene was launched directly (editor / dev build).
        BackendSync sessionRecorder = BackendSync.EnsureInstance();
        sessionRecorder.traineeId = traineeId;
        sessionRecorder.EnsureActiveSession(ScenarioCode, "VR", "Roof Fall, Toxic Gas & Smoke Maze",
                                             arMarkerMode ? "AR_MARKER" : "STANDARD");

        comps = new[]
        {
            new Competency { code = "C1", title = "Acoustic Strata Sounding" },
            new Competency { code = "C2", title = "Cave-In Retreat Reaction" },
            new Competency { code = "C3", title = "Self-Rescuer Deployment" },
            new Competency { code = "C4", title = "Escapeway Wayfinding" }
        };

        SetupCamera();
        EnsureEventSystem();
        GenerateTextures();
        GenerateSprites();
        SetupAudio();
        BuildMine();
        BuildHUD();
        BuildDecisionCard();
        BuildDebrief();

        SetPhase(Phase.ShiftWalkIn);
        SetObjective("Walk the intake drift. Stop at the barrier tape and SOUND THE ROOF before advancing.");

        if (arMarkerMode)
        {
            if (envRoot != null) envRoot.gameObject.SetActive(false);
            if (safeRoot != null) safeRoot.gameObject.SetActive(false);
            if (vignette != null) vignette.gameObject.SetActive(false);
            if (dustMotes != null) dustMotes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            BuildARScanOverlay();
            StartCoroutine(ARAnchorRoutine());
        }
        else
        {
            StartCoroutine(FadeFrom(Color.black, 1.6f));
            ShowToast("SHIFT START  -  INTAKE DRIFT 3", 3f);
        }
    }

    void OnDestroy()
    {
        if (smokeMaze != null) smokeMaze.StopSmokeEvacuation();
        smokeMazeActive = false;
        if (gyro != null && gyro.added && gyro.enabled) InputSystem.DisableDevice(gyro);
        UnsubscribeAR();

        // Memory hygiene: every procedurally generated mesh, texture, cubemap, sprite, material and PCM clip.
        // (Built-in primitive meshes from CreatePrimitive are shared engine resources and are left alone.)
        for (int i = 0; i < runtimeAssets.Count; i++)
            if (runtimeAssets[i] != null) Destroy(runtimeAssets[i]);
        runtimeAssets.Clear();
        particleMat = null;
    }

    T Track<T>(T asset) where T : UnityEngine.Object
    {
        if (asset != null) runtimeAssets.Add(asset);
        return asset;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        // While the trainee is still scanning for the marker the drill timer is paused.
        bool scanning = arMarkerMode && !arAnchored;
        if (phase != Phase.Debrief && !scanning) elapsed += dt;

        // Apply AR walk multiplier to arCameraOffset and sync basePos/yaw/pitch BEFORE
        // HandleInput, UpdateFocus, and UpdateTriggers run so raycasts & phase gates
        // always see the live multiplied pose.
        ApplyARWalkMultiplierAndSync();

        HandleBackButton();
        UpdateCanvasLayout();

        bool modal = decisionOpen || debriefOpen || cinematicLock;
        if (!modal) HandleInput(dt);
        else ReleaseInput();

        UpdateFocus(modal);
        UpdateTriggers();
        UpdateGas(dt, modal);
        UpdateEffects(dt);
        UpdateHUD(dt);
        ApplyCamera(dt);
    }

    // =====================================================================================
    //  CAMERA, ATMOSPHERE, EVENT SYSTEM
    // =====================================================================================
    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            cam = camObj.AddComponent<Camera>();
        }
        if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

        basePos = new Vector3(0f, EyeHeight, -8f);
        cam.transform.SetPositionAndRotation(basePos, Quaternion.identity);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.fieldOfView = 68f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.012f, 0.01f, 0.008f);

        // v6 atmosphere: warm coal-dust ExponentialSquared fog, tri-light ambient (warm roof glow,
        // darker floor) so normal-mapped rock reads in 3D, and a dim warm reflection environment
        // so the wet floor and steel catch lamp light instead of reflecting a bright default sky.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.026f, 0.021f);
        RenderSettings.fogDensity = 0.055f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.14f, 0.15f, 0.17f);
        RenderSettings.ambientEquatorColor = new Color(0.115f, 0.12f, 0.13f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.055f, 0.05f);
        CmvrCaveKit.ApplyUndergroundReflections(runtimeAssets, new Color(0.32f, 0.22f, 0.12f), new Color(0.02f, 0.018f, 0.016f), 0.55f);

        // Miner's cap lamp: dim working beam in Phase 1, 15 m emergency beam after the self-rescuer.
        GameObject lampObj = new GameObject("CapLamp");
        lampObj.transform.SetParent(cam.transform, false);
        lampObj.transform.localPosition = new Vector3(0f, 0.12f, 0.05f);
        capLamp = lampObj.AddComponent<Light>();
        capLamp.type = LightType.Spot;
        capLamp.range = 8f;
        capLamp.spotAngle = 52f;
        capLamp.innerSpotAngle = 22f;
        capLamp.intensity = 0.9f;
        capLamp.color = CapLampLed;   // 5500 K cool-white LED (bulkhead lamps are 2700 K tungsten)
        capLamp.shadows = LightShadows.None;
        capLampRot = cam.transform.rotation;
        capLampRotInit = true;

        gyro = UnityEngine.InputSystem.Gyroscope.current;
        if (useGyro && gyro != null) InputSystem.EnableDevice(gyro);
    }

    void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }

    // =====================================================================================
    //  AR MARKER MODE  (AR Foundation 6 + ARCore image tracking, everything built at runtime)
    // =====================================================================================
    // Clear camera viewfinder overlay: top diagnostic banner + transparent corner-bracket
    // reticle + bottom START WITHOUT MARKER button. No full-screen scrim or center card.
    void BuildARScanOverlay()
    {
        if (canvas == null) return; // BuildHUD must have run first
        RectTransform rt = UIRect("ARScanOverlay", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(rt);
        arScanOverlay = rt.gameObject;

        arScanSafeRT = UIRect("ARScanSafeArea", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        ApplyARScanSafeArea();

        // Top compact diagnostic banner
        RectTransform banner = UIPanel("ScanBanner", arScanSafeRT, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(940f, 152f), UIPanelBg, false);
        Accent(banner, UIAmber, 6f);

        string targetLabel = string.IsNullOrEmpty(arMarkerImageName) ? "MineAnchorMarker" : arMarkerImageName;
        UIText("ScanTitle", banner, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -14f), new Vector2(880f, 40f),
               "SCAN FLOOR MARKER: " + targetLabel, 29f, UIAmber, TextAlignmentOptions.Left, FontStyles.Bold);

        arScanStatus = UIText("ScanStatus", banner, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -60f), new Vector2(880f, 38f),
                              "AR: Initializing...", 22f, UITextCol, TextAlignmentOptions.Left, FontStyles.Bold);

        UIText("ScanHint", banner, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -104f), new Vector2(880f, 32f),
               "Place printed " + arMarkerWidthMeters.ToString("0.00") + " m marker flat on the floor and frame it below",
               19f, UIMuted, TextAlignmentOptions.Left);

        // Center transparent corner-bracket viewfinder reticle (non-blocking)
        RectTransform reticle = UIRect("ARViewfinder", arScanSafeRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440f, 440f));
        Color bracketCol = new Color(UIAmber.r, UIAmber.g, UIAmber.b, 0.92f);
        AddViewfinderBracket(reticle, new Vector2(0f, 1f), 1f, -1f, bracketCol);   // top-left
        AddViewfinderBracket(reticle, new Vector2(1f, 1f), -1f, -1f, bracketCol);  // top-right
        AddViewfinderBracket(reticle, new Vector2(0f, 0f), 1f, 1f, bracketCol);    // bottom-left
        AddViewfinderBracket(reticle, new Vector2(1f, 0f), -1f, 1f, bracketCol);   // bottom-right

        RectTransform capPill = UIPanel("FrameHintPill", arScanSafeRT, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -262f), new Vector2(460f, 48f), UIPanelBg, false);
        UIText("FrameHintText", capPill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(430f, 38f),
               "ALIGN MARKER INSIDE FRAME", 20f, UIAmber, TextAlignmentOptions.Center, FontStyles.Bold);

        // Bottom compact fallback button (>= 110 px tall)
        Button skip = UIButton("SkipButton", arScanSafeRT, new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(560f, 114f),
                               "START WITHOUT MARKER", new Color(0.40f, 0.14f, 0.14f, 0.94f), 26f, out _);
        skip.onClick.AddListener(SkipARMarker);
    }

    void AddViewfinderBracket(Transform parent, Vector2 corner, float sx, float sy, Color color)
    {
        const float len = 76f;
        const float thick = 8f;
        RectTransform h = UIRect("BracketH", parent, corner, corner, new Vector2(sx * (len * 0.5f), sy * (thick * 0.5f)), new Vector2(len, thick));
        UIImage(h, null, color, false);
        RectTransform v = UIRect("BracketV", parent, corner, corner, new Vector2(sx * (thick * 0.5f), sy * (len * 0.5f)), new Vector2(thick, len));
        UIImage(v, null, color, false);
    }

    void ApplyARScanSafeArea()
    {
        if (arScanSafeRT == null) return;
        Rect sa = Screen.safeArea;
        int w = Screen.width, h = Screen.height;
        if (w <= 0 || h <= 0) { Stretch(arScanSafeRT); return; }
        arScanSafeRT.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h);
        arScanSafeRT.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
        arScanSafeRT.offsetMin = Vector2.zero;
        arScanSafeRT.offsetMax = Vector2.zero;
    }

    void SetARScanStatus(string msg)
    {
        lastARScanDiag = msg;
        if (arScanStatus != null) arScanStatus.text = msg;
    }

    void UpdateARScanDiagnostics()
    {
        if (arScanStatus == null) return;
        int libCount = (arImageManager != null && arImageManager.referenceLibrary != null)
            ? arImageManager.referenceLibrary.count
            : 0;
        string targetName = string.IsNullOrEmpty(arMarkerImageName) ? "MineAnchorMarker" : arMarkerImageName;
        string targetState = "Searching";

        if (arImageManager != null)
        {
            foreach (ARTrackedImage img in arImageManager.trackables)
            {
                if (IsMarkerImage(img))
                {
                    targetState = img.trackingState.ToString();
                    break;
                }
            }
        }

        string diag = "AR: " + ARSession.state + " | Lib: " + libCount + " | Target: " + targetName + " (" + targetState + ")";
        if (diag != lastARScanDiag) SetARScanStatus(diag);
    }

    // Trainee gave up on the marker (or tapped SKIP): restore everything and run classic mode.
    void SkipARMarker()
    {
        if (arAnchored || arScanSkipped) return;
        arScanSkipped = true;
        FallbackToNoMarker("Marker skipped by the trainee.");
    }

    // Checks camera permission, AR support + Ready state, builds the AR rig, and polls/listens
    // for the first locked MineAnchorMarker detection before anchoring MineEnvironment.
    IEnumerator ARAnchorRoutine()
    {
        SetARScanStatus("Checking camera permission...");
        yield return null; // let the viewfinder render one frame before permission / AR checks
        if (arScanSkipped) yield break;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
        {
            SetARScanStatus("Requesting Android camera permission...");
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
            float permWait = 0f;
            bool lostFocus = false;
            float focusReturnTimer = -1f;
            while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera) && !arScanSkipped && permWait < 20f)
            {
                if (!Application.isFocused)
                {
                    lostFocus = true;
                    focusReturnTimer = -1f;
                }
                else if (lostFocus)
                {
                    if (focusReturnTimer < 0f) focusReturnTimer = 0f;
                    focusReturnTimer += Time.unscaledDeltaTime;
                    if (focusReturnTimer >= 0.35f) break; // user closed system permission dialog without granting
                }
                permWait += Time.unscaledDeltaTime;
                yield return null;
            }
            if (arScanSkipped) yield break;
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                FallbackToNoMarker("Camera permission denied.");
                yield break;
            }
        }
#endif

        SetARScanStatus("Checking AR support...");
        yield return ARSession.CheckAvailability();
        if (arScanSkipped) yield break;

        if (ARSession.state == ARSessionState.Unsupported)
        {
            FallbackToNoMarker("AR is not supported on this device/editor.");
            yield break;
        }

        if (ARSession.state == ARSessionState.NeedsInstall)
        {
            SetARScanStatus("Installing AR support...");
            yield return ARSession.Install();
            if (arScanSkipped) yield break;
        }

        if (ARSession.state == ARSessionState.Unsupported || ARSession.state == ARSessionState.NeedsInstall)
        {
            FallbackToNoMarker("AR support unavailable on this device.");
            yield break;
        }

        float readyWait = 0f;
        while (ARSession.state < ARSessionState.Ready && !arScanSkipped && readyWait < 5f)
        {
            readyWait += Time.unscaledDeltaTime;
            yield return null;
        }
        if (arScanSkipped) yield break;
        if (ARSession.state < ARSessionState.Ready)
        {
            FallbackToNoMarker("ARSession did not become ready.");
            yield break;
        }

        if (!TryBuildARRig())
        {
            // TryBuildARRig already called FallbackToNoMarker with a reason.
            yield break;
        }

        // Poll trackables as a safety net alongside trackablesChanged and update live diagnostics.
        UpdateARScanDiagnostics();
        float scan = 0f;
        while (!arAnchored && !arScanSkipped && scan < 60f)
        {
            if (arImageManager != null && arImageManager.enabled)
            {
                foreach (ARTrackedImage img in arImageManager.trackables)
                {
                    TryAnchorMine(img);
                    if (arAnchored) break;
                }
            }
            if (arAnchored || arScanSkipped) break;

            UpdateARScanDiagnostics();
            scan += Time.deltaTime;
            yield return null;
        }

        if (!arAnchored && !arScanSkipped)
            FallbackToNoMarker("Marker not found within 60 s.");
    }

    // Creates ARSession + ARInputManager + XROrigin + TrackedPoseDriver + ARCameraManager/
    // ARCameraBackground + ARTrackedImageManager (on arRigRoot) entirely from code.
    bool TryBuildARRig()
    {
        if (arRigBuilt) return true;

        try
        {
            // --- ARSession + ARInputManager -------------------------------------------------
            arSessionGO = new GameObject("ARSession");
            arSession = arSessionGO.AddComponent<ARSession>();
            arSessionGO.AddComponent<ARInputManager>();

            // --- XROrigin + camera + ARTrackedImageManager on arRigRoot ---------------------
            // Build the whole rig on an INACTIVE GameObject so XROrigin.Awake() and
            // ARTrackedImageManager.OnEnable() only run after camera + library are wired.
            // Attaching ARTrackedImageManager directly on arRigRoot avoids spawning a duplicate
            // XROrigin (since ARTrackedImageManager has [RequireComponent(typeof(XROrigin))]).
            arRigRoot = new GameObject("ARCameraRig");
            arRigRoot.SetActive(false);

            GameObject camOffset = new GameObject("ARCameraOffset");
            camOffset.transform.SetParent(arRigRoot.transform, false);
            arCameraOffset = camOffset.transform;

            arOrigin = arRigRoot.AddComponent<XROrigin>();
            arOrigin.Camera = cam;                      // the scene's Main Camera
            arOrigin.Origin = arRigRoot;                // GameObject, not Transform
            arOrigin.CameraFloorOffsetObject = camOffset;

            // Keep the existing Main Camera (URP + AudioListener + cap lamp live on it);
            // move it under the offset and reset its local pose (TrackedPoseDriver will drive it).
            arCamera = cam;
            arCamera.transform.SetParent(camOffset.transform, false);
            arCamera.transform.localPosition = Vector3.zero;
            arCamera.transform.localRotation = Quaternion.identity;
            arCamera.transform.localScale = Vector3.one;

            // Input System TrackedPoseDriver drives the camera from <HandheldARInputDevice>...
            TrackedPoseDriver poseDriver = arCamera.gameObject.GetComponent<TrackedPoseDriver>();
            if (poseDriver == null) poseDriver = arCamera.gameObject.AddComponent<TrackedPoseDriver>();
            poseDriver.positionInput = new InputActionProperty(new InputAction(binding: "<HandheldARInputDevice>/devicePosition"));
            poseDriver.rotationInput = new InputActionProperty(new InputAction(binding: "<HandheldARInputDevice>/deviceRotation"));
            poseDriver.updateType = UnityEngine.InputSystem.XR.TrackedPoseDriver.UpdateType.Update;

            // AR camera feed (needs the URP ARBackgroundRendererFeature to actually draw).
            if (arCamera.gameObject.GetComponent<ARCameraManager>() == null)
                arCamera.gameObject.AddComponent<ARCameraManager>();
            if (arCamera.gameObject.GetComponent<ARCameraBackground>() == null)
                arCamera.gameObject.AddComponent<ARCameraBackground>();

            arCamera.clearFlags = CameraClearFlags.SolidColor;
            arCamera.backgroundColor = Color.black;
            arCamera.nearClipPlane = 0.03f; // closer clip so nearby tunnel geometry isn't cut

            // Attach ARTrackedImageManager directly onto arRigRoot (same GameObject as arOrigin).
            arImageManager = arRigRoot.AddComponent<ARTrackedImageManager>();
            IReferenceImageLibrary markerLib = SetupMarkerLibrary();
            if (markerLib == null)
            {
                FallbackToNoMarker("No marker library or texture configured.");
                return false;
            }
            arImageManager.referenceLibrary = markerLib;
            arImageManager.requestedMaxNumberOfMovingImages = 1;
            arImageManager.trackedImagePrefab = null; // we react via trackablesChanged, not a prefab

            // Everything is wired: activate the rig (XROrigin.Awake & ARTrackedImageManager.OnEnable run now).
            arRigRoot.SetActive(true);

            SubscribeAR();

            arRigBuilt = true;
            UpdateARScanDiagnostics();
            Debug.Log("[MineSimulationManager] AR rig built on single XROrigin. Waiting for marker '" + arMarkerImageName + "'.");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[MineSimulationManager] TryBuildARRig failed: " + e.Message);
            FallbackToNoMarker("AR rig build failed: " + e.Message);
            return false;
        }
    }

    // Returns the reference library to use: Inspector-assigned XRReferenceImageLibrary or
    // Resources/MineAnchorMarkerLibrary assigned directly before enabling arRigRoot; otherwise
    // creates a MutableRuntimeReferenceImageLibrary from arMarkerTexture once ARSession >= Ready.
    IReferenceImageLibrary SetupMarkerLibrary()
    {
        try
        {
            if (arMarkerLibrary != null)
                return arMarkerLibrary;

            XRReferenceImageLibrary fromResources = Resources.Load<XRReferenceImageLibrary>("MineAnchorMarkerLibrary");
            if (fromResources != null)
                return fromResources;

            if (arMarkerTexture != null)
            {
                if (ARSession.state < ARSessionState.Ready)
                {
                    Debug.LogWarning("[MineSimulationManager] ARSession not Ready yet; cannot add marker texture at runtime.");
                    return null;
                }
                RuntimeReferenceImageLibrary runtimeLib = arImageManager.CreateRuntimeLibrary();
                // ScheduleAddImageWithValidationJob is an extension on MutableRuntimeReferenceImageLibrary
                // (ARCore's ARCoreImageDatabase is mutable); guard the cast for other providers.
                if (runtimeLib is MutableRuntimeReferenceImageLibrary mutableLib)
                {
                    string imgName = string.IsNullOrEmpty(arMarkerImageName) ? "MineAnchorMarker" : arMarkerImageName;
                    mutableLib.ScheduleAddImageWithValidationJob(arMarkerTexture, imgName, arMarkerWidthMeters);
                    return runtimeLib;
                }
                Debug.LogWarning("[MineSimulationManager] Runtime image library is not mutable on this provider.");
                return null;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[MineSimulationManager] SetupMarkerLibrary failed: " + e.Message);
        }
        return null;
    }

    void SubscribeAR()
    {
        if (arImageManager == null) return;
        arImageManager.trackablesChanged.AddListener(OnARTrackablesChanged);
    }

    void UnsubscribeAR()
    {
        if (arImageManager == null) return;
        arImageManager.trackablesChanged.RemoveListener(OnARTrackablesChanged);
    }

    void OnARTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        for (int i = 0; i < args.added.Count; i++) TryAnchorMine(args.added[i]);
        for (int i = 0; i < args.updated.Count; i++) TryAnchorMine(args.updated[i]);
    }

    bool IsMarkerImage(ARTrackedImage img)
    {
        if (img == null || string.IsNullOrEmpty(arMarkerImageName)) return false;
        string n = img.referenceImage.name;
        if (string.IsNullOrEmpty(n)) return false;
        return string.Equals(n.Trim(), arMarkerImageName.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    void TryAnchorMine(ARTrackedImage img)
    {
        if (arAnchored || img == null) return;
        if (!IsMarkerImage(img)) return;
        if (img.trackingState != TrackingState.Tracking) return; // ignore None / unlocalized Limited poses
        AnchorMineToMarker(img);
    }

    // Parents MineEnvironment to a yaw-only upright anchor at the marker so the tunnel lies
    // flat on the floor. The mine's floor at the entrance (ArStartLocal with y = 0) is placed
    // exactly at the marker, so the trainee's eye height automatically maps to the miner's
    // eye height and they physically walk into the tunnel. Yaw is taken from the marker image
    // (projected to the horizontal plane) so the printed marker decides which way the drift runs.
    void AnchorMineToMarker(ARTrackedImage img)
    {
        if (arAnchored || envRoot == null || img == null) return;

        // Snapshot fog/ambient once so we can restore on fallback.
        if (!arEnvSaved)
        {
            arSavedFog = RenderSettings.fog;
            arSavedFogColor = RenderSettings.fogColor;
            arSavedFogDensity = RenderSettings.fogDensity;
            arSavedAmbientMode = RenderSettings.ambientMode;
            arSavedAmbient = RenderSettings.ambientLight;
            arSavedAmbientSky = RenderSettings.ambientSkyColor;
            arSavedAmbientEquator = RenderSettings.ambientEquatorColor;
            arSavedAmbientGround = RenderSettings.ambientGroundColor;
            arEnvSaved = true;
        }

        // Upright anchor oriented straight ahead of the trainee's horizontal camera heading
        // (falling back to the marker's horizontal forward, then Vector3.forward).
        Vector3 markerPos = img.transform.position;
        Vector3 anchorFwd = Vector3.zero;
        if (arCamera != null)
        {
            anchorFwd = arCamera.transform.forward;
            anchorFwd.y = 0f;
        }
        if (anchorFwd.sqrMagnitude < 1e-4f)
        {
            anchorFwd = img.transform.forward;
            anchorFwd.y = 0f;
        }
        if (anchorFwd.sqrMagnitude < 1e-4f) anchorFwd = Vector3.forward;
        anchorFwd.Normalize();
        Quaternion yawRot = Quaternion.LookRotation(anchorFwd, Vector3.up);

        // Align the anchor horizontally with the camera at lock-on (keeping floor Y from the
        // marker) so basePos starts cleanly at ArStartLocal (-8 m) facing down the drift.
        Vector3 anchorPos = arCamera != null
            ? new Vector3(arCamera.transform.position.x, markerPos.y, arCamera.transform.position.z)
            : markerPos;

        GameObject anchorGO = new GameObject("ARMarkerAnchor");
        arAnchor = anchorGO.transform;
        arAnchor.SetPositionAndRotation(anchorPos, yawRot);
        arAnchorHomePos = anchorPos;
        arAnchorHomeRot = yawRot;
        arWorldDrift = Vector3.zero;

        // Anchor the mine's floor entrance (ArStartLocal flattened to y = 0) at the anchor so
        // the tunnel floor sits on the real floor and the trainee's eyes land at eye height.
        Vector3 floorStart = new Vector3(0f, 0f, ArStartLocal.z);
        envRoot.SetParent(arAnchor, false);
        envRoot.localPosition = -(floorStart * arMineScale);
        envRoot.localRotation = Quaternion.identity;
        envRoot.localScale = Vector3.one * arMineScale;
        envRoot.gameObject.SetActive(true);

        arAnchored = true;

        // Freeze the anchor against marker jitter once locked.
        if (arImageManager != null) arImageManager.enabled = false;

        // Preserve v6 Trilight sky/equator/ground lighting + ExponentialSquared fog.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.026f, 0.021f);
        RenderSettings.fogDensity = 0.055f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.14f, 0.15f, 0.17f);
        RenderSettings.ambientEquatorColor = new Color(0.115f, 0.12f, 0.13f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.055f, 0.05f);

        if (arScanOverlay != null) arScanOverlay.SetActive(false);
        if (safeRoot != null) safeRoot.gameObject.SetActive(true);
        if (vignette != null) vignette.gameObject.SetActive(true);
        if (dustMotes != null) dustMotes.Play(true);

        // Seed basePos from the live camera pose so triggers/focus start in the right spot.
        // (The camera itself is NOT teleported - the TrackedPoseDriver owns its pose; the
        // trainee simply walks from wherever they are into the anchored tunnel.)
        if (arCamera != null)
        {
            if (arCameraOffset != null) arCameraOffset.localPosition = Vector3.zero;
            // Latch the walk-multiplier origin on the exact pose used to seed basePos, so the
            // first multiplied frame has a delta of 0 and cannot snap the view.
            arWalkOriginLocalPos = arCamera.transform.localPosition;
            hasArWalkOrigin = true;
            basePos = WorldToMine(arCamera.transform.position);
        }
        yaw = Mathf.Atan2(anchorFwd.x, anchorFwd.z) * Mathf.Rad2Deg;

        Play(clipPass, 0.9f);
        Buzz(Haptic.Confirm);
        ShowToast("MINE ANCHORED TO MARKER", 3f, UIGreen);
        Debug.Log("[MineSimulationManager] Mine anchored to marker at " + markerPos + " (scale " + arMineScale + ").");
    }

    // Applies (arWalkMultiplier - 1f) horizontal walk amplification to arCameraOffset so
    // TrackedPoseDriver keeps owning arCamera.transform.localPosition cleanly without fighting.
    void ApplyARWalkMultiplierAndSync()
    {
        if (!arRigBuilt || !arAnchored || arCamera == null || arCameraOffset == null) return;

        if (cageEntered || phase == Phase.Evacuation || phase == Phase.Debrief)
        {
            UpdateARTracking();
            return;
        }

        Vector3 rawLocal = arCamera.transform.localPosition;
        if (!hasArWalkOrigin)
        {
            if (rawLocal.sqrMagnitude < 0.0001f)
            {
                UpdateARTracking();
                return;
            }
            arWalkOriginLocalPos = rawLocal;
            hasArWalkOrigin = true;
        }

        Vector3 physicalDelta = rawLocal - arWalkOriginLocalPos;
        arCameraOffset.localPosition = new Vector3(
            physicalDelta.x * (arWalkMultiplier - 1f),
            0f,
            physicalDelta.z * (arWalkMultiplier - 1f));

        UpdateARTracking();
    }

    // Per-frame: keep basePos in sync with the AR camera pose (in mine-space) while anchored.
    void UpdateARTracking()
    {
        if (!arAnchored || arCamera == null || envRoot == null) return;

        // While the cage/evacuation cinematics drive basePos, apply cage heightOffset to
        // arCameraOffset.localPosition.y so the trainee physically rises up the shaft too.
        if (cageEntered || phase == Phase.Evacuation || phase == Phase.Debrief)
        {
            if (arCameraOffset != null && (cageEntered || phase == Phase.Evacuation))
            {
                Vector3 lp = arCameraOffset.localPosition;
                lp.y = heightOffset * arMineScale;
                arCameraOffset.localPosition = lp;
            }
            return;
        }

        // Joystick fallback slides the anchored world smoothly without snapping back.
        if (arWorldDrift.sqrMagnitude > 1e-8f && arAnchor != null)
        {
            arAnchor.position += arWorldDrift;
            arWorldDrift = Vector3.zero;
        }

        // basePos = mine-space position of the camera.
        basePos = WorldToMine(arCamera.transform.position);

        // Yaw/pitch follow the physical camera heading so look-based logic stays correct.
        Vector3 fwd = arCamera.transform.forward;
        if (fwd.sqrMagnitude > 1e-6f)
        {
            yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, 0.35f);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg, -45f, 45f), 0.35f);
        }
    }

    // ---- coordinate helpers (mine-space <-> world) ---------------------------------------
    Vector3 MineToWorld(Vector3 minePos)
    {
        if (!arAnchored || envRoot == null) return minePos;
        return envRoot.TransformPoint(minePos);
    }

    Quaternion MineToWorldRot(Quaternion mineRot)
    {
        if (!arAnchored || envRoot == null) return mineRot;
        return envRoot.rotation * mineRot;
    }

    Vector3 WorldToMine(Vector3 worldPos)
    {
        if (!arAnchored || envRoot == null) return worldPos;
        return envRoot.InverseTransformPoint(worldPos);
    }

    // Move a transform that was positioned in mine-space (as a child of envRoot) into world
    // space at the equivalent mine-space point. Safe no-op in classic mode.
    void Place(Transform t, Vector3 minePos)
    {
        if (t == null) return;
        t.position = MineToWorld(minePos);
    }

    // Move a logical "base position" (the player's mine-space position) - used by cinematics
    // that write basePos directly. In classic mode this is a plain assignment.
    void SetARLogicalPosition(Vector3 minePos)
    {
        basePos = minePos;
    }

    // Torn down on fallback: destroy the AR rig, restore environment, reset envRoot.
    void FallbackToNoMarker(string reason)
    {
        Debug.LogWarning("[MineSimulationManager] Falling back to classic mode: " + reason);
        TeardownARRig();

        if (arEnvSaved)
        {
            RenderSettings.fog = arSavedFog;
            RenderSettings.fogColor = arSavedFogColor;
            RenderSettings.fogDensity = arSavedFogDensity;
            RenderSettings.ambientMode = arSavedAmbientMode;
            RenderSettings.ambientLight = arSavedAmbient;
            RenderSettings.ambientSkyColor = arSavedAmbientSky;
            RenderSettings.ambientEquatorColor = arSavedAmbientEquator;
            RenderSettings.ambientGroundColor = arSavedAmbientGround;
            arEnvSaved = false;
        }

        // Reset mine-space placement and re-enable classic world/HUD.
        arAnchored = false;
        if (envRoot != null)
        {
            envRoot.SetParent(null, false);
            envRoot.localPosition = Vector3.zero;
            envRoot.localRotation = Quaternion.identity;
            envRoot.localScale = Vector3.one;
            envRoot.gameObject.SetActive(true);
        }

        // Restore camera to classic mode: solid dark clear, no AR feed.
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.01f, 0.008f);
            cam.nearClipPlane = 0.05f;
        }

        if (arScanOverlay != null) arScanOverlay.SetActive(false);
        if (safeRoot != null) safeRoot.gameObject.SetActive(true);
        if (vignette != null) vignette.gameObject.SetActive(true);
        if (dustMotes != null) dustMotes.Play(true);

        arRigBuilt = false;
        arMarkerMode = false; // fully back to classic mode

        ShowToast("AR marker unavailable - running classic drill. " + reason, 4f, UIAmber);
    }

    void TeardownARRig()
    {
        UnsubscribeAR();
        arImageManager = null;
        arOrigin = null;
        arCameraOffset = null;
        arCamera = null;
        // The multiplier must re-latch against the raw pose if a rig is ever rebuilt,
        // otherwise the stale origin from the previous rig would offset the whole tunnel.
        hasArWalkOrigin = false;

        // Reparent the camera back to wherever it was (usually scene root) and restore identity.
        if (cam != null)
        {
            cam.transform.SetParent(null, false);
            cam.transform.localPosition = new Vector3(0f, EyeHeight, -8f);
            cam.transform.localRotation = Quaternion.identity;
            cam.transform.localScale = Vector3.one;
            // Remove AR-only components.
            ARCameraManager mgr = cam.GetComponent<ARCameraManager>();
            if (mgr != null) Destroy(mgr);
            ARCameraBackground bg = cam.GetComponent<ARCameraBackground>();
            if (bg != null) Destroy(bg);
            TrackedPoseDriver tpd = cam.GetComponent<TrackedPoseDriver>();
            if (tpd != null) Destroy(tpd);
        }

        if (arAnchor != null) Destroy(arAnchor.gameObject);
        arAnchor = null;

        if (arRigRoot != null) Destroy(arRigRoot);
        arRigRoot = null;
        if (arSessionGO != null) Destroy(arSessionGO);
        arSessionGO = null;
        arSession = null;
    }

    // =====================================================================================
    //  PROCEDURAL TEXTURES (procedural materials and imported geology)
    // =====================================================================================
    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    // v6: PBR surface library (albedo + normal + metallic/smoothness) from CmvrCaveKit. texWood /
    // texRust stay valid for props that only pass an albedo; Lit() adds the matching maps.
    void GenerateTextures()
    {
        lib = CmvrCaveKit.BuildLibrary(runtimeAssets);
        texWood = lib.timber.albedo;
        texRust = lib.rust.albedo;
    }

    // =====================================================================================
    //  PROCEDURAL UI SPRITES (anti-aliased SDF shapes)
    // =====================================================================================
    Sprite MakeSprite(int size, System.Func<float, float, float> alpha, int border = 0, bool repeat = false)
    {
        Texture2D t = Track(new Texture2D(size, size, TextureFormat.RGBA32, false));
        t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)));
        t.SetPixels(px);
        t.Apply(false, true);
        return Track(Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                             SpriteMeshType.FullRect, new Vector4(border, border, border, border)));
    }

    static float RoundRectSdf(float x, float y, float size, float radius)
    {
        float h = size * 0.5f;
        float qx = Mathf.Abs(x - h) - (h - radius);
        float qy = Mathf.Abs(y - h) - (h - radius);
        float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
        return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    void GenerateSprites()
    {
        const int S = 64;
        const float R = 16f;
        sprRound = MakeSprite(S, (x, y) => 0.5f - RoundRectSdf(x, y, S, R), 20);
        sprRoundLine = MakeSprite(S, (x, y) =>
        {
            float d = RoundRectSdf(x, y, S, R);
            return Mathf.Min(0.5f - d, 0.5f + d + 2.5f);
        }, 20);
        sprCircle = MakeSprite(128, (x, y) => 64f - new Vector2(x - 64f, y - 64f).magnitude);
        sprRing = MakeSprite(128, (x, y) =>
        {
            float d = new Vector2(x - 64f, y - 64f).magnitude;
            return Mathf.Min(63f - d, d - 55f);
        });
        sprSoft = MakeSprite(64, (x, y) =>
        {
            float r = new Vector2(x - 32f, y - 32f).magnitude / 32f;
            return Mathf.Pow(Mathf.Clamp01(1f - r), 2f);
        });
        sprVignette = MakeSprite(256, (x, y) =>
        {
            float r = new Vector2((x - 128f) / 128f, (y - 128f) / 128f).magnitude;
            return Mathf.Pow(Mathf.SmoothStep(0.35f, 1.25f, r), 1.2f);
        });
        sprStripes = MakeSprite(32, (x, y) => ((Mathf.FloorToInt((x + y) / 16f) & 1) == 0) ? 1f : 0f, 0, true);
    }

    // =====================================================================================
    //  MATERIALS & PRIMITIVE HELPERS
    // =====================================================================================
    static Shader FindShader(params string[] names)
    {
        foreach (string n in names)
        {
            Shader s = Shader.Find(n);
            if (s != null) return s;
        }
        return null;
    }

    Material Lit(Color color, Texture2D tex = null, float tiling = 1f, float smooth = 0.15f, float metal = 0f)
    {
        Shader s = FindShader("Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard", "Sprites/Default");
        Material m = Track(new Material(s));
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (tex != null)
        {
            m.mainTexture = tex;
            m.mainTextureScale = Vector2.one * tiling;
            if (m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one * tiling);
            }
            // Library textures carry a normal map and a metallic/smoothness map: use them.
            CmvrCaveKit.Surface surf;
            if (lib != null && lib.byAlbedo.TryGetValue(tex, out surf))
            {
                if (m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", surf.normal);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.4f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (m.HasProperty("_MetallicGlossMap"))
                {
                    m.SetTexture("_MetallicGlossMap", surf.mask);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
        }
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        return m;
    }

    // Unlit = self-illuminated look (LED lenses, reflective signs) without relying on
    // emission keywords that can be stripped from mobile builds.
    Material Glow(Color color)
    {
        Shader s = FindShader("Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default");
        Material m = Track(new Material(s));
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        return m;
    }

    static void SetMatColor(Material m, Color c)
    {
        if (m == null) return;
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat,
                    Quaternion? rot = null, bool keepCollider = false)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = rot ?? Quaternion.identity;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (!keepCollider) Destroy(go.GetComponent<Collider>());
        return go;
    }

    GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null, bool keepCollider = false)
        => Prim(PrimitiveType.Cube, name, parent, pos, scale, mat, rot, keepCollider);

    // Cylinder laid between two points (cables, pipes, rope, rails).
    GameObject Rod(string name, Transform parent, Vector3 a, Vector3 b, float diameter, Material mat)
    {
        Vector3 d = b - a;
        return Prim(PrimitiveType.Cylinder, name, parent, (a + b) * 0.5f,
                    new Vector3(diameter, d.magnitude * 0.5f, diameter), mat,
                    Quaternion.FromToRotation(Vector3.up, d.normalized));
    }

    Light PointLight(string name, Transform parent, Vector3 pos, Color color, float range, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = range;
        l.intensity = intensity;
        l.color = color;
        l.shadows = LightShadows.None;
        return l;
    }

    // World-space signboard: backing board + TextMeshPro face.
    GameObject Sign(string name, Transform parent, Vector3 pos, Quaternion rot, Vector2 size, Color board, Color textColor,
                    string text, float fontSize, bool glow = false, Color? border = null)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(pos, rot);

        Material boardMat = glow ? Glow(board) : Lit(board, null, 1f, 0.35f);
        GameObject b = Box(name + "_Board", root.transform, pos, new Vector3(size.x, size.y, 0.03f), boardMat, rot);
        if (border.HasValue)
        {
            Material bm = Glow(border.Value);
            float t = 0.035f;
            Vector3 f = rot * Vector3.back * 0.018f;
            Box("Edge_T", root.transform, pos + rot * new Vector3(0f, size.y * 0.5f - t * 0.5f, 0f) + f, new Vector3(size.x, t, 0.005f), bm, rot);
            Box("Edge_B", root.transform, pos + rot * new Vector3(0f, -size.y * 0.5f + t * 0.5f, 0f) + f, new Vector3(size.x, t, 0.005f), bm, rot);
            Box("Edge_L", root.transform, pos + rot * new Vector3(-size.x * 0.5f + t * 0.5f, 0f, 0f) + f, new Vector3(t, size.y, 0.005f), bm, rot);
            Box("Edge_R", root.transform, pos + rot * new Vector3(size.x * 0.5f - t * 0.5f, 0f, 0f) + f, new Vector3(t, size.y, 0.005f), bm, rot);
        }

        GameObject label = new GameObject(name + "_Text", typeof(RectTransform));
        label.transform.SetParent(root.transform, false);
        label.transform.localPosition = new Vector3(0f, 0f, -0.025f);
        TextMeshPro tmp = label.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = textColor;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        ((RectTransform)label.transform).sizeDelta = size * 0.92f;
        return root;
    }

    // =====================================================================================
    //  PROCEDURAL AUDIO SYNTHESIS (PCM written with AudioClip.Create)
    // =====================================================================================
    const int SR = 44100;

    AudioClip BuildClip(string name, float seconds, System.Func<int, float, float> sample, bool loopable = false)
    {
        int n = Mathf.CeilToInt(SR * seconds);
        float[] d = new float[n];
        for (int i = 0; i < n; i++) d[i] = sample(i, (float)i / SR);
        if (loopable)
        {
            // Crossfade the tail into the head so noise-based loops are seamless.
            int fade = Mathf.Min(n / 4, SR / 5);
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                d[i] = d[i] * k + d[n - fade + i] * (1f - k);
            }
            System.Array.Resize(ref d, n - fade);
            n -= fade;
        }
        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
        AudioClip c = Track(AudioClip.Create(name, n, 1, SR, false));
        c.SetData(d, 0);
        return c;
    }

    // Stateful filtered-noise generator used by the synthesis lambdas.
    class Noise
    {
        private uint s;
        private float lp1, lp2;
        public Noise(uint seed) { s = seed == 0 ? 1u : seed; }
        public float White() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s / (float)uint.MaxValue) * 2f - 1f; }
        public float Low(float a) { lp1 += a * (White() - lp1); return lp1; }
        public float Band(float aLow, float aHigh) { float w = White(); lp1 += aHigh * (w - lp1); lp2 += aLow * (w - lp2); return lp1 - lp2; }
    }

    static float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

    void SetupAudio()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        ambSrc = MakeLoopSource(0.5f);
        alarmSrc = MakeLoopSource(0f);
        breathSrc = MakeLoopSource(0f);
        winchSrc = MakeLoopSource(0f);

        // 55 Hz ventilation fan rumble with motor harmonics and moving air.
        Noise nv = new Noise(7);
        clipVent = BuildClip("VentRumble", 4f, (i, t) =>
            Sine(55f, t) * 0.22f + Sine(110f, t) * 0.08f + Sine(165f, t) * 0.03f +
            nv.Low(0.02f) * 1.6f * (0.8f + 0.2f * Sine(0.5f, t)), true);

        // Timber creak: stick-slip pulses through a groaning resonance.
        Noise nc = new Noise(19);
        clipCreak = BuildClip("TimberCreak", 1.5f, (i, t) =>
        {
            float env = Mathf.Sin(Mathf.PI * t / 1.5f);
            float f = 140f + 70f * Mathf.Sin(t * 3.1f) + 25f * nc.Low(0.001f);
            float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * t * (38f + 14f * Mathf.Sin(t * 5f)))), 9f);
            return (Sine(f, t) * 0.6f + Sine(f * 2.7f, t) * 0.25f + nc.White() * 0.15f) * pulse * env * 0.8f;
        });

        // Timber snap: hard transient + splintering crackle.
        Noise ns = new Noise(23);
        clipSnap = BuildClip("TimberSnap", 0.7f, (i, t) =>
            ns.White() * Mathf.Exp(-t * 28f) * 1.1f + Sine(85f, t) * Mathf.Exp(-t * 9f) * 0.7f +
            ns.Band(0.05f, 0.5f) * Mathf.Exp(-t * 5f) * (Hash(i / 300, 0, 3) > 0.6f ? 0.8f : 0.1f));

        // Seismic cave-in: crack, deep concussive boom, then a long rock tumble roar.
        Noise nk = new Noise(31);
        clipCaveIn = BuildClip("CaveIn", 4.5f, (i, t) =>
        {
            float crack = nk.White() * Mathf.Exp(-t * 18f) * 1.2f;
            float boom = (Sine(38f, t) * 0.9f + Sine(52f, t) * 0.5f) * Mathf.Exp(-t * 1.6f);
            float roar = nk.Low(0.04f) * 5f * Mathf.SmoothStep(0f, 1f, t * 3f) * Mathf.Exp(-t * 0.6f);
            float impacts = (Hash(i / 1500, 1, 8) > 0.82f ? 1f : 0f) * nk.Low(0.2f) * 2f * Mathf.Exp(-t * 0.5f);
            return crack + boom + roar + impacts;
        });

        // Methane / CO alarm: screeching two-tone warble (loop).
        clipAlarm = BuildClip("GasAlarm", 1f, (i, t) =>
        {
            float f = (t % 0.5f) < 0.25f ? 2100f : 1550f;
            float sq = Mathf.Sign(Sine(f, t)) * 0.35f + Sine(f * 2f, t) * 0.1f;
            return sq * 0.55f;
        });

        // Panicked hypoxic breathing: two noisy breaths per second-ish (loop, pitch-shifted live).
        Noise nb = new Noise(43);
        clipBreathHeavy = BuildClip("BreathHeavy", 1.6f, (i, t) =>
        {
            float ph = (t % 0.8f) / 0.8f;
            float env = ph < 0.42f ? Mathf.Sin(Mathf.PI * ph / 0.42f) : Mathf.Sin(Mathf.PI * (ph - 0.42f) / 0.58f) * 0.8f;
            float tone = ph < 0.42f ? nb.Band(0.03f, 0.25f) : nb.Band(0.02f, 0.12f);
            return tone * env * env * 2.2f;
        });

        // Self-rescuer respirator: slow breath through a canister, valve clicks and hiss (loop).
        Noise nr = new Noise(47);
        clipRespirator = BuildClip("Respirator", 3.6f, (i, t) =>
        {
            float ph = t / 3.6f;
            float env = ph < 0.45f ? Mathf.Sin(Mathf.PI * ph / 0.45f) : Mathf.Sin(Mathf.PI * (ph - 0.45f) / 0.55f) * 0.7f;
            float click = (Mathf.Abs(ph - 0.45f) < 0.004f || ph < 0.004f) ? nr.White() * 0.5f : 0f;
            return nr.Band(0.01f, 0.08f) * env * 1.8f + click + nr.White() * 0.012f;
        });

        // Rescue cage chime: struck-bell partials (shaft signal).
        clipChime = BuildClip("Chime", 1.6f, (i, t) =>
        {
            float e = Mathf.Exp(-t * 3f);
            return (Sine(659.3f, t) * 0.5f + Sine(1318.5f, t) * 0.18f + Sine(1976f, t) * 0.08f) * e +
                   (t > 0.35f ? (Sine(523.3f, t) * 0.45f + Sine(1046.5f, t) * 0.15f) * Mathf.Exp(-(t - 0.35f) * 3f) : 0f);
        });

        // Hoist winch: drum motor hum, cable ratchet ticks (loop).
        Noise nw = new Noise(53);
        clipWinch = BuildClip("Winch", 2f, (i, t) =>
            Sine(98f, t) * 0.3f + Sine(196f, t) * 0.12f + Sine(294f, t) * 0.05f + nw.Low(0.05f) * 0.6f +
            ((i % 2205) < 90 ? nw.White() * 0.35f : 0f), true);

        // Drummy roof: hollow, resonant thud of loose strata under a sounding bar.
        Noise nd = new Noise(59);
        clipDrummy = BuildClip("Drummy", 0.8f, (i, t) =>
            nd.White() * Mathf.Exp(-t * 90f) * 0.8f +
            (Sine(92f, t) * 0.7f + Sine(181f, t) * 0.35f + Sine(267f, t) * 0.2f) * Mathf.Exp(-t * 5.5f));

        // Steel gate slam: inharmonic metallic partials.
        Noise ng = new Noise(61);
        clipClang = BuildClip("Clang", 1.4f, (i, t) =>
            (Sine(420f, t) * 0.4f + Sine(1130f, t) * 0.25f + Sine(2210f, t) * 0.12f + Sine(3170f, t) * 0.06f) * Mathf.Exp(-t * 3.2f) +
            ng.White() * Mathf.Exp(-t * 40f) * 0.7f + Sine(70f, t) * Mathf.Exp(-t * 8f) * 0.5f);

        // Electrical short / sparks.
        Noise nz = new Noise(67);
        clipSpark = BuildClip("Spark", 0.9f, (i, t) =>
            nz.White() * (Hash(i / 220, 2, 5) > 0.55f ? 1f : 0.05f) * Mathf.Exp(-t * 4f) * 0.8f + Sine(50f, t) * 0.2f * Mathf.Exp(-t * 6f));

        // Brattice tear + gas outburst hiss.
        Noise nh = new Noise(71);
        clipHiss = BuildClip("GasHiss", 2.5f, (i, t) =>
            nh.Band(0.15f, 0.9f) * Mathf.SmoothStep(0f, 1f, t * 6f) * Mathf.Exp(-t * 0.7f) * 1.3f);

        clipBeep = BuildClip("UIBeep", 0.09f, (i, t) => Sine(1320f, t) * 0.3f * (1f - t / 0.09f));
        clipTick = BuildClip("UITick", 0.04f, (i, t) => Sine(2400f, t) * 0.18f * (1f - t / 0.04f));
        clipGood = BuildClip("UIGood", 0.45f, (i, t) =>
            (t < 0.15f ? Sine(880f, t) : Sine(1318.5f, t)) * 0.3f * Mathf.Exp(-t * 4f));
        clipBad = BuildClip("UIBad", 0.55f, (i, t) =>
            (Mathf.Sign(Sine(150f, t)) * 0.18f + Sine(155f, t) * 0.2f) * (1f - t / 0.55f));

        // Competency PASS signature: a bright rising triad with bell partials. Deliberately
        // unlike every hazard sound in the drill, so a correct call is unmistakable.
        clipPass = BuildClip("UIPass", 0.9f, (i, t) =>
        {
            float a = t < 0.10f ? 1f : 0f;
            float b = (t >= 0.10f && t < 0.22f) ? 1f : 0f;
            float c = t >= 0.22f ? 1f : 0f;
            float n1 = (Sine(659.3f, t) * 0.55f + Sine(1318.5f, t) * 0.14f) * Mathf.Exp(-t * 7f) * a;
            float n2 = (Sine(830.6f, t) * 0.55f + Sine(1661.2f, t) * 0.14f) * Mathf.Exp(-(t - 0.10f) * 7f) * b;
            float n3 = (Sine(987.8f, t) * 0.60f + Sine(1975.5f, t) * 0.18f + Sine(2963f, t) * 0.07f) *
                       Mathf.Exp(-(t - 0.22f) * 3.2f) * c;
            return (n1 + n2 + n3) * 0.6f;
        });

        // Safety-equipment latch: case lid clack, then the buckle seating. Played whenever the
        // trainee actually operates a piece of equipment.
        Noise nl = new Noise(89);
        clipLatch = BuildClip("UILatch", 0.34f, (i, t) =>
        {
            float k1 = nl.White() * Mathf.Exp(-t * 150f) + Sine(260f, t) * Mathf.Exp(-t * 55f) * 0.5f;
            float d = t - 0.11f;
            float k2 = d > 0f ? nl.White() * Mathf.Exp(-d * 95f) * 0.75f + Sine(190f, d) * Mathf.Exp(-d * 38f) * 0.42f : 0f;
            return (k1 + k2) * 0.85f;
        });

        ambSrc.clip = clipVent;
        ambSrc.Play();
    }

    AudioSource MakeLoopSource(float volume)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.volume = volume;
        s.spatialBlend = 0f;
        return s;
    }

    void Play(AudioClip clip, float volume = 1f)
    {
        if (sfx != null && clip != null) sfx.PlayOneShot(clip, volume);
    }

    void StartLoop(AudioSource src, AudioClip clip, float volume, float pitch = 1f)
    {
        if (src == null) return;
        src.clip = clip;
        src.volume = volume;
        src.pitch = pitch;
        if (!src.isPlaying) src.Play();
    }

    // =====================================================================================
    //  HAPTICS  (distinct vibration signatures, not one generic buzz)
    // =====================================================================================
    //  Android exposes amplitude-controlled waveforms from API 26 (VibrationEffect), which is
    //  below our API 29 floor, so every pattern below is available on target hardware. The
    //  whole call is wrapped in try/catch and falls back to Handheld.Vibrate(), so an OEM that
    //  refuses the service can never break the drill.
    private enum Haptic
    {
        Tick,       // equipment operated / UI acknowledged
        Confirm,    // a step completed (respirator donned, cage signalled)
        Success,    // competency check passed
        Warning,    // a scored decision just opened, air running out
        Failure,    // unsafe decision / fatality
        Impact      // rock strike, gate slam, cave-in
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject androidVibrator;
    private static int androidApi = -1;
    private static bool androidHapticsDead;
#endif

    // timings / amplitudes (milliseconds, 0..255) per signature
    private static void HapticPattern(Haptic kind, out long[] timings, out int[] amplitudes)
    {
        switch (kind)
        {
            case Haptic.Tick:    timings = new long[] { 0, 18 };                 amplitudes = new int[] { 0, 110 }; break;
            case Haptic.Confirm: timings = new long[] { 0, 26, 50, 40 };         amplitudes = new int[] { 0, 150, 0, 190 }; break;
            case Haptic.Success: timings = new long[] { 0, 30, 45, 30, 45, 70 }; amplitudes = new int[] { 0, 170, 0, 200, 0, 255 }; break;
            case Haptic.Warning: timings = new long[] { 0, 45, 70, 45 };         amplitudes = new int[] { 0, 200, 0, 200 }; break;
            case Haptic.Failure: timings = new long[] { 0, 260 };                amplitudes = new int[] { 0, 255 }; break;
            default:             timings = new long[] { 0, 90 };                 amplitudes = new int[] { 0, 255 }; break;
        }
    }

    private static void Buzz(Haptic kind)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (androidHapticsDead) { Handheld.Vibrate(); return; }
        try
        {
            if (androidApi < 0)
                using (AndroidJavaClass build = new AndroidJavaClass("android.os.Build$VERSION"))
                    androidApi = build.GetStatic<int>("SDK_INT");

            if (androidVibrator == null)
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    androidVibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");

            if (androidVibrator == null) { androidHapticsDead = true; Handheld.Vibrate(); return; }

            long[] timings;
            int[] amplitudes;
            HapticPattern(kind, out timings, out amplitudes);

            if (androidApi >= 26)
            {
                using (AndroidJavaClass fx = new AndroidJavaClass("android.os.VibrationEffect"))
                using (AndroidJavaObject effect = fx.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1))
                    androidVibrator.Call("vibrate", effect);
            }
            else androidVibrator.Call("vibrate", timings, -1);
        }
        catch (System.Exception e)
        {
            androidHapticsDead = true;
            Debug.LogWarning("[MineSimulationManager] Haptics unavailable, falling back: " + e.Message);
            Handheld.Vibrate();
        }
#elif UNITY_IOS && !UNITY_EDITOR
        Handheld.Vibrate();
#else
        // Editor / desktop: nothing to shake.
#endif
    }

    // Kept so every existing call site still compiles: a plain thud.
    static void Vibrate()
    {
        Buzz(Haptic.Impact);
    }

    // =====================================================================================
    //  PROCEDURAL MINE ENVIRONMENT
    // =====================================================================================
    Material mCoal, mRoof, mTimber, mSteel, mRail, mConcrete, mYellow, mDarkMetal;

    // v6 realism layer (CmvrCaveKit): displaced cave shells, PBR surfaces, props, glows, dust.
    private CmvrCaveKit.Library lib;
    private CmvrCaveKit.Dresser dresser;
    private readonly CmvrCaveKit.GlowSet glows = new CmvrCaveKit.GlowSet();
    private readonly List<CmvrCaveKit.GlowSet.Glow> beaconGlows = new List<CmvrCaveKit.GlowSet.Glow>();
    private CmvrCaveKit.Tunnel driftTunnel, xcutTunnel;
    private Mesh[] rockMeshes;
    private ParticleSystem dustMotes;
    private Quaternion capLampRot = Quaternion.identity;
    private bool capLampRotInit;
    private float capLampSwayPhase;
    private static readonly Color TungstenWarm = CmvrCaveKit.Kelvin(2700f);   // bulkhead lamps
    private static readonly Color CapLampLed = CmvrCaveKit.Kelvin(5500f);     // miner's cap lamp

    void BuildMine()
    {
        envRoot = new GameObject("MineEnvironment").transform;
        staticRoot = new GameObject("StaticGeometry").transform;
        staticRoot.SetParent(envRoot, false);

        if (lib == null) GenerateTextures();
        mCoal = lib.coalM;
        mRoof = lib.rockM;
        mTimber = lib.timberM;
        mSteel = lib.steelM;
        mRail = lib.railM;
        mConcrete = lib.concreteM;
        mYellow = Lit(new Color(0.92f, 0.72f, 0.08f), null, 1f, 0.35f);
        mDarkMetal = lib.darkM;

        dresser = new CmvrCaveKit.Dresser(runtimeAssets, lib, staticRoot);
        rockMeshes = new Mesh[6];
        for (int i = 0; i < rockMeshes.Length; i++) rockMeshes[i] = CmvrCaveKit.Rock(runtimeAssets, 300 + i * 17, 6);

        BuildDrift();
        BuildCrossCut();
        DressRibToes(driftTunnel);
        DressRibToes(xcutTunnel);
        BuildServices();
        BuildStartArea();
        BuildSoundingStation();
        BuildCaveInZone();
        BuildGasZone();
        BuildSelfRescuerStation();
        BuildJunctionSignage();
        BuildShaftAndCage();

        // Merge all static meshes that share materials -> far fewer draw calls on mobile.
        // TextMeshPro meshes are rebuilt at runtime, so they are excluded from the batch.
        List<GameObject> batch = new List<GameObject>();
        foreach (MeshRenderer mr in staticRoot.GetComponentsInChildren<MeshRenderer>())
            if (mr.GetComponent<TMP_Text>() == null) batch.Add(mr.gameObject);
        StaticBatchingUtility.Combine(batch.ToArray(), staticRoot.gameObject);

        // Under envRoot, not staticRoot: the belt moves, so it must stay out of the static batch.
        conveyor = CoalConveyor.Create(envRoot, new ConveyorSpace(ConveyorStartZ, ConveyorEndZ, ConveyorInnerX, ConveyorOuterX),
                                       () => conveyorSettings, lib, GetParticleMaterial(), cam.transform);
        if (conveyorSettings.runAtStart) conveyor.StartAtFullSpeed();

        // Floating coal-dust motes hanging in the cap-lamp beam.
        Material moteMat = CmvrCaveKit.Additive(runtimeAssets, "CoalDustMote", lib.soft, new Color(1f, 0.9f, 0.74f, 0.5f));
        dustMotes = CmvrCaveKit.DustMotes(cam.transform, moteMat, 140);
    }

    // Collision-only box (no renderer): loose rocks land on it, the displaced shell is what you see.
    void ColliderBox(string name, Transform parent, Vector3 centre, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        go.AddComponent<BoxCollider>().size = size;
    }

    // Displaced rock blob replacing the old sphere primitives (boulders, rubble, old falls).
    GameObject RockObj(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion rot, int variant, bool keepCollider = false)
    {
        GameObject g = CmvrCaveKit.Spawn(name, parent, rockMeshes[Mathf.Abs(variant) % rockMeshes.Length], new[] { mat }, Vector3.zero, Quaternion.identity, Vector3.one);
        g.transform.SetPositionAndRotation(pos, rot);
        g.transform.localScale = scale;
        if (keepCollider) g.AddComponent<SphereCollider>().radius = 0.45f;
        return g;
    }

    // Intake drift: one continuous vertex-displaced shell (coal ribs with strata ledges, wet
    // gravel floor with a drainage channel, arched shale roof, coal end face), chamfered steel
    // I-beam arches with fish-plate splices and crown wedges, weld-mesh lagging, rock bolts,
    // the haulage track on ballast and 2700 K bulkhead lamps with soft halos.
    void BuildDrift()
    {
        float len = DriftEndZ - DriftStartZ;
        float midZ = (DriftStartZ + DriftEndZ) * 0.5f;
        ColliderBox("DriftFloorCollider", staticRoot, new Vector3(0f, -0.1f, midZ), new Vector3(DriftHalfWidth * 2f + 0.6f, 0.2f, len + 0.6f));

        float z0 = DriftStartZ - 0.2f;
        driftTunnel = new CmvrCaveKit.Tunnel
        {
            origin = new Vector3(0f, 0f, z0),
            axis = Vector3.forward,
            length = (DriftEndZ + 0.3f) - z0,
            halfWidth = 2.38f,
            shoulderY = 2.6f,
            crownY = RoofHeight + 0.12f,
            seed = 101,
            capStart = true,
            drainOffset = -2.0f,
            puddles = 0.38f
        };
        CmvrCaveKit.Spawn("IntakeDriftShell", staticRoot, driftTunnel.Build(runtimeAssets, "IntakeDriftShell"), lib.Shell(),
                          Vector3.zero, Quaternion.identity, Vector3.one);

        // Two entrance bays expose broken coal beds at cap-lamp height.
        CmvrCaveKit.Spawn("WestCoalSeam", staticRoot, CmvrCaveKit.ResourceMesh("Geology/ThinCoalSeam"), mCoal,
            new Vector3(-2.37f, 0.95f, -7f), Quaternion.Euler(0f, 180f, 0f));
        CmvrCaveKit.Spawn("EastCoalFace", staticRoot, CmvrCaveKit.ResourceMesh("Geology/FracturedCoalRib"), mCoal,
            new Vector3(2.36f, 0.02f, -4f), Quaternion.identity);
        CmvrCaveKit.Spawn("ShedCoalPlates", staticRoot, CmvrCaveKit.ResourceMesh("Geology/FallenCoalPlates"), mCoal,
            driftTunnel.FloorPoint(-4f - z0, 1.89f), Quaternion.identity);

        const float legH = 2.25f;
        float rise = RoofHeight - legH - 0.12f;
        Mesh arch = CmvrCaveKit.IBeamArch(runtimeAssets, 2.2f, legH, rise);
        Mesh lagging = CmvrCaveKit.MeshLagging(runtimeAssets, 2.2f, legH, rise, 0.085f, 1.65f, 3f);
        for (float z = DriftStartZ + 1.5f; z <= DriftEndZ - 1f; z += 3f)
        {
            CmvrCaveKit.Spawn("SteelArch", staticRoot, arch, mSteel, new Vector3(0f, 0f, z), Quaternion.identity);
            foreach (float s in new[] { -1f, 1f })
            {
                dresser.Box("ArchFootPlate", new Vector3(s * 2.2f, 0.03f, z), Quaternion.identity, new Vector3(0.32f, 0.06f, 0.28f), mDarkMetal);
                dresser.Box("ArchSplice", new Vector3(s * 2.2f, legH + 0.05f, z), Quaternion.identity, new Vector3(0.19f, 0.26f, 0.15f), mDarkMetal);
                dresser.Box("SpliceClamp", new Vector3(s * 2.2f, legH + 0.13f, z), Quaternion.identity, new Vector3(0.21f, 0.03f, 0.17f), mSteel);
                CmvrCaveKit.Spawn("CrownWedge", staticRoot, dresser.WedgeMesh, mTimber, new Vector3(s * 0.38f, legH + rise + 0.075f, z - 0.16f), Quaternion.identity);
            }
            if (z + 3f <= DriftEndZ - 1f)
                CmvrCaveKit.Spawn("WeldMeshLagging", staticRoot, lagging, lib.galvMesh, new Vector3(0f, 0f, z), Quaternion.identity);

            // Rock bolts in the bay between sets: one per rib + one per shoulder.
            float zb = z + 1.5f;
            if (zb < DriftEndZ - 0.5f)
            {
                float a = zb - z0;
                dresser.RockBolt(driftTunnel.RibPoint(a, 1, 1.95f) + Vector3.left * 0.02f, Vector3.left);
                dresser.RockBolt(driftTunnel.RibPoint(a, -1, 1.95f) + Vector3.right * 0.02f, Vector3.right);
                Vector3 rr = driftTunnel.RoofPoint(a, 1.95f), rl = driftTunnel.RoofPoint(a, -1.95f);
                dresser.RockBolt(rr + new Vector3(-0.02f, -0.02f, 0f), new Vector3(-0.7f, -1f, 0f));
                dresser.RockBolt(rl + new Vector3(0.02f, -0.02f, 0f), new Vector3(0.7f, -1f, 0f));
            }
        }

        // Haulage track: crushed-stone ballast, swept rails, rough sleepers, fishplates.
        dresser.Railway(new Vector3(0f, 0f, DriftStartZ + 0.1f), Vector3.forward, len - 0.3f, 1.1f, 77);

        // 2700 K tungsten bulkhead lamps every 6 m, hung under the weld mesh.
        for (float z = DriftStartZ + 3f; z <= DriftEndZ - 1f; z += 6f) BuildRoofLamp(new Vector3(0.9f, 3.04f, z));
    }

    void DressRibToes(CmvrCaveKit.Tunnel tunnel)
    {
        // Small fans of split shale accumulate against the ribs, outside the walking route.
        for (int pocket = 0; pocket * 3.7f + 3f < tunnel.length; pocket++)
        {
            float along = 2f + pocket * 3.7f + Hash(pocket, 0, tunnel.seed);
            int side = Hash(pocket, 1, tunnel.seed) < 0.5f ? -1 : 1;
            if (tunnel.InOpening(side, along, 1f)) continue;
            for (int chip = 0; chip < 4; chip++)
            {
                int key = pocket * 4 + chip;
                float spread = Hash(key, 2, tunnel.seed);
                float lateral = side * (tunnel.halfWidth - 0.12f - 0.36f * spread);
                float width = Mathf.Lerp(0.33f, 0.10f, spread);
                Vector3 ground = tunnel.FloorPoint(along + Hash(key, 3, tunnel.seed) - 0.5f, lateral);
                RockObj("RibSpall", staticRoot, ground + Vector3.up * (width * 0.09f),
                    new Vector3(width, width * 0.38f, width * 1.4f), chip == 0 ? mCoal : mRoof,
                    Quaternion.Euler(6f, Hash(key, 4, tunnel.seed) * 180f, side * 9f), key);
            }
        }
    }

    void BuildRoofLamp(Vector3 pos)
    {
        Material lens = Glow(new Color(1f, 0.86f, 0.6f));
        lampLensMats.Add(lens);
        Light l = PointLight("RoofLight", envRoot, pos + Vector3.down * 0.2f, TungstenWarm, 9.5f, 1.8f);
        roofLights.Add(l);
        dresser.Lamp(envRoot, pos, 3.26f, lens, l, TungstenWarm, glows, 0.38f);
    }

    // T-junction cross-cut: displaced shell along +X (coal face at the left end, open to the
    // shaft at the right), opening for the drift mouth on its south rib, corner rock pillars,
    // rough-hewn timber sets with crown wedges, and a concrete header at the shaft landing.
    void BuildCrossCut()
    {
        float zMin = XcutZ - XcutHalfDepth, zMax = XcutZ + XcutHalfDepth;
        float shaftL = ShaftX - 1.6f;

        ColliderBox("XFloorCollider", staticRoot, new Vector3((XcutMinX + XcutMaxX) * 0.5f, -0.1f, XcutZ), new Vector3(XcutMaxX - XcutMinX, 0.2f, zMax - zMin + 0.6f));
        // Concrete shaft-bottom floor under the landing and cage.
        Box("ShaftFloor", staticRoot, new Vector3((shaftL + XcutMaxX) * 0.5f - 0.05f, -0.1f, XcutZ), new Vector3(XcutMaxX - shaftL + 0.1f, 0.2f, zMax - zMin + 0.6f), mConcrete);

        float x0 = XcutMinX - 0.3f;
        xcutTunnel = new CmvrCaveKit.Tunnel
        {
            origin = new Vector3(x0, 0f, XcutZ),
            axis = Vector3.right,
            length = shaftL + 0.05f - x0,
            halfWidth = 2.3f,
            shoulderY = 2.6f,
            crownY = RoofHeight + 0.12f,
            seed = 303,
            capStart = true,
            drainOffset = 2.0f,   // right of +X = south rib
            puddles = 0.3f
        };
        // Right of +X is -Z (south): the drift mouth.
        xcutTunnel.openings.Add(new Vector4(1f, -2.75f - x0, 2.75f - x0, 0f));
        CmvrCaveKit.Spawn("CrossCutShell", staticRoot, xcutTunnel.Build(runtimeAssets, "CrossCutShell"), lib.Shell(),
                          Vector3.zero, Quaternion.identity, Vector3.one);

        // Rock pillars closing the corners where the drift meets the cross-cut.
        RockObj("MouthPillarL", staticRoot, new Vector3(-2.75f, 1.55f, zMin + 0.05f), new Vector3(1.0f, 3.5f, 0.95f), mCoal, Quaternion.Euler(0f, 20f, 0f), 1);
        RockObj("MouthPillarR", staticRoot, new Vector3(2.75f, 1.55f, zMin + 0.05f), new Vector3(1.0f, 3.5f, 0.95f), mCoal, Quaternion.Euler(0f, -35f, 0f), 4);

        // Concrete header where the rock cross-cut meets the shaft lining.
        Box("LandingHeader", staticRoot, new Vector3(shaftL + 0.1f, 3.15f, XcutZ), new Vector3(0.3f, 0.9f, zMax - zMin + 0.8f), mConcrete);
        Box("XEndRight", staticRoot, new Vector3(XcutMaxX + 0.3f, RoofHeight * 0.5f, XcutZ), new Vector3(0.6f, RoofHeight + 0.4f, zMax - zMin + 1f), mConcrete);

        // Rough-hewn timber sets across the cross-cut (clear of signage, chevrons and lifeline cones).
        float[] sets = { -16.5f, -13.5f, -10.5f, -7.5f, -4.5f, 4.6f, 7.0f, 9.4f, 11.8f };
        for (int i = 0; i < sets.Length; i++)
            dresser.TimberSet(new Vector3(sets[i], 0f, XcutZ), xcutTunnel, 2.0f, 2.86f, 2.05f, i + 3);

        // Steel girder over the drift mouth, resting on the corner pillars.
        Box("MouthGirder", staticRoot, new Vector3(0f, RoofHeight - 0.15f, zMin), new Vector3(DriftHalfWidth * 2f + 1.2f, 0.3f, 0.3f), mSteel);
        Box("MouthGirderFlangeB", staticRoot, new Vector3(0f, RoofHeight - 0.31f, zMin), new Vector3(DriftHalfWidth * 2f + 1.2f, 0.025f, 0.36f), mSteel);
    }

    // Services: armoured power cable on porcelain insulators (right rib), painted compressed-air
    // and water mains with flanges, gauges and an isolation valve (left rib), and a corrugated
    // vent duct hung from the arches.
    void BuildServices()
    {
        float z0 = driftTunnel.origin.z;
        List<Vector3> hangers = new List<Vector3>(), anchors = new List<Vector3>();
        for (float z = DriftStartZ + 1f; z <= DriftEndZ - 0.6f; z += 2f)
        {
            hangers.Add(new Vector3(2.08f, 2.6f, z));
            anchors.Add(driftTunnel.RibPoint(z - z0, 1, 2.6f) + Vector3.left * 0.01f);
        }
        dresser.Cable(hangers, anchors, 0.09f);

        Vector3 airA = new Vector3(-2.02f, 0.55f, DriftStartZ + 0.5f), airB = new Vector3(-2.02f, 0.55f, DriftEndZ - 0.6f);
        dresser.PipeRun("AirMain", airA, airB, 0.06f, lib.airPipeM, 4f, Vector3.left);
        Vector3 wA = new Vector3(-2.04f, 0.86f, DriftStartZ + 0.5f), wB = new Vector3(-2.04f, 0.86f, DriftEndZ - 0.6f);
        dresser.PipeRun("WaterMain", wA, wB, 0.042f, lib.waterPipeM, 6f, Vector3.left);
        dresser.Gauge(new Vector3(-2.02f, 0.61f, -6.0f), Vector3.right, 35f);
        dresser.Gauge(new Vector3(-2.02f, 0.61f, 21.6f), Vector3.right, -20f);
        dresser.Valve(new Vector3(-2.04f, 0.86f, 8.2f), Vector3.forward, 0.042f);
        dresser.Valve(new Vector3(-2.02f, 0.55f, 30.2f), Vector3.forward, 0.06f);

        List<float> straps = new List<float>();
        for (float z = DriftStartZ + 1.5f; z <= 16f; z += 3f) straps.Add(z - (DriftStartZ + 0.5f));
        dresser.Duct(new Vector3(-1.45f, 2.6f, DriftStartZ + 0.5f), new Vector3(-1.45f, 2.6f, 16f), 0.22f, 4f, straps, 3.0f);

        BuildDistanceMarkers();
    }

    // Retro-reflective distance boards on the right rib (metres from the intake portal).
    void BuildDistanceMarkers()
    {
        Color amber = new Color(1f, 0.78f, 0.12f);
        for (int m = 10; m <= 40; m += 10)
        {
            float z = DriftStartZ + m;
            Sign("DistanceMarker" + m, staticRoot, new Vector3(2.16f, 2.0f, z), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.62f, 0.3f),
                 new Color(0.05f, 0.06f, 0.07f), amber, m + " m", 1.6f, false, amber);
        }
    }

    void BuildStartArea()
    {
        // Man-riding tub / mine car on the rails.
        Transform tub = new GameObject("MineCar").transform;
        tub.SetParent(staticRoot, false);
        Material tubMat = Lit(new Color(0.3f, 0.32f, 0.34f), texRust, 1f, 0.3f, 0.5f);
        Vector3 centre = new Vector3(0f, 0f, -4.6f);
        Material wornSteel = Lit(new Color(0.43f, 0.43f, 0.41f), null, 1f, 0.62f, 0.68f);
        Mesh eye = CmvrCaveKit.ResourceMesh("MineHardware/DrawbarEye");
        Box("TubChassis", tub, centre + Vector3.up * 0.36f, new Vector3(0.86f, 0.18f, 2.12f), mDarkMetal);
        foreach (float side in new[] { -1f, 1f })
        {
            Box("DrawbarPocket", tub, centre + new Vector3(0f, 0.36f, side * 1.08f), new Vector3(0.26f, 0.16f, 0.24f), mDarkMetal);
            CmvrCaveKit.Spawn("CouplingEye", tub, eye, wornSteel, centre + new Vector3(0f, 0.36f, side * 1.29f), Quaternion.identity);
            Rod("FoldedLip", tub, centre + new Vector3(-0.57f, 1.201f, side * 1.116f),
                centre + new Vector3(0.57f, 1.201f, side * 1.116f), 0.035f, wornSteel);
            for (int end = -1; end <= 1; end += 2)
            {
                Box("AxleBox", tub, centre + new Vector3(side * 0.57f, 0.31f, end * 0.7f), new Vector3(0.13f, 0.16f, 0.20f), mDarkMetal);
                RockObj("CornerCoalDust", tub, centre + new Vector3(side * 0.44f, 0.42f, end * 1.105f),
                    new Vector3(0.13f, 0.09f, 0.032f), mCoal, Quaternion.identity, end + 2);
            }
            Quaternion flare = Quaternion.Euler(0f, 0f, -side * 12f);
            Box("HopperSide", tub, centre + new Vector3(side * 0.52f, 0.78f, 0f),
                new Vector3(0.045f, 0.82f, 2.2f), tubMat, flare);
            Box("RolledRim", tub, centre + new Vector3(side * 0.61f, 1.18f, 0f),
                new Vector3(0.075f, 0.065f, 2.26f), mSteel);
            for (int rib = -1; rib <= 1; rib++)
                Box("PressedSteelRib", tub, centre + new Vector3(side * 0.55f, 0.78f, rib * 0.82f),
                    new Vector3(0.04f, 0.77f, 0.055f), mSteel, flare);
            // Stepped end plates follow the taper of the hopper sides.
            Box("TubLowerEnd", tub, centre + new Vector3(0f, 0.59f, side * 1.08f),
                new Vector3(0.94f, 0.42f, 0.05f), tubMat);
            Box("TubUpperEnd", tub, centre + new Vector3(0f, 0.98f, side * 1.08f),
                new Vector3(1.12f, 0.4f, 0.05f), tubMat);
            Box("TubEndRim", tub, centre + new Vector3(0f, 1.18f, side * 1.08f),
                new Vector3(1.24f, 0.065f, 0.075f), mSteel);
        }
        GameObject loadModel = Resources.Load<GameObject>("Geology/TubLoad");
        CmvrCaveKit.Spawn("BrokenCoalLoad", tub, loadModel.GetComponentInChildren<MeshFilter>().sharedMesh,
            mCoal, centre, Quaternion.identity);
        foreach (float x in new[] { -0.55f, 0.55f })
            foreach (float z in new[] { -5.3f, -3.9f })
                Prim(PrimitiveType.Cylinder, "Wheel", tub, new Vector3(x, 0.28f, z), new Vector3(0.36f, 0.04f, 0.36f), mDarkMetal, Quaternion.Euler(0f, 0f, 90f));

        Sign("EntrySign", staticRoot, new Vector3(-0.6f, 2.55f, -9.6f), Quaternion.Euler(0f, 180f, 0f), new Vector2(2.4f, 0.5f),
             new Color(0.05f, 0.25f, 0.12f), Color.white, "INTAKE DRIFT 3  -  SEAM II", 2.2f);
        Sign("PPESign", staticRoot, new Vector3(-2.12f, 1.75f, -6.5f), Quaternion.Euler(0f, -90f, 0f), new Vector2(1.1f, 0.75f),
             new Color(0.08f, 0.28f, 0.62f), Color.white, "MANDATORY\nHELMET  CAP LAMP\nSELF-RESCUER\nGAS DETECTOR", 1.25f, false, Color.white);
        Sign("DGMSBoard", staticRoot, new Vector3(2.12f, 1.75f, -3f), Quaternion.Euler(0f, 90f, 0f), new Vector2(1.3f, 0.8f),
             new Color(0.92f, 0.9f, 0.84f), new Color(0.1f, 0.1f, 0.1f),
             "<size=140%>SAFETY FIRST</size>\nTEST ROOF BEFORE YOU ADVANCE\nREPORT HOLLOW ROOF\nKNOW YOUR ESCAPE ROUTE", 1.05f, false, new Color(0.75f, 0.1f, 0.1f));
    }

    Interactable RegisterInteractable(GameObject go, string label, string action, Material glowMat, Color glowColor, float range, System.Action onUse)
    {
        Collider c = go.GetComponent<Collider>();
        if (c == null) c = go.AddComponent<BoxCollider>();
        Interactable it = new Interactable
        {
            label = label, action = action, collider = c, glowMat = glowMat, glowColor = glowColor, range = range, onUse = onUse
        };
        interactables[c] = it;
        return it;
    }

    // ---------------------------------------------------------------- Phase 1 props
    void BuildSoundingStation()
    {
        Transform root = new GameObject("StrataSoundingStation").transform;
        root.SetParent(envRoot, false);

        // Red/white barrier tape across the drift with a hanging STOP board.
        soundingTape = new GameObject("BarrierTape");
        soundingTape.transform.SetParent(root, false);
        Material red = Lit(new Color(0.8f, 0.08f, 0.06f), null, 1f, 0.5f), white = Lit(new Color(0.9f, 0.9f, 0.88f), null, 1f, 0.5f);
        float tz = SoundingGateZ + 0.35f;
        for (int i = 0; i < 16; i++)
        {
            float x = -2.2f + i * 0.275f + 0.1375f;
            Box("Tape", soundingTape.transform, new Vector3(x, 1.15f + Mathf.Sin(i * 0.4f) * 0.015f, tz), new Vector3(0.275f, 0.07f, 0.005f), (i & 1) == 0 ? red : white);
        }
        Box("TapePostL", soundingTape.transform, new Vector3(-2.2f, 0.6f, tz), new Vector3(0.06f, 1.2f, 0.06f), mYellow);
        Box("TapePostR", soundingTape.transform, new Vector3(2.2f, 0.6f, tz), new Vector3(0.06f, 1.2f, 0.06f), mYellow);
        GameObject stop = Sign("StopBoard", root, new Vector3(0f, 1.5f, tz + 0.01f), Quaternion.identity, new Vector2(1.2f, 0.5f),
                               new Color(0.8f, 0.07f, 0.05f), Color.white, "STOP\nTEST ROOF BEFORE ADVANCING", 1.3f, false, Color.white);
        stop.transform.SetParent(soundingTape.transform, true);

        // Loose, fractured roof slab (the sounding target).
        // Unscaled pivot so child details keep their own scale while the slab animates.
        Quaternion slabRot = Quaternion.Euler(3f, 0f, -2.5f);
        strataSlab = new GameObject("LooseStrataSlab").transform;
        strataSlab.SetParent(root, false);
        strataSlab.SetPositionAndRotation(new Vector3(0.25f, RoofHeight - 0.16f, SlabZ), slabRot);
        Vector3 sp = strataSlab.position;
        GameObject slabMesh = Box("SlabMesh", strataSlab, sp, new Vector3(1.8f, 0.17f, 1.4f), mRoof, slabRot, true);
        Material crack = Lit(new Color(0.02f, 0.02f, 0.02f));
        Box("Fracture1", strataSlab, sp + slabRot * new Vector3(-0.2f, -0.09f, 0.1f), new Vector3(1.3f, 0.01f, 0.025f), crack, slabRot * Quaternion.Euler(0f, 24f, 0f));
        Box("Fracture2", strataSlab, sp + slabRot * new Vector3(0.3f, -0.09f, -0.25f), new Vector3(0.9f, 0.01f, 0.02f), crack, slabRot * Quaternion.Euler(0f, -38f, 0f));
        Box("Fracture3", strataSlab, sp + slabRot * new Vector3(0.1f, -0.09f, 0.4f), new Vector3(0.6f, 0.01f, 0.02f), crack, slabRot * Quaternion.Euler(0f, 70f, 0f));

        // Spray-painted inspection outline on the slab underside (pulses while untested).
        Material paint = Glow(UIAmber);
        Box("PaintN", strataSlab, sp + slabRot * new Vector3(0f, -0.09f, 0.62f), new Vector3(1.6f, 0.005f, 0.04f), paint, slabRot);
        Box("PaintS", strataSlab, sp + slabRot * new Vector3(0f, -0.09f, -0.62f), new Vector3(1.6f, 0.005f, 0.04f), paint, slabRot);
        Box("PaintE", strataSlab, sp + slabRot * new Vector3(0.8f, -0.09f, 0f), new Vector3(0.04f, 0.005f, 1.24f), paint, slabRot);
        Box("PaintW", strataSlab, sp + slabRot * new Vector3(-0.8f, -0.09f, 0f), new Vector3(0.04f, 0.005f, 1.24f), paint, slabRot);

        // Unstable leaning timber prop with split cap board.
        Vector3 propFoot = new Vector3(1.16f, 0.02f, SlabZ + 0.65f);
        Vector3 propHead = new Vector3(1.48f, RoofHeight - 0.14f, SlabZ + 0.72f);
        Vector3 propAxis = propHead - propFoot;
        CmvrCaveKit.Spawn("LeaningProp", root, dresser.PostMesh(1), new[] { mTimber }, propFoot,
            Quaternion.FromToRotation(Vector3.up, propAxis), new Vector3(1f, propAxis.magnitude / 2.96f, 1f));
        Box("PropCap", root, propHead, new Vector3(0.5f, 0.08f, 0.22f), mTimber, Quaternion.Euler(0f, 0f, 6f));
        Box("PropSplit", root, new Vector3(1.3f, 1.2f, SlabZ + 0.61f), new Vector3(0.015f, 0.7f, 0.03f), crack, Quaternion.Euler(0f, 0f, 9f));

        slabDust = Particles("SlabDust", root, new Vector3(0.25f, RoofHeight - 0.3f, SlabZ), new Color(0.45f, 0.42f, 0.38f, 0.5f),
                             new Color(0.3f, 0.28f, 0.25f, 0f), 2.2f, 0.25f, new Vector2(0.2f, 0.6f), 0f, 0.15f,
                             ParticleSystemShapeType.Box, new Vector3(1.5f, 0.05f, 1.2f), 60, false, 2.5f);

        slabIt = RegisterInteractable(slabMesh, "LOOSE ROOF STRATA", "SOUND ROOF", paint, UIAmber, 4.5f, OnSoundRoof);
    }

    // ---------------------------------------------------------------- Phase 2 props
    void BuildCaveInZone()
    {
        Transform root = new GameObject("CaveInZone").transform;
        root.SetParent(envRoot, false);

        // Boulders that will seal the intake drift behind the miner (hidden until the fall).
        int idx = 0;
        for (int layer = 0; layer < 4; layer++)
        {
            int count = 9 - layer;
            for (int k = 0; k < count; k++, idx++)
            {
                float x = -2.1f + (k + 0.5f) * (4.2f / count) + (Hash(idx, 1, 900) - 0.5f) * 0.35f;
                float z = CollapseZ + (Hash(idx, 2, 900) - 0.5f) * (3.2f - layer * 0.5f);
                float s = 0.75f + Hash(idx, 3, 900) * 0.6f - layer * 0.08f;
                Vector3 target = new Vector3(x, 0.32f + layer * 0.72f + Hash(idx, 4, 900) * 0.15f, z);
                GameObject b = RockObj("Boulder_" + idx, root, new Vector3(x, RoofHeight - 0.2f, z),
                                       new Vector3(s * 1.25f, s * 0.8f, s), (idx % 3 == 0) ? mCoal : mRoof, Random.rotationUniform, idx);
                b.SetActive(false);
                rubble.Add(b.transform);
                rubbleTargets.Add(target);
            }
        }
        // Flat slabs to close the top of the pile right up to the roof.
        for (int k = 0; k < 4; k++, idx++)
        {
            Vector3 target = new Vector3(-1.6f + k * 1.05f, RoofHeight - 0.45f, CollapseZ + (Hash(k, 5, 901) - 0.5f) * 0.8f);
            GameObject slab = RockObj("FallenSlab_" + k, root, new Vector3(target.x, RoofHeight - 0.1f, target.z), new Vector3(1.2f, 0.45f, 1.6f), mRoof,
                                  Quaternion.Euler(Hash(k, 6, 901) * 20f - 10f, Hash(k, 7, 901) * 40f, Hash(k, 8, 901) * 20f - 10f), k);
            slab.SetActive(false);
            rubble.Add(slab.transform);
            rubbleTargets.Add(target);
        }

        // Smaller loose rocks with real physics that bounce around the miner.
        for (int i = 0; i < 12; i++)
        {
            float s = 0.12f + Hash(i, 9, 902) * 0.2f;
            GameObject r = RockObj("LooseRock_" + i, root,
                                   new Vector3((Hash(i, 10, 902) - 0.5f) * 3.2f, RoofHeight - 0.25f, CollapseZ + 1.4f + Hash(i, 11, 902) * 3.2f),
                                   new Vector3(s * 1.3f, s, s * 1.1f), mRoof, Random.rotationUniform, i + 2, true);
            r.layer = 2; // Ignore Raycast: never blocks interaction rays
            Rigidbody rb = r.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.mass = 15f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            r.SetActive(false);
            looseRocks.Add(rb);
        }

        dustBurst = Particles("CaveInDust", root, new Vector3(0f, 1.6f, CollapseZ + 0.8f), new Color(0.42f, 0.39f, 0.34f, 0.85f),
                              new Color(0.25f, 0.23f, 0.2f, 0f), 5.5f, 2.2f, new Vector2(1.2f, 2.6f), 0f, -0.02f,
                              ParticleSystemShapeType.Box, new Vector3(4.2f, 2.8f, 2.5f), 160, false, 2.2f);
        gritFall = Particles("RoofGrit", root, new Vector3(0f, RoofHeight - 0.05f, CaveTriggerZ), new Color(0.32f, 0.3f, 0.27f, 0.9f),
                             new Color(0.25f, 0.23f, 0.2f, 0f), 1.2f, 0.1f, new Vector2(0.02f, 0.06f), 0f, 1f,
                             ParticleSystemShapeType.Box, new Vector3(4f, 0.05f, 4f), 300, true, 1f);
    }

    // ---------------------------------------------------------------- Phase 3 props
    GameObject Hardware(string model, Transform parent, Vector3 position, Material material)
    {
        var asset = Resources.Load<GameObject>("MineHardware/" + model);
        Mesh mesh = asset.GetComponentInChildren<MeshFilter>().sharedMesh;
        return CmvrCaveKit.Spawn(model, parent, mesh, material, position, Quaternion.identity);
    }

    void BuildGasZone()
    {
        Transform root = new GameObject("GasZone").transform;
        root.SetParent(envRoot, false);

        // Ventilation brattice cloth (jute sheet on a timber frame) on the left rib.
        Box("BratticeFrameTop", staticRoot, new Vector3(-1.95f, 2.95f, 19.5f), new Vector3(0.1f, 0.1f, 2.2f), mTimber);
        Box("BratticeFrameL", staticRoot, new Vector3(-1.95f, 1.5f, 18.4f), new Vector3(0.1f, 3f, 0.1f), mTimber);
        Box("BratticeFrameR", staticRoot, new Vector3(-1.95f, 1.5f, 20.6f), new Vector3(0.1f, 3f, 0.1f), mTimber);
        brattice = Hardware("Brattice", root, new Vector3(-1.93f, 1.6f, 19.5f),
            Lit(new Color(0.55f, 0.46f, 0.31f), null, 1f, 0.03f)).transform;
        Sign("BratticeTag", staticRoot, new Vector3(-1.83f, 2.4f, 19.5f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.8f, 0.3f),
             new Color(0.95f, 0.85f, 0.1f), Color.black, "VENTILATION BRATTICE\nDO NOT DAMAGE", 0.9f);

        // Gas haze filling the drift once the pocket ruptures.
        gasHaze = Particles("GasHaze", root, new Vector3(0f, 1.4f, 23.5f), new Color(0.45f, 0.5f, 0.4f, 0.22f),
                            new Color(0.3f, 0.34f, 0.28f, 0f), 7f, 0.15f, new Vector2(2f, 3.5f), 18f, -0.005f,
                            ParticleSystemShapeType.Box, new Vector3(4.2f, 2.4f, 16f), 140, true, 1.6f);
        sparks = Particles("ShortCircuitSparks", root, new Vector3(0.9f, RoofHeight - 0.25f, 20f), new Color(1f, 0.85f, 0.4f, 1f),
                           new Color(1f, 0.35f, 0.05f, 0f), 0.7f, 3.5f, new Vector2(0.02f, 0.05f), 0f, 1.6f,
                           ParticleSystemShapeType.Cone, new Vector3(1f, 1f, 1f), 120, false, 0.6f);
        sparks.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        // Battery-backed red strobe beacons (off until the gas alarm trips).
        Vector3[] beacons = { new Vector3(-2.05f, 2.75f, 17.5f), new Vector3(2.05f, 2.75f, 24f), new Vector3(-2.05f, 2.75f, 31f), new Vector3(2.05f, 2.75f, 9.5f) };
        foreach (Vector3 p in beacons)
        {
            Box("BeaconBase", staticRoot, p + Vector3.down * 0.1f, new Vector3(0.16f, 0.08f, 0.16f), mDarkMetal);
            Material dome = Glow(new Color(0.25f, 0.03f, 0.03f));
            beaconMats.Add(dome);
            Prim(PrimitiveType.Sphere, "BeaconDome", root, p, new Vector3(0.14f, 0.12f, 0.14f), dome);
            GameObject sl = new GameObject("BeaconSpot");
            sl.transform.SetParent(root, false);
            sl.transform.position = p;
            Light l = sl.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 70f;
            l.range = 14f;
            l.intensity = 0f;
            l.color = new Color(1f, 0.08f, 0.04f);
            l.shadows = LightShadows.None;
            beaconLights.Add(l);
            // Rotating-beacon scatter halo: brightness follows the live strobe (see UpdateEffects).
            beaconGlows.Add(dresser.Halo(envRoot, p, null, new Color(1f, 0.12f, 0.06f), glows, 0.55f, 1.1f, true));
        }

        Sign("RescuerDirection", staticRoot, new Vector3(2.12f, 2.1f, 18f), Quaternion.Euler(0f, 90f, 0f), new Vector2(1.2f, 0.4f),
             new Color(0.0f, 0.45f, 0.2f), Color.white, "SELF-RESCUER CACHE  >>  9 m", 1.15f, true);
    }

    void BuildSelfRescuerStation()
    {
        Transform root = new GameObject("SelfRescuerStation").transform;
        root.SetParent(envRoot, false);
        Vector3 p = new Vector3(2.0f, 1.25f, StationZ);

        Material body = Lit(new Color(0.06f, 0.42f, 0.2f), null, 1f, 0.45f, 0.2f);
        GameObject cabinet = Box("SCSRCabinet", root, p, new Vector3(0.4f, 1.1f, 0.9f), body, null, true);
        // Recess the backing and retain the original interaction volume across the open rack.
        cabinet.GetComponent<MeshRenderer>().enabled = false;
        Box("CacheBack", staticRoot, p + Vector3.right * 0.17f, new Vector3(0.06f, 1.1f, 0.9f), body);
        foreach (float side in new[] { -1f, 1f })
        {
            Box("CacheSide", staticRoot, p + Vector3.forward * side * 0.43f, new Vector3(0.4f, 1.1f, 0.04f), body);
            Box("CacheShelf", staticRoot, p + Vector3.up * side * 0.52f, new Vector3(0.4f, 0.06f, 0.9f), body);
        }
        Material canisterMat = Lit(new Color(0.86f, 0.61f, 0.09f), null, 1f, 0.38f, 0.3f);
        for (int i = -1; i <= 1; i++)
        {
            Vector3 basePos = p + new Vector3(-0.045f, -0.49f, i * 0.255f);
            Rod("RescuerCanister", staticRoot, basePos, basePos + Vector3.up * 0.54f, 0.20f, canisterMat);
            Rod("CanisterClosure", staticRoot, basePos + Vector3.up * 0.49f, basePos + Vector3.up * 0.55f, 0.214f, mSteel);
            Box("LidLatch", staticRoot, basePos + new Vector3(-0.105f, 0.47f, 0f), new Vector3(0.027f, 0.105f, 0.066f), lib.boltM);
            Rod("LatchHinge", staticRoot, basePos + new Vector3(-0.121f, 0.505f, -0.039f),
                basePos + new Vector3(-0.121f, 0.505f, 0.039f), 0.017f, lib.brassM);
            Box("BeltClip", staticRoot, basePos + new Vector3(-0.102f, 0.29f, 0f), new Vector3(0.018f, 0.18f, 0.055f), mDarkMetal);
        }
        Box("CabinetHandle", root, p + new Vector3(-0.21f, 0.05f, 0.43f), new Vector3(0.03f, 0.22f, 0.04f), mDarkMetal);

        // Pulsing green LED strip (interaction glow) and battery-backed station lamp.
        Material led = Glow(UIGreen);
        Box("LEDStripTop", root, p + new Vector3(-0.21f, 0.6f, 0f), new Vector3(0.02f, 0.04f, 0.92f), led);
        Box("LEDStripBottom", root, p + new Vector3(-0.21f, -0.6f, 0f), new Vector3(0.02f, 0.04f, 0.92f), led);
        Sign("SCSRSign", root, p + new Vector3(-0.22f, 0.9f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(0.95f, 0.38f),
             new Color(0.02f, 0.55f, 0.25f), Color.white, "SELF-RESCUER\nSCSR  O2  CACHE", 1.05f, true, Color.white);
        stationLight = PointLight("StationLight", root, p + new Vector3(-0.8f, 0.8f, 0f), new Color(0.55f, 1f, 0.7f), 11f, 2.8f);
        dresser.Halo(envRoot, p + new Vector3(-0.24f, 0.9f, 0f), stationLight, new Color(0.35f, 1f, 0.6f), glows, 0.35f, 1.3f, false);

        stationIt = RegisterInteractable(cabinet, "SELF-RESCUER CACHE", "DON RESPIRATOR", led, UIGreen, 4.2f, OnSelfRescuer);
    }

    // ---------------------------------------------------------------- Phase 4 props
    void BuildJunctionSignage()
    {
        Transform root = new GameObject("JunctionSignage").transform;
        root.SetParent(envRoot, false);
        float wallZ = XcutZ + XcutHalfDepth - 0.45f;

        Sign("JunctionLeft", staticRoot, new Vector3(-1.05f, 2.3f, wallZ), Quaternion.identity, new Vector2(1.9f, 0.62f),
             new Color(0.62f, 0.06f, 0.05f), Color.white, "<<  RETURN AIRWAY\nABANDONED WORKINGS", 1.2f, false, Color.white);
        Sign("JunctionRight", staticRoot, new Vector3(1.05f, 2.3f, wallZ), Quaternion.identity, new Vector2(1.9f, 0.62f),
             new Color(0.0f, 0.5f, 0.22f), Color.white, "INTAKE ESCAPEWAY  >>\nSHAFT BOTTOM 14 m", 1.2f, true, Color.white);

        // Left: abandoned workings - broken timber barricade, danger boards, smoke, dim red glow.
        float bx = -5.6f;
        Box("BarricadeX1", staticRoot, new Vector3(bx, 1.3f, XcutZ), new Vector3(0.1f, 0.18f, 5.6f), mTimber, Quaternion.Euler(28f, 0f, 0f));
        Box("BarricadePost1", staticRoot, new Vector3(bx, 1.5f, XcutZ - 2.2f), new Vector3(0.18f, 3f, 0.18f), mTimber);
        Box("BarricadePost2", staticRoot, new Vector3(bx, 1.5f, XcutZ + 2.2f), new Vector3(0.18f, 3f, 0.18f), mTimber);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 joint = new Vector3(bx, 1.3f - side * 1.17f, XcutZ + side * 2.2f);
            Box("JointStrap", staticRoot, joint + Vector3.right * 0.10f, new Vector3(0.025f, 0.30f, 0.16f), mSteel);
            foreach (float offset in new[] { -0.09f, 0.09f })
                dresser.Rod("CoachBolt", joint + new Vector3(0.11f, offset, 0f), joint + new Vector3(0.14f, offset, 0f), 0.025f, lib.boltM);
        }
        Box("BarricadeFallen", staticRoot, new Vector3(bx + 0.6f, 0.12f, XcutZ + 0.4f), new Vector3(0.1f, 0.18f, 4f), mTimber, Quaternion.Euler(0f, 18f, 0f));
        Sign("DangerBoard1", staticRoot, new Vector3(bx + 0.1f, 2.35f, XcutZ - 1.1f), Quaternion.Euler(0f, -90f, 0f), new Vector2(1.6f, 0.75f),
             new Color(0.95f, 0.92f, 0.88f), new Color(0.75f, 0.05f, 0.05f), "DANGER\nABANDONED WORKINGS\nNO ENTRY", 1.25f, false, new Color(0.75f, 0.05f, 0.05f));
        Sign("DangerBoard2", staticRoot, new Vector3(bx + 0.1f, 2.35f, XcutZ + 1.1f), Quaternion.Euler(0f, -90f, 0f), new Vector2(1.6f, 0.75f),
             new Color(0.95f, 0.8f, 0.05f), Color.black, "UNVENTILATED DIP\nBLACKDAMP / CO\nFATAL ATMOSPHERE", 1.2f, false, Color.black);
        for (int i = 0; i < 10; i++)
        {
            float s = 0.4f + Hash(i, 1, 950) * 0.7f;
            RockObj("OldFall", staticRoot, new Vector3(XcutMinX + 0.8f + Hash(i, 2, 950) * 2.5f, s * 0.35f, XcutZ + (Hash(i, 3, 950) - 0.5f) * 4f),
                    new Vector3(s * 1.4f, s * 0.8f, s), mRoof, Quaternion.Euler(Hash(i, 5, 950) * 30f, Hash(i, 4, 950) * 180f, 0f), i);
        }
        leftSmoke = Particles("ReturnSmoke", root, new Vector3(-11.5f, 1.4f, XcutZ), new Color(0.22f, 0.22f, 0.2f, 0.55f),
                              new Color(0.1f, 0.1f, 0.1f, 0f), 6f, 0.35f, new Vector2(1.8f, 3.2f), 14f, -0.01f,
                              ParticleSystemShapeType.Box, new Vector3(10f, 2.4f, 4.2f), 120, true, 1.5f);
        leftSmoke.Play();
        PointLight("ReturnGlow", root, new Vector3(-12f, 1.2f, XcutZ), new Color(0.8f, 0.15f, 0.05f), 7f, 0.5f);

        // Right: reflective green chevrons and an illuminated tactile lifeline with direction cones.
        Material green = Glow(new Color(0.15f, 1f, 0.45f));
        for (float x = 3.5f; x <= 12.5f; x += 2.25f)
        {
            Vector3 c = new Vector3(x, 1.95f, wallZ + 0.02f);
            Box("ChevronUp", staticRoot, c + new Vector3(0f, 0.09f, 0f), new Vector3(0.32f, 0.07f, 0.02f), green, Quaternion.Euler(0f, 0f, -40f));
            Box("ChevronDn", staticRoot, c + new Vector3(0f, -0.09f, 0f), new Vector3(0.32f, 0.07f, 0.02f), green, Quaternion.Euler(0f, 0f, 40f));
        }
        Material line = Glow(new Color(0.85f, 0.95f, 0.2f));
        Rod("Lifeline", staticRoot, new Vector3(2.8f, 1.25f, wallZ - 0.05f), new Vector3(ShaftX - 1.8f, 1.25f, wallZ - 0.05f), 0.03f, line);
        for (float x = 4f; x < ShaftX - 2f; x += 2.5f)
        {
            // Cone pair: the wide end points AWAY from the exit (tactile convention).
            Prim(PrimitiveType.Cylinder, "LifelineCone", staticRoot, new Vector3(x, 1.25f, wallZ - 0.05f), new Vector3(0.09f, 0.06f, 0.09f), line, Quaternion.Euler(0f, 0f, 90f));
            Prim(PrimitiveType.Cylinder, "LifelineConeTip", staticRoot, new Vector3(x + 0.08f, 1.25f, wallZ - 0.05f), new Vector3(0.05f, 0.05f, 0.05f), line, Quaternion.Euler(0f, 0f, 90f));
        }
        Light escGlow = PointLight("EscapewayGlow", root, new Vector3(9f, 2.4f, XcutZ), new Color(0.2f, 1f, 0.45f), 7f, 0.6f);
        dresser.Halo(envRoot, new Vector3(9f, 2.4f, XcutZ + 1.9f), escGlow, new Color(0.2f, 1f, 0.45f), glows, 0.22f, 1.6f, false);
    }

    // ---------------------------------------------------------------- Phase 5 props
    void BuildShaftAndCage()
    {
        float zMin = XcutZ - XcutHalfDepth, zMax = XcutZ + XcutHalfDepth;
        float shaftL = ShaftX - 1.6f, shaftR = XcutMaxX;
        const float shaftTop = 42f;

        // Concrete-lined vertical shaft rising out of the cross-cut.
        Box("ShaftWallIn", staticRoot, new Vector3(shaftL - 0.2f, (RoofHeight + shaftTop) * 0.5f, XcutZ), new Vector3(0.4f, shaftTop - RoofHeight, zMax - zMin + 0.8f), mConcrete);
        Box("ShaftWallOut", staticRoot, new Vector3(shaftR + 0.2f, shaftTop * 0.5f, XcutZ), new Vector3(0.4f, shaftTop, zMax - zMin + 0.8f), mConcrete);
        Box("ShaftWallN", staticRoot, new Vector3((shaftL + shaftR) * 0.5f, shaftTop * 0.5f, zMax + 0.2f), new Vector3(shaftR - shaftL + 0.8f, shaftTop, 0.4f), mConcrete);
        Box("ShaftWallS", staticRoot, new Vector3((shaftL + shaftR) * 0.5f, shaftTop * 0.5f, zMin - 0.2f), new Vector3(shaftR - shaftL + 0.8f, shaftTop, 0.4f), mConcrete);
        for (float y = RoofHeight + 1.5f; y < shaftTop; y += 3f)
        {
            Box("ShaftBuntonN", staticRoot, new Vector3((shaftL + shaftR) * 0.5f, y, zMax - 0.05f), new Vector3(shaftR - shaftL, 0.16f, 0.1f), mSteel);
            Box("ShaftBuntonS", staticRoot, new Vector3((shaftL + shaftR) * 0.5f, y, zMin + 0.05f), new Vector3(shaftR - shaftL, 0.16f, 0.1f), mSteel);
        }
        // Guide rails the cage rides on.
        Box("GuideN", staticRoot, new Vector3(ShaftX, shaftTop * 0.5f, zMax - 0.12f), new Vector3(0.12f, shaftTop, 0.06f), mRail);
        Box("GuideS", staticRoot, new Vector3(ShaftX, shaftTop * 0.5f, zMin + 0.12f), new Vector3(0.12f, shaftTop, 0.06f), mRail);
        for (float y = 9f; y < shaftTop; y += 9f) PointLight("ShaftLight", envRoot, new Vector3(shaftR - 0.4f, y, XcutZ), new Color(1f, 0.9f, 0.7f), 7f, 0.8f);

        // Landing: steel deck with yellow/black edge marking, shaft-bottom sign, signal box.
        Box("LandingDeck", staticRoot, new Vector3(shaftL - 0.8f, 0.02f, XcutZ), new Vector3(1.6f, 0.04f, zMax - zMin - 0.4f), mDarkMetal);
        Material hz1 = Glow(new Color(0.85f, 0.65f, 0.05f)), hz2 = Lit(new Color(0.03f, 0.03f, 0.03f));
        for (int i = 0; i < 12; i++)
            Box("EdgeStripe", staticRoot, new Vector3(shaftL - 0.08f, 0.05f, zMin + 0.4f + i * 0.35f + 0.175f), new Vector3(0.12f, 0.02f, 0.35f), (i & 1) == 0 ? hz1 : hz2);
        Sign("ShaftBottomSign", staticRoot, new Vector3(shaftL - 0.25f, 2.95f, XcutZ), Quaternion.Euler(0f, 90f, 0f), new Vector2(2.6f, 0.5f),
             new Color(0.0f, 0.45f, 0.2f), Color.white, "SHAFT BOTTOM  -  MAN RIDING CAGE", 1.35f, true, Color.white);
        Box("SignalBox", staticRoot, new Vector3(shaftL - 0.6f, 1.4f, zMax - 0.35f), new Vector3(0.4f, 0.5f, 0.2f), mYellow);
        Box("SignalButton", staticRoot, new Vector3(shaftL - 0.6f, 1.45f, zMax - 0.46f), new Vector3(0.08f, 0.08f, 0.03f), Glow(new Color(0.9f, 0.1f, 0.1f)));
        Light sbLight = PointLight("ShaftBottomLight", envRoot, new Vector3(shaftL - 0.8f, 3.0f, XcutZ), new Color(0.75f, 1f, 0.8f), 8f, 1.6f);
        dresser.Halo(envRoot, new Vector3(shaftL - 0.75f, 2.75f, XcutZ), sbLight, new Color(0.75f, 1f, 0.8f), glows, 0.3f, 1.1f, false);

        // The cage itself: deck, corner posts, lattice sides, roof, crosshead, drop gate, rope.
        cage = new GameObject("RescueCage").transform;
        cage.SetParent(envRoot, false);
        cage.position = new Vector3(ShaftX, 0f, XcutZ);
        Vector3 c = cage.position;
        Material cageMat = Lit(new Color(0.55f, 0.58f, 0.6f), null, 1f, 0.5f, 0.8f);
        Material cageDeck = Lit(new Color(0.22f, 0.23f, 0.24f), texRust, 2f, 0.3f, 0.6f);
        const float hx = 1.15f, hz = 1.35f, h = 2.6f;

        Box("CageDeck", cage, c + new Vector3(0f, 0.06f, 0f), new Vector3(hx * 2f, 0.12f, hz * 2f), cageDeck);
        Hardware("DeckTreads", cage, Vector3.up * 0.121f, mSteel);
        foreach (float side in new[] { -1f, 1f })
            Rod("SideBrace", cage, c + new Vector3(-hx, 0.19f, side * hz),
                c + new Vector3(hx, h - 0.1f, side * hz), 0.055f, cageMat);
        Box("CageRoof", cage, c + new Vector3(0f, h, 0f), new Vector3(hx * 2f, 0.08f, hz * 2f), cageDeck);
        Box("CageCrosshead", cage, c + new Vector3(0f, h + 0.3f, 0f), new Vector3(0.3f, 0.5f, hz * 2f), cageMat);
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Box("CagePost", cage, c + new Vector3(sx * hx, h * 0.5f, sz * hz), new Vector3(0.08f, h, 0.08f), cageMat);
        for (float z = -hz + 0.2f; z < hz; z += 0.22f)
            Box("BackBar", cage, c + new Vector3(hx, h * 0.5f, z), new Vector3(0.025f, h, 0.025f), cageMat);
        for (float x = -hx + 0.2f; x < hx; x += 0.22f)
        {
            Box("SideBarN", cage, c + new Vector3(x, h * 0.5f, hz), new Vector3(0.025f, h, 0.025f), cageMat);
            Box("SideBarS", cage, c + new Vector3(x, h * 0.5f, -hz), new Vector3(0.025f, h, 0.025f), cageMat);
        }
        foreach (float y in new[] { 0.9f, 1.8f })
        {
            Box("RailN", cage, c + new Vector3(0f, y, hz), new Vector3(hx * 2f, 0.04f, 0.04f), cageMat);
            Box("RailS", cage, c + new Vector3(0f, y, -hz), new Vector3(hx * 2f, 0.04f, 0.04f), cageMat);
            Box("RailBack", cage, c + new Vector3(hx, y, 0f), new Vector3(0.04f, 0.04f, hz * 2f), cageMat);
        }
        Material rubbed = Lit(new Color(0.44f, 0.45f, 0.43f), null, 1f, 0.69f, 0.72f);
        Rod("HandGrip", cage, c + new Vector3(hx - 0.12f, 1.45f, -hz * 0.78f),
            c + new Vector3(hx - 0.12f, 1.45f, hz * 0.78f), 0.052f, rubbed);
        Box("BoardingSill", cage, c + new Vector3(-hx + 0.06f, 0.124f, 0f),
            new Vector3(0.11f, 0.012f, hz * 1.92f), rubbed);
        foreach (float side in new[] { -1f, 1f })
        {
            Rod("GripBracket", cage, c + new Vector3(hx, 1.45f, side * hz * 0.72f),
                c + new Vector3(hx - 0.12f, 1.45f, side * hz * 0.72f), 0.034f, cageMat);
            foreach (float level in new[] { 0.22f, h - 0.22f })
            {
                float guideOffset = XcutHalfDepth - 0.12f;
                Box("GuideShoeArm", cage, c + new Vector3(0f, level, side * (hz + guideOffset) * 0.5f),
                    new Vector3(0.14f, 0.12f, guideOffset - hz), cageMat);
                foreach (float cheek in new[] { -0.087f, 0.087f })
                    Box("GuideShoeCheek", cage, c + new Vector3(cheek, level, side * guideOffset),
                        new Vector3(0.042f, 0.24f, 0.12f), mDarkMetal);
            }
        }
        Sign("CagePlate", cage, c + new Vector3(hx - 0.04f, 2.2f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector2(1.3f, 0.35f),
             new Color(0.9f, 0.7f, 0.05f), Color.black, "MAX 12 PERSONS  -  HOLD GRIP", 0.95f);
        Rod("HoistRope", cage, c + new Vector3(0f, h + 0.55f, 0f), c + new Vector3(0f, 44f, 0f), 0.06f, mDarkMetal);

        // Drop gate: lattice raised above the opening, slams down when the miner boards.
        cageGate = new GameObject("CageGate").transform;
        cageGate.SetParent(cage, false);
        cageGate.position = c + new Vector3(-hx, GateRaisedY, 0f);
        Vector3 g = cageGate.position;
        foreach (float side in new[] { -1f, 1f })
            foreach (float level in new[] { -0.9f, 0.9f })
            {
                Vector3 hub = g + new Vector3(0f, level, side * (hz - 0.055f));
                Rod("GateRoller", cageGate, hub - Vector3.right * 0.04f, hub + Vector3.right * 0.04f, 0.13f, rubbed);
            }
        for (float z = -hz + 0.12f; z < hz; z += 0.2f)
            Box("GateBar", cageGate, g + new Vector3(0f, 0f, z), new Vector3(0.025f, 2.1f, 0.025f), mYellow, Quaternion.Euler(18f, 0f, 0f));
        for (float z = -hz + 0.12f; z < hz; z += 0.2f)
            Box("GateBarX", cageGate, g + new Vector3(0f, 0f, z), new Vector3(0.025f, 2.1f, 0.025f), mYellow, Quaternion.Euler(-18f, 0f, 0f));
        Box("GateTop", cageGate, g + new Vector3(0f, 1.05f, 0f), new Vector3(0.06f, 0.06f, hz * 2f), mYellow);
        Box("GateBottom", cageGate, g + new Vector3(0f, -1.05f, 0f), new Vector3(0.06f, 0.06f, hz * 2f), mYellow);

        cageLight = PointLight("CageLamp", cage, c + new Vector3(0f, h - 0.15f, 0f), new Color(1f, 0.95f, 0.85f), 5f, 1.2f);
        Box("CageLampLens", cage, c + new Vector3(0f, h - 0.06f, 0f), new Vector3(0.3f, 0.03f, 0.2f), Glow(new Color(1f, 0.95f, 0.8f)));
    }

    // =====================================================================================
    //  PARTICLES
    // =====================================================================================
    Material GetParticleMaterial()
    {
        if (particleMat != null) return particleMat;
        // Sprites/Default renders in URP's unlit pass, supports vertex colour + alpha and is never stripped.
        Shader s = FindShader("Sprites/Default", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit");
        particleMat = Track(new Material(s));
        particleMat.mainTexture = sprSoft.texture;
        if (particleMat.HasProperty("_BaseMap")) particleMat.SetTexture("_BaseMap", sprSoft.texture);
        return particleMat;
    }

    ParticleSystem Particles(string name, Transform parent, Vector3 pos, Color start, Color end, float life, float speed,
                             Vector2 size, float rate, float gravity, ParticleSystemShapeType shapeType, Vector3 shapeScale,
                             int max, bool loop, float growth)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = shapeType == ParticleSystemShapeType.Box ? Quaternion.identity : Quaternion.Euler(-90f, 0f, 0f);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = loop;
        main.duration = loop ? 2f : 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = start;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;

        var em = ps.emission;
        em.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = shapeType;
        if (shapeType == ParticleSystemShapeType.Box)
        {
            shape.scale = shapeScale;
            shape.randomDirectionAmount = 1f;
        }
        else
        {
            shape.angle = 25f;
            shape.radius = 0.1f;
        }

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(start.a, 0.12f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, growth));

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 0.4f;

        ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = GetParticleMaterial();
        psr.sortMode = ParticleSystemSortMode.Distance;
        return ps;
    }

    // =====================================================================================
    //  UI TOOLKIT (procedural uGUI + TextMeshPro)
    // =====================================================================================
    RectTransform UIRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    Image UIImage(RectTransform rt, Sprite sprite, Color color, bool raycast = false)
    {
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null && sprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
        return img;
    }

    // Rounded glass panel with a hairline border.
    RectTransform UIPanel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color bg, bool raycast = false)
    {
        RectTransform rt = UIRect(name, parent, anchor, pivot, pos, size);
        UIImage(rt, sprRound, bg, raycast);
        RectTransform line = UIRect("Border", rt, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(line);
        UIImage(line, sprRoundLine, UILine);
        return rt;
    }

    TextMeshProUGUI UIText(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, string text,
                           float fontSize, Color color, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
    {
        RectTransform rt = UIRect(name, parent, anchor, pivot, pos, size);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.richText = true;
        return t;
    }

    Button UIButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bg, float fontSize,
                    out TextMeshProUGUI labelText)
    {
        RectTransform rt = UIRect(name, parent, anchor, new Vector2(0.5f, 0.5f), pos, size);
        Image img = UIImage(rt, sprRound, Color.white, true);
        Button b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock cb = b.colors;
        cb.normalColor = bg;
        cb.highlightedColor = Color.Lerp(bg, Color.white, 0.12f);
        cb.pressedColor = Color.Lerp(bg, Color.black, 0.25f);
        cb.selectedColor = bg;
        cb.disabledColor = new Color(bg.r, bg.g, bg.b, 0.35f);
        cb.fadeDuration = 0.06f;
        b.colors = cb;
        Navigation nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;

        RectTransform line = UIRect("Border", rt, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Stretch(line);
        UIImage(line, sprRoundLine, new Color(0.165f, 0.192f, 0.239f, 1f));   // #2A313D bevel
        AttachPressFx(b);

        labelText = UIText("Label", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(36f, 12f),
                           label, fontSize, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        labelText.enableAutoSizing = true;
        // Tight range: shrink enough to fit a narrow button, never to unreadable.
        labelText.fontSizeMin = Mathf.Max(16f, fontSize * 0.78f);
        labelText.fontSizeMax = fontSize;
        return b;
    }

    // Small coloured accent bar used on the left edge of HUD plates.
    void Accent(Transform parent, Color c, float width = 6f)
    {
        RectTransform a = UIRect("Accent", parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), Vector2.zero);
        a.anchorMin = new Vector2(0f, 0f);
        a.anchorMax = new Vector2(0f, 1f);
        a.offsetMin = new Vector2(10f, 16f);
        a.offsetMax = new Vector2(10f + width, -16f);
        UIImage(a, sprRound, c);
    }

    // =====================================================================================
    //  HUD
    // =====================================================================================
    void BuildHUD()
    {
        GameObject canvasObj = new GameObject("SimulationHUD");
        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        bool isPortrait = Screen.width < Screen.height;
        scaler.referenceResolution = isPortrait ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = isPortrait ? 0.5f : 1f;
        canvasObj.AddComponent<GraphicRaycaster>();
        Transform c = canvasObj.transform;
        Vector2 mid = new Vector2(0.5f, 0.5f);

        // Full-screen effect layers (outside the safe area so they cover the cutout too).
        RectTransform vig = UIRect("HypoxiaVignette", c, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(vig, -40f);
        vignette = UIImage(vig, sprVignette, new Color(0f, 0f, 0f, 0.55f));
        RectTransform dim = UIRect("HypoxiaDim", c, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(dim, -40f);
        hypoxiaDim = UIImage(dim, null, new Color(0.02f, 0f, 0f, 0f));
        RectTransform flash = UIRect("AlarmFlash", c, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(flash, -40f);
        alarmFlash = UIImage(flash, sprVignette, new Color(0.9f, 0.05f, 0.02f, 0f));

        // Safe-area root: respects camera cut-outs and gesture bars (Galaxy S24 FE etc.).
        safeRoot = UIRect("SafeArea", c, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(safeRoot);
        Transform s = safeRoot;

        // --- Row 1 (Top, Y = -20): Status plate on Top-Left (680 x 114) & Timer plate on Top-Right (280 x 114)
        RectTransform status = UIPanel("StatusPlate", s, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(680f, 114f), UIPanelBg);
        Accent(status, UIAmber);
        UIText("Org", status, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -10f), new Vector2(630f, 28f),
               "COALMINEVR  //  DGMS EVACUATION DRILL", 21f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        phaseText = UIText("Phase", status, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -38f), new Vector2(630f, 44f),
                           PhaseNames[0], 34f, UIAmber, TextAlignmentOptions.Left, FontStyles.Bold);
        phaseText.textWrappingMode = TextWrappingModes.NoWrap;
        phaseText.enableAutoSizing = true;
        phaseText.fontSizeMin = 27f;
        phaseText.fontSizeMax = 34f;
        phaseText.overflowMode = TextOverflowModes.Ellipsis;
        UIText("Trainee", status, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -82f), new Vector2(630f, 26f),
               "TRAINEE  " + traineeId + "   |   SEAM II  -  INTAKE DRIFT 3", 21f, UIMuted, TextAlignmentOptions.Left);

        RectTransform timer = UIPanel("TimerPlate", s, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(280f, 114f), UIPanelBg);
        UIText("TimerLabel", timer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(240f, 26f),
               "ELAPSED", 20f, UIMuted, TextAlignmentOptions.Center, FontStyles.Bold);
        timerText = UIText("Timer", timer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(240f, 68f),
                           "00:00", 50f, UITextCol, TextAlignmentOptions.Center, FontStyles.Bold);

        // --- Row 2 (Below Row 1, Y = -146): Objective strip spanning full safe width (980 x 86) centered
        RectTransform obj = UIPanel("ObjectiveStrip", s, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(980f, 86f), UIPanelBg);
        RectTransform chip = UIRect("ObjChip", obj, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(160f, 48f));
        UIImage(chip, sprRound, UIAmber);
        UIText("ObjChipText", chip, mid, mid, Vector2.zero, new Vector2(150f, 48f), "OBJECTIVE", 20f, new Color(0.08f, 0.06f, 0.02f), TextAlignmentOptions.Center, FontStyles.Bold);
        objectiveText = UIText("Objective", obj, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(188f, 0f), new Vector2(774f, 76f),
                               "", 27f, UITextCol, TextAlignmentOptions.Left);
        objectiveText.enableAutoSizing = true;
        objectiveText.fontSizeMin = 23f;
        objectiveText.fontSizeMax = 29f;

        // --- Row 3 (Y = -246): GasDetector compact panel on Top-Left (290 x 200) & OxygenGroup on Top-Right (650 x 104)
        RectTransform det = UIPanel("GasDetector", s, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -246f), new Vector2(290f, 200f), UIPanelBg);
        RectTransform dh = UIRect("DetHeader", det, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(274f, 38f));
        detHeader = UIImage(dh, sprRound, new Color(1f, 1f, 1f, 0.06f));
        UIText("DetTitle", dh, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(150f, 30f),
               "MULTI-GAS", 20f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        detStatusText = UIText("DetStatus", dh, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(110f, 30f),
                               "NORMAL", 22f, UIGreen, TextAlignmentOptions.Right, FontStyles.Bold);
        ch4Text = DetectorRow(det, "CH4", -54f, out _);
        coText = DetectorRow(det, "CO", -102f, out _);
        o2DetText = DetectorRow(det, "O2", -150f, out _);

        o2Group = UIPanel("OxygenGroup", s, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -246f), new Vector2(650f, 104f), UIPanelBg);
        o2Label = UIText("O2Label", o2Group, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(400f, 32f),
               "BREATHABLE AIR  -  HYPOXIA COUNTDOWN", 23f, new Color(1f, 0.55f, 0.5f), TextAlignmentOptions.Left, FontStyles.Bold);
        o2Text = UIText("O2Value", o2Group, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -8f), new Vector2(200f, 42f),
                        OxyTotal.ToString("0.0") + " s", 34f, UITextCol, TextAlignmentOptions.Right, FontStyles.Bold);
        RectTransform frame = UIRect("O2Frame", o2Group, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(610f, 26f));
        o2Frame = UIImage(frame, sprRound, new Color(1f, 1f, 1f, 0.08f));
        RectTransform fill = UIRect("O2Fill", frame, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = new Vector2(3f, 3f);
        fill.offsetMax = new Vector2(-3f, -3f);
        o2Fill = UIImage(fill, sprRound, UIRed);
        o2Group.gameObject.SetActive(false);

        // --- Reticle + focus label (centre)
        reticleRT = UIRect("Reticle", s, mid, mid, Vector2.zero, new Vector2(34f, 34f));
        reticleRing = UIImage(reticleRT, sprRing, new Color(1f, 1f, 1f, 0.35f));
        RectTransform dot = UIRect("Dot", reticleRT, mid, mid, Vector2.zero, new Vector2(7f, 7f));
        reticleDot = UIImage(dot, sprCircle, new Color(1f, 1f, 1f, 0.8f));
        focusLabel = UIText("FocusLabel", s, mid, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(840f, 96f), "",
                            31f, UITextCol, TextAlignmentOptions.Center, FontStyles.Bold);

        // --- Context action button (bottom-right, thumb reach)
        actionButton = UIButton("ActionButton", s, new Vector2(1f, 0f), new Vector2(-210f, 150f), new Vector2(320f, 112f), "INSPECT",
                                new Color(0.86f, 0.58f, 0.04f, 0.95f), 29f, out actionLabel);
        actionLabel.color = new Color(0.08f, 0.06f, 0.02f);
        actionButton.onClick.AddListener(() => { if (focused != null) UseInteractable(focused); });
        actionButton.gameObject.SetActive(false);

        // --- WEAR MASK button: shown during the gas leak so the miner can don the self-rescuer
        //     from anywhere (belt-worn unit). Built halo-first so the glow renders BEHIND the
        //     button, then both are pulsed from UpdateCriticalPulse().
        RectTransform haloRT = UIRect("WearMaskHalo", s, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                                      new Vector2(-210f, 290f), new Vector2(392f, 176f));
        maskHalo = UIImage(haloRT, sprRound, new Color(0.22f, 0.95f, 0.48f, 0f));
        haloRT.gameObject.SetActive(false);

        maskButton = UIButton("WearMaskButton", s, new Vector2(1f, 0f), new Vector2(-210f, 290f), new Vector2(320f, 112f), "WEAR MASK",
                              maskBtnBase, 30f, out maskLabel);
        maskLabel.color = Color.white;
        maskBtnImg = maskButton.targetGraphic as Image;
        // UpdateCriticalPulse() owns this button's tint, so disable the built-in colour
        // transition: the two writing to targetGraphic.color would fight each other.
        maskButton.transition = Selectable.Transition.None;
        maskButton.onClick.AddListener(() => { if (phase == Phase.ToxicGas && gasArmed && !maskOn && !decisionOpen && !debriefOpen) OnSelfRescuer(); });
        maskButton.gameObject.SetActive(false);

        // --- Floating joystick (bottom-left), drawn on a bottom-left pivot layer.
        RectTransform joyLayer = UIRect("JoystickLayer", s, mid, Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(joyLayer);
        joyLayer.pivot = Vector2.zero;
        joyLayerRT = joyLayer;
        joyBaseRT = UIRect("JoyBase", joyLayer, Vector2.zero, mid, joyRestPos, new Vector2(joystickRadius * 2.2f, joystickRadius * 2.2f));
        joyBase = UIImage(joyBaseRT, sprRing, new Color(1f, 1f, 1f, 0.22f));
        RectTransform joyFill = UIRect("JoyBaseFill", joyBaseRT, mid, mid, Vector2.zero, new Vector2(joystickRadius * 2.1f, joystickRadius * 2.1f));
        UIImage(joyFill, sprCircle, new Color(0f, 0f, 0f, 0.22f));
        joyKnobRT = UIRect("JoyKnob", joyLayer, Vector2.zero, mid, joyRestPos, new Vector2(104f, 104f));
        joyKnob = UIImage(joyKnobRT, sprCircle, new Color(1f, 1f, 1f, 0.35f));

        // --- Toast + control hints (bottom-centre)
        toastRT = UIPanel("Toast", s, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(960f, 88f), new Color(0.05f, 0.05f, 0.06f, 0.88f));
        toastBg = toastRT.GetComponent<Image>();
        toastText = UIText("ToastText", toastRT, mid, mid, Vector2.zero, new Vector2(920f, 80f), "", 31f, UITextCol, TextAlignmentOptions.Center, FontStyles.Bold);
        toastRT.gameObject.SetActive(false);

        hintText = UIText("Hints", s, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(1300f, 54f),
            "LEFT THUMB: WALK   |   RIGHT THUMB: LOOK  -  TAP TO INTERACT   |   PC: WASD + MOUSE, F TO INTERACT",
            21f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center, FontStyles.Bold);

        // Fade layer for scene transitions (on top of everything but non-blocking).
        RectTransform fade = UIRect("Fade", c, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(fade, -40f);
        fadeImg = UIImage(fade, null, new Color(0f, 0f, 0f, 0f));
        fadeImg.transform.SetAsLastSibling();

        UpdateCanvasLayout(true);
    }

    TextMeshProUGUI DetectorRow(Transform det, string gas, float y, out TextMeshProUGUI label)
    {
        label = UIText(gas + "Label", det, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, y), new Vector2(100f, 36f),
                       gas, 26f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        RectTransform sep = UIRect(gas + "Sep", det, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 38f), new Vector2(262f, 2f));
        UIImage(sep, null, new Color(1f, 1f, 1f, 0.05f));
        return UIText(gas + "Value", det, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, y), new Vector2(150f, 36f),
                      "--", 30f, UITextCol, TextAlignmentOptions.Right, FontStyles.Bold);
    }

    void UpdateCanvasLayout(bool force = false)
    {
        if (safeRoot == null || scaler == null) return;
        Rect sa = Screen.safeArea;
        Vector2Int scr = new Vector2Int(Screen.width, Screen.height);
        if (!force && sa == lastSafeArea && scr == lastScreen) return;
        lastSafeArea = sa;
        lastScreen = scr;
        if (scr.x <= 0 || scr.y <= 0) return;

        safeRoot.anchorMin = new Vector2(sa.xMin / scr.x, sa.yMin / scr.y);
        safeRoot.anchorMax = new Vector2(sa.xMax / scr.x, sa.yMax / scr.y);
        safeRoot.offsetMin = Vector2.zero;
        safeRoot.offsetMax = Vector2.zero;
        ApplyARScanSafeArea();

        bool isPortrait = scr.x < scr.y;
        if (isPortrait)
        {
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
        }
        else
        {
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
        }
    }

    void SetPhase(Phase p)
    {
        phase = p;
        if (phaseText != null) phaseText.text = PhaseNames[(int)p];
        if (BackendSync.Instance != null)
            BackendSync.Instance.LogEvent(PhaseNames[(int)p], "phase", "Phase entered: " + PhaseNames[(int)p]);
    }

    void SetObjective(string text)
    {
        if (objectiveText != null) objectiveText.text = text;
    }

    // Immediate toast: replaces whatever is on screen and drops anything queued behind it.
    void ShowToast(string message, float seconds = 2.6f, Color? accent = null)
    {
        toastQueue.Clear();
        DisplayToast(message, seconds, accent ?? UITextCol);
    }

    // Follow-up toast: shown once the current one has finished, so two messages raised in
    // the same frame (e.g. METHANE ALARM then TAP WEAR MASK) are both read in order.
    void QueueToast(string message, float seconds = 2.6f, Color? accent = null)
    {
        Color c = accent ?? UITextCol;
        if (toastText == null) return;
        if (toastTimer > 0f && toastRT.gameObject.activeSelf)
            toastQueue.Enqueue(new PendingToast { text = message, seconds = seconds, color = c });
        else DisplayToast(message, seconds, c);
    }

    void DisplayToast(string message, float seconds, Color color)
    {
        if (toastText == null) return;
        toastText.text = message;
        toastText.color = color;
        toastTimer = seconds;
        toastRT.gameObject.SetActive(true);
    }

    // Full-screen tinted flash for critical transitions (paired with a sound + haptic at each call site).
    private Image feedbackFlash;
    private Coroutine feedbackFlashCo;

    void PulseAlarm(Color c, float alpha, float seconds)
    {
        if (canvas == null) return;
        if (feedbackFlash == null)
        {
            RectTransform rt = UIRect("FeedbackFlash", canvas.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(rt);
            feedbackFlash = UIImage(rt, null, Color.clear);
            feedbackFlash.raycastTarget = false;
        }
        feedbackFlash.transform.SetAsLastSibling();
        if (feedbackFlashCo != null) StopCoroutine(feedbackFlashCo);
        feedbackFlashCo = StartCoroutine(PulseAlarmRoutine(c, alpha, seconds));
    }

    IEnumerator PulseAlarmRoutine(Color c, float alpha, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / seconds;
            // Sinusoidal shimmer on top of the decay: reads as an alarm strobe, not a camera flash.
            float pulse = 0.75f + 0.25f * Mathf.Sin(t * 22f);
            feedbackFlash.color = new Color(c.r, c.g, c.b, alpha * k * k * pulse);
            yield return null;
        }
        feedbackFlash.color = Color.clear;
        feedbackFlashCo = null;
    }

    // 0.96x press-down + spring-back on every HUD button (EventTrigger, no extra MonoBehaviours).
    void AttachPressFx(Selectable sel)
    {
        PressFx fx = new PressFx { rt = (RectTransform)sel.transform, sel = sel };
        pressFx.Add(fx);
        EventTrigger et = sel.gameObject.AddComponent<EventTrigger>();
        AddPressTrigger(et, EventTriggerType.PointerDown, _ => { if (fx.sel != null && fx.sel.IsInteractable()) fx.down = true; });
        AddPressTrigger(et, EventTriggerType.PointerUp, _ => fx.down = false);
        AddPressTrigger(et, EventTriggerType.PointerExit, _ => fx.down = false);
    }

    static void AddPressTrigger(EventTrigger et, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> cb)
    {
        EventTrigger.Entry e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(cb);
        et.triggers.Add(e);
    }

    // Current press factor for a button (1 when idle). The pulsing critical buttons multiply it in.
    float PressScale(Selectable sel)
    {
        for (int i = 0; i < pressFx.Count; i++) if (pressFx[i].sel == sel) return pressFx[i].k;
        return 1f;
    }

    void UpdatePressFx(float dt)
    {
        dt = Mathf.Min(dt, 0.05f);
        for (int i = pressFx.Count - 1; i >= 0; i--)
        {
            PressFx fx = pressFx[i];
            if (fx.rt == null) { pressFx.RemoveAt(i); continue; }
            if (!fx.rt.gameObject.activeInHierarchy) { fx.down = false; fx.k = 1f; fx.v = 0f; continue; }
            float target = fx.down ? 0.96f : 1f;
            fx.v += (target - fx.k) * 340f * dt;
            fx.v *= Mathf.Exp(-20f * dt);
            fx.k += fx.v * dt;
            if (!fx.down && Mathf.Abs(fx.k - 1f) < 0.0005f && Mathf.Abs(fx.v) < 0.001f) { fx.k = 1f; fx.v = 0f; }
            // The mask / action buttons are scaled by UpdateCriticalPulse(), which folds this factor in.
            if (fx.sel == maskButton || fx.sel == actionButton) continue;
            fx.rt.localScale = new Vector3(fx.k, fx.k, 1f);
        }
    }

    static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    // =====================================================================================
    //  TACTICAL DECISION CARD
    // =====================================================================================
    void HazardStripe(Transform parent, float inset)
    {
        RectTransform st = UIRect("HazardStripe", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
        st.anchorMin = new Vector2(0f, 1f);
        st.anchorMax = new Vector2(1f, 1f);
        st.offsetMin = new Vector2(inset, -14f);
        st.offsetMax = new Vector2(-inset, 0f);
        Image img = UIImage(st, sprStripes, UIAmber);
        img.type = Image.Type.Tiled;
        img.pixelsPerUnitMultiplier = 2f;
    }

    Button OptionButton(string name, Transform parent, float y, string letter, out TextMeshProUGUI label)
    {
        Button b = UIButton(name, parent, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(900f, 160f), "",
                            new Color(0.13f, 0.15f, 0.18f, 1f), 30f, out label);
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(122f, 10f);
        lrt.offsetMax = new Vector2(-24f, -10f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.fontStyle = FontStyles.Normal;
        label.enableAutoSizing = true;
        label.fontSizeMin = 25f;
        label.fontSizeMax = 30f;
        label.lineSpacing = 4f;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;

        RectTransform badge = UIRect("Badge", b.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(78f, 78f));
        UIImage(badge, sprRound, UIAmber);
        UIText("Letter", badge, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f), letter,
               34f, new Color(0.08f, 0.06f, 0.02f), TextAlignmentOptions.Center, FontStyles.Bold);
        return b;
    }

    void BuildDecisionCard()
    {
        Vector2 mid = new Vector2(0.5f, 0.5f), top = new Vector2(0.5f, 1f);
        RectTransform backdrop = UIRect("DecisionCard", canvas.transform, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(backdrop, -40f);
        UIImage(backdrop, null, new Color(0f, 0f, 0f, 0.55f), true);
        cardRoot = backdrop.gameObject;

        RectTransform panel = UIPanel("CardPanel", backdrop, mid, mid, new Vector2(0f, 0f), new Vector2(980f, 920f), UIPanelSolid, true);
        HazardStripe(panel, 18f);

        cardStep = UIText("Step", panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -26f), new Vector2(690f, 38f),
                          "", 25f, UIAmber, TextAlignmentOptions.Left, FontStyles.Bold);
        cardTimerText = UIText("TimerText", panel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -20f), new Vector2(200f, 44f),
                               "", 32f, UITextCol, TextAlignmentOptions.Right, FontStyles.Bold);
        cardTitle = UIText("Title", panel, top, top, new Vector2(0f, -70f), new Vector2(900f, 80f), "", 44f, UITextCol, TextAlignmentOptions.Left, FontStyles.Bold);
        cardTitle.enableAutoSizing = true;
        cardTitle.fontSizeMin = 34f;
        cardTitle.fontSizeMax = 44f;

        // Question view
        cardQuestionGroup = UIRect("QuestionGroup", panel, mid, mid, Vector2.zero, Vector2.zero).gameObject;
        Stretch((RectTransform)cardQuestionGroup.transform);
        Transform q = cardQuestionGroup.transform;
        cardBody = UIText("Scenario", q, top, top, new Vector2(0f, -156f), new Vector2(900f, 240f), "", 30f, new Color(0.82f, 0.84f, 0.87f), TextAlignmentOptions.TopLeft);
        cardBody.enableAutoSizing = true;
        cardBody.fontSizeMin = 26f;
        cardBody.fontSizeMax = 30f;
        cardBody.lineSpacing = 7f;
        RectTransform tf = UIRect("TimerFrame", q, top, top, new Vector2(0f, -404f), new Vector2(900f, 12f));
        UIImage(tf, sprRound, new Color(1f, 1f, 1f, 0.07f));
        RectTransform tfill = UIRect("TimerFill", tf, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Stretch(tfill);
        cardTimerFill = UIImage(tfill, sprRound, UIAmber);
        optA = OptionButton("OptionA", q, -480f, "A", out optAText);
        optB = OptionButton("OptionB", q, -656f, "B", out optBText);

        // Feedback view
        cardFeedbackGroup = UIRect("FeedbackGroup", panel, mid, mid, Vector2.zero, Vector2.zero).gameObject;
        Stretch((RectTransform)cardFeedbackGroup.transform);
        Transform f = cardFeedbackGroup.transform;
        RectTransform banner = UIRect("ResultBanner", f, top, top, new Vector2(0f, -152f), new Vector2(900f, 84f));
        cardResultBanner = UIImage(banner, sprRound, UIGreen);
        cardResultText = UIText("ResultText", banner, mid, mid, Vector2.zero, new Vector2(860f, 76f), "", 32f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        cardExplainText = UIText("Explain", f, top, top, new Vector2(0f, -258f), new Vector2(900f, 348f), "", 29f, new Color(0.88f, 0.9f, 0.93f), TextAlignmentOptions.TopLeft);
        cardExplainText.enableAutoSizing = true;
        cardExplainText.fontSizeMin = 25f;
        cardExplainText.fontSizeMax = 29f;
        cardExplainText.lineSpacing = 7f;
        RectTransform refBox = UIPanel("RefBox", f, top, top, new Vector2(0f, -626f), new Vector2(900f, 84f), new Color(1f, 1f, 1f, 0.04f));
        cardRefText = UIText("Ref", refBox, mid, mid, Vector2.zero, new Vector2(860f, 78f), "", 22f, UIMuted, TextAlignmentOptions.Left, FontStyles.Italic);
        cardRefText.enableAutoSizing = true;
        cardRefText.fontSizeMin = 18f;
        cardRefText.fontSizeMax = 22f;
        cardContinue = UIButton("Continue", f, top, new Vector2(0f, -780f), new Vector2(540f, 108f), "CONTINUE", new Color(0.12f, 0.45f, 0.28f, 1f), 30f, out _);

        cardRoot.SetActive(false);
    }

    // =====================================================================================
    //  DGMS DEBRIEF CERTIFICATE
    // =====================================================================================
    void BuildDebrief()
    {
        Vector2 mid = new Vector2(0.5f, 0.5f), tl = new Vector2(0f, 1f);
        RectTransform backdrop = UIRect("DebriefCertificate", canvas.transform, mid, mid, Vector2.zero, Vector2.zero);
        Stretch(backdrop, -40f);
        UIImage(backdrop, null, new Color(0.015f, 0.016f, 0.02f, 0.94f), true);
        debriefRoot = backdrop.gameObject;

        RectTransform panel = UIPanel("CertPanel", backdrop, mid, mid, Vector2.zero, new Vector2(1000f, 1000f), UIPanelSolid, true);
        HazardStripe(panel, 18f);

        UIText("Org", panel, tl, tl, new Vector2(40f, -36f), new Vector2(620f, 28f),
               "DIRECTORATE GENERAL OF MINES SAFETY  -  EMERGENCY EVACUATION DRILL", 20f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        UIText("Title", panel, tl, tl, new Vector2(40f, -64f), new Vector2(620f, 80f),
               "DGMS COMPETENCY ASSESSMENT CERTIFICATE", 34f, UIAmber, TextAlignmentOptions.Left, FontStyles.Bold);
        dbMeta = UIText("Meta", panel, tl, tl, new Vector2(40f, -150f), new Vector2(620f, 64f), "", 21f, UIMuted, TextAlignmentOptions.Left);

        RectTransform stamp = UIRect("Stamp", panel, new Vector2(1f, 1f), mid, new Vector2(-160f, -94f), new Vector2(300f, 114f));
        stamp.localRotation = Quaternion.Euler(0f, 0f, 5f);
        dbStampFrame = UIImage(stamp, sprRoundLine, UIGreen);
        RectTransform stampInner = UIRect("StampInner", stamp, mid, mid, Vector2.zero, new Vector2(284f, 98f));
        UIImage(stampInner, sprRoundLine, new Color(1f, 1f, 1f, 0.25f));
        dbStamp = UIText("StampText", stamp, mid, mid, Vector2.zero, new Vector2(280f, 96f), "", 44f, UIGreen, TextAlignmentOptions.Center, FontStyles.Bold);
        dbStamp.enableAutoSizing = true;
        dbStamp.fontSizeMin = 26f;
        dbStamp.fontSizeMax = 44f;

        string[] tileNames = { "ESCAPE TIME", "DECISIONS", "SAFETY SCORE", "O2 RESERVE" };
        TextMeshProUGUI[] tileVals = new TextMeshProUGUI[4];
        float tileW = 220f, tileGap = 13.3f, startX = 40f;
        for (int i = 0; i < 4; i++)
        {
            RectTransform tile = UIPanel("Tile" + i, panel, tl, tl, new Vector2(startX + i * (tileW + tileGap), -182f), new Vector2(tileW, 116f), new Color(1f, 1f, 1f, 0.04f));
            UIText("TileLabel", tile, tl, tl, new Vector2(14f, -12f), new Vector2(192f, 26f), tileNames[i], 19f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            tileVals[i] = UIText("TileValue", tile, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 10f), new Vector2(192f, 66f), "--",
                                 50f, UITextCol, TextAlignmentOptions.Left, FontStyles.Bold);
        }
        dbTime = tileVals[0]; dbDecisions = tileVals[1]; dbScore = tileVals[2]; dbO2 = tileVals[3];

        UIText("TableHeader", panel, tl, tl, new Vector2(40f, -314f), new Vector2(800f, 32f), "COMPETENCY ASSESSMENT", 21f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        for (int i = 0; i < TotalDecisions; i++)
        {
            RectTransform row = UIPanel("Row" + i, panel, tl, tl, new Vector2(40f, -352f - i * 82f), new Vector2(920f, 74f), new Color(1f, 1f, 1f, 0.03f));
            RectTransform chipRt = UIRect("Chip", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(8f, 46f));
            dbRowChip[i] = UIImage(chipRt, sprRound, UIMuted);
            UIText("Code", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(50f, 44f), comps[i].code, 21f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
            UIText("Title", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(90f, 0f), new Vector2(296f, 56f), comps[i].title, 24f, UITextCol, TextAlignmentOptions.Left, FontStyles.Bold);
            dbRowNote[i] = UIText("Note", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(398f, 0f), new Vector2(338f, 64f), "", 22f, UIMuted, TextAlignmentOptions.Left);
            dbRowNote[i].enableAutoSizing = true;
            dbRowNote[i].fontSizeMin = 19f;
            dbRowNote[i].fontSizeMax = 22f;
            dbRowStatus[i] = UIText("Status", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(156f, 44f), "", 22f, UIMuted, TextAlignmentOptions.Right, FontStyles.Bold);
        }

        dbOutcome = UIText("Outcome", panel, tl, tl, new Vector2(40f, -694f), new Vector2(920f, 70f), "", 23f, UITextCol, TextAlignmentOptions.Left);
        dbOutcome.enableAutoSizing = true;
        dbOutcome.fontSizeMin = 20f;
        dbOutcome.fontSizeMax = 23f;
        // Offline / cloud sync status pill.
        dbSyncPill = UIPanel("SyncPill", panel, tl, tl, new Vector2(40f, -768f), new Vector2(920f, 50f), new Color(1f, 1f, 1f, 0.05f));
        RectTransform ledRt = UIRect("SyncLed", dbSyncPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(16f, 16f));
        dbSyncLed = UIImage(ledRt, sprCircle, UIAmber);
        dbSync = UIText("Sync", dbSyncPill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(860f, 40f), "", 20f, UIMuted, TextAlignmentOptions.Left, FontStyles.Bold);
        dbSync.enableAutoSizing = true;
        dbSync.fontSizeMin = 16f;
        dbSync.fontSizeMax = 20f;

        // The telemetry pill doubles as a one-tap PDF report link on the certificate.
        Button reportBtn = dbSyncPill.gameObject.AddComponent<Button>();
        reportBtn.targetGraphic = dbSyncPill.GetComponent<Image>();
        reportBtn.transition = Selectable.Transition.None;
        reportBtn.onClick.AddListener(OpenSessionReport);

        // Large, glove-friendly actions (>= 48 dp).
        Button retry = UIButton("RetryBtn", panel, new Vector2(0.5f, 1f), new Vector2(-235f, -880f), new Vector2(440f, 112f), "RETRY DRILL",
                                new Color(0.075f, 0.36f, 0.52f, 1f), 28f, out _);
        retry.onClick.AddListener(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
        Button ret = UIButton("ReturnBtn", panel, new Vector2(0.5f, 1f), new Vector2(235f, -880f), new Vector2(440f, 112f), "RETURN TO DISPATCH",
                              new Color(0.10f, 0.48f, 0.27f, 1f), 28f, out _);
        ret.onClick.AddListener(SaveAndReturn);

        debriefRoot.SetActive(false);
    }

    // =====================================================================================
    //  INPUT (New Input System: Touchscreen multi-touch, Pointer, Keyboard, Gyroscope)
    // =====================================================================================
    private bool moving;

    void HandleInput(float dt)
    {
        moveVec = Vector2.zero;

        // While the trainee is still scanning for the marker, ignore gameplay input.
        if (arMarkerMode && !arAnchored) return;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            // F12 is handled in exactly one place: the UNITY_EDITOR OnGUI() developer panel.
            // Toggling showDebugPanel here as well flipped it twice per key press, so the
            // panel could never be opened (and, with the scene defaulting it to on, closed).
            float fwd = 0f, strafe = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) fwd += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) fwd -= 1f;
            if (kb.dKey.isPressed) strafe += 1f;
            if (kb.aKey.isPressed) strafe -= 1f;
            if (!arRigBuilt)
            {
                if (kb.rightArrowKey.isPressed || kb.eKey.isPressed) yaw += 95f * dt;
                if (kb.leftArrowKey.isPressed || kb.qKey.isPressed) yaw -= 95f * dt;
            }
            moveVec += new Vector2(strafe, fwd);
            if ((kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && focused != null)
                UseInteractable(focused);
        }

        Touchscreen ts = Touchscreen.current;
        if (ts != null) HandleTouches(ts);

        // Mouse / pen through the generic Pointer device (touch is handled above with multi-touch).
        Pointer p = Pointer.current;
        if (p != null && !(p is Touchscreen)) HandlePointer(p);

        if (!arRigBuilt && useGyro && gyro != null && gyro.enabled) ApplyGyro(dt);

        moving = moveVec.sqrMagnitude > 0.0004f;
        if (moving)
        {
            moveVec = Vector2.ClampMagnitude(moveVec, 1f);
            float speed = (phase == Phase.ToxicGas && !maskOn) ? hypoxiaWalkSpeed : walkSpeed;
            Quaternion yr = Quaternion.Euler(0f, yaw, 0f);
            Vector3 delta = (yr * Vector3.forward * moveVec.y + yr * Vector3.right * moveVec.x) * speed * dt;

            if (arRigBuilt && arAnchored)
            {
                // Anchored: the world slides under the camera (physical walking already
                // moves the camera via TrackedPoseDriver); joystick pans the mine instead,
                // clamped to the active phase gates so joystick movement matches classic mode.
                Vector3 mineDelta = envRoot != null ? envRoot.InverseTransformVector(delta) : delta;
                Vector3 desiredBase = basePos + mineDelta;
                Vector3 clampedBase = ClampToWalkable(desiredBase);
                if (basePos.z > maxZ && mineDelta.z <= 0f) clampedBase.z = desiredBase.z;
                if (basePos.z < minZ && mineDelta.z >= 0f) clampedBase.z = desiredBase.z;
                Vector3 allowedMineDelta = clampedBase - basePos;
                Vector3 allowedWorldDelta = envRoot != null ? envRoot.TransformVector(allowedMineDelta) : allowedMineDelta;
                arWorldDrift -= allowedWorldDelta;
                // Keep the slide bounded so the trainee can't push the mine infinitely far.
                arWorldDrift = Vector3.ClampMagnitude(arWorldDrift, 60f);
                bobPhase += dt * speed * 3.4f * moveVec.magnitude;
            }
            else
            {
                basePos = ClampToWalkable(basePos + delta);
                bobPhase += dt * speed * 3.4f * moveVec.magnitude;
            }
        }
    }

    void HandleTouches(Touchscreen ts)
    {
        bool joySeen = false, lookSeen = false;
        float lookScale = touchLookSensitivity * (1080f / Mathf.Max(1, Screen.height));
        float tapSlop = 16f * Mathf.Max(1f, Screen.dpi / 160f);

        foreach (TouchControl t in ts.touches)
        {
            UnityEngine.InputSystem.TouchPhase ph = t.phase.ReadValue();
            if (ph == UnityEngine.InputSystem.TouchPhase.None) continue;
            int id = t.touchId.ReadValue();
            Vector2 pos = t.position.ReadValue();
            bool ended = ph == UnityEngine.InputSystem.TouchPhase.Ended || ph == UnityEngine.InputSystem.TouchPhase.Canceled;

            if (ph == UnityEngine.InputSystem.TouchPhase.Began && id != joyTouchId && id != lookTouchId)
            {
                if (IsOverUI(pos)) continue;
                if (pos.x < Screen.width * 0.55f && pos.y < Screen.height * 0.45f && joyTouchId < 0)
                {
                    joyTouchId = id;
                    joyOrigin = pos;
                    joyCurrent = pos;
                }
                else if (lookTouchId < 0)
                {
                    lookTouchId = id;
                    lookStart = lookLast = pos;
                    lookStartTime = Time.time;
                    lookDragged = false;
                }
            }

            if (id == joyTouchId)
            {
                joyCurrent = pos;
                if (ended) joyTouchId = -1; else joySeen = true;
            }
            else if (id == lookTouchId)
            {
                if (!ended)
                {
                    lookSeen = true;
                    if (!lookDragged && (pos - lookStart).magnitude > tapSlop)
                    {
                        lookDragged = true;
                        if (autoLevelRoutine != null) { StopCoroutine(autoLevelRoutine); autoLevelRoutine = null; }
                    }
                    if (lookDragged)
                    {
                        Vector2 d = pos - lookLast;
                        // Physical look is owned by the AR TrackedPoseDriver; only apply
                        // touch look in classic mode or while still scanning for the marker.
                        if (!arRigBuilt)
                        {
                            yaw += d.x * lookScale;
                            pitch -= d.y * lookScale * 0.65f;
                        }
                    }
                    lookLast = pos;
                }
                else
                {
                    if (!lookDragged && Time.time - lookStartTime < 0.4f) TryInteractAt(pos);
                    lookTouchId = -1;
                }
            }
        }
        if (!joySeen) joyTouchId = -1;
        if (!lookSeen && lookTouchId >= 0) lookTouchId = -1;

        if (joyTouchId >= 0)
        {
            float radiusPx = joystickRadius * (canvas != null ? canvas.scaleFactor : 1f);
            Vector2 v = Vector2.ClampMagnitude((joyCurrent - joyOrigin) / Mathf.Max(1f, radiusPx), 1f);
            if (v.magnitude < 0.12f) v = Vector2.zero;
            moveVec += v;
        }
    }

    void HandlePointer(Pointer p)
    {
        Vector2 pos = p.position.ReadValue();
        if (p.press.wasPressedThisFrame)
        {
            if (IsOverUI(pos)) return;
            mouseHeld = true;
            mouseDragged = false;
            mouseStart = mouseLast = pos;
            mouseStartTime = Time.time;
        }
        else if (mouseHeld && p.press.isPressed)
        {
            if (!mouseDragged && (pos - mouseStart).magnitude > 6f) mouseDragged = true;
            if (mouseDragged)
            {
                Vector2 d = pos - mouseLast;
                if (!arRigBuilt)
                {
                    yaw += d.x * mouseLookSensitivity;
                    pitch -= d.y * mouseLookSensitivity;
                }
            }
            mouseLast = pos;
        }
        if (mouseHeld && p.press.wasReleasedThisFrame)
        {
            mouseHeld = false;
            if (!mouseDragged && Time.time - mouseStartTime < 0.5f) TryInteractAt(pos);
        }
    }

    // Angular velocity is in device space; remap to screen axes for the current orientation.
    void ApplyGyro(float dt)
    {
        Vector3 r = gyro.angularVelocity.ReadValue();
        if (r.sqrMagnitude < 0.0009f) return;
        float k = Mathf.Rad2Deg * dt * gyroSensitivity;
        switch (Screen.orientation)
        {
            case ScreenOrientation.LandscapeLeft:
                yaw += -r.x * k; pitch += r.y * k; break;
            case ScreenOrientation.LandscapeRight:
                yaw += r.x * k; pitch += -r.y * k; break;
            case ScreenOrientation.PortraitUpsideDown:
                yaw += r.y * k; pitch += r.x * k; break;
            default:
                yaw += -r.y * k; pitch += -r.x * k; break;
        }
    }

    void ReleaseInput()
    {
        joyTouchId = -1;
        lookTouchId = -1;
        mouseHeld = false;
        moveVec = Vector2.zero;
        moving = false;
    }

    bool IsOverUI(Vector2 screenPos)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        PointerEventData ped = new PointerEventData(es) { position = screenPos };
        uiHits.Clear();
        es.RaycastAll(ped, uiHits);
        return uiHits.Count > 0;
    }

    void HandleBackButton()
    {
        Keyboard kb = Keyboard.current;  // Android BACK is delivered as Escape by the Input System
        if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
        if (Time.unscaledTime - lastBackPress < 2f)
        {
            if (BackendSync.Instance != null && !debriefOpen)
                BackendSync.Instance.AbandonSession("Exited via BACK before completing the drill.",
                                                    CorrectDecisions(), TotalDecisions, elapsed);
            ReturnToMenu();
        }
        else
        {
            lastBackPress = Time.unscaledTime;
            ShowToast("Press BACK again to exit to Main Menu", 2f, UIAmber);
        }
    }

    // Right-hand walking limit. It eases in over one metre at both ends of the conveyor.
    float WalkMaxX(float z)
    {
        float gap = Mathf.Max(ConveyorStartZ - 0.3f - z, z - ConveyorEndZ - 0.3f);
        float limit = Mathf.Lerp(ConveyorWalkMaxX, WalkHalfWidth, gap);
        // Anchored AR: the trainee may already stand further right, so never push them sideways.
        return arAnchored ? Mathf.Clamp(basePos.x, limit, WalkHalfWidth) : limit;
    }

    Vector3 ClampToWalkable(Vector3 p)
    {
        if (cageEntered) return basePos;
        p.z = Mathf.Clamp(p.z, minZ, maxZ);
        float xcutNear = XcutZ - XcutHalfDepth + 0.65f, xcutFar = XcutZ + XcutHalfDepth - 0.7f;
        if (p.z < xcutNear) p.x = Mathf.Clamp(p.x, -WalkHalfWidth, WalkMaxX(p.z));
        else
        {
            p.x = Mathf.Clamp(p.x, XcutMinX + 1.4f, ShaftX + 0.7f);
            p.z = Mathf.Min(p.z, xcutFar);
        }
        if (Mathf.Abs(p.x) > WalkHalfWidth) p.z = Mathf.Clamp(p.z, xcutNear, xcutFar);
        return p;
    }

    private Coroutine autoLevelRoutine;
    void SmoothAutoLevelPitch(float duration = 0.5f)
    {
        if (autoLevelRoutine != null) StopCoroutine(autoLevelRoutine);
        autoLevelRoutine = StartCoroutine(AutoLevelPitchRoutine(duration));
    }

    IEnumerator AutoLevelPitchRoutine(float duration)
    {
        float t = 0f;
        float p0 = pitch;
        while (t < duration)
        {
            t += Time.deltaTime;
            pitch = Mathf.Lerp(p0, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration)));
            yield return null;
        }
        pitch = 0f;
        autoLevelRoutine = null;
    }

    void ApplyCamera(float dt)
    {
        // In AR marker mode the Input System TrackedPoseDriver owns the camera pose
        // (physical walking + phone orientation); never overwrite it from here.
        if (arRigBuilt) return;

        pitch = Mathf.Clamp(pitch, -45f, 45f);
        float hyp = HypoxiaLevel();
        float roll = Mathf.Sin(Time.time * 0.9f) * hyp * 5f;
        cam.transform.rotation = Quaternion.Euler(pitch, yaw, roll);

        shake = Mathf.MoveTowards(shake, 0f, dt * 0.3f);
        Vector3 bob = moving ? new Vector3(Mathf.Cos(bobPhase * 0.5f) * 0.018f, Mathf.Sin(bobPhase) * 0.032f, 0f) : Vector3.zero;
        Vector3 sh = Random.insideUnitSphere * (shake + hyp * 0.02f);
        cam.transform.position = basePos + Vector3.up * heightOffset + Quaternion.Euler(0f, yaw, 0f) * bob + sh;
    }

    // =====================================================================================
    //  INTERACTION & FOCUS
    // =====================================================================================
    void UpdateFocus(bool modal)
    {
        Interactable best = null;
        if (!modal)
        {
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.SphereCast(ray, 0.15f, out RaycastHit hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore) &&
                interactables.TryGetValue(hit.collider, out Interactable it) && it.active && hit.distance <= it.range)
                best = it;

            // Proximity assist for small screens: nearest active item close in front of the miner.
            if (best == null)
            {
                float bestD = 2.8f;
                foreach (Interactable i in interactables.Values)
                {
                    if (!i.active) continue;
                    Vector3 to = i.collider.bounds.center - cam.transform.position;
                    float d = to.magnitude;
                    if (d < bestD && Vector3.Dot(to.normalized, cam.transform.forward) > 0.35f) { bestD = d; best = i; }
                }
            }

            // AR Marker proximity assist: highlight the loose roof slab within 4.5 m horizontally
            // once the trainee reaches the sounding zone even if the phone is held level.
            if (best == null && arAnchored && phase == Phase.ShiftWalkIn && !soundingDone &&
                slabIt != null && slabIt.active && basePos.z >= SoundingGateZ - 0.5f &&
                Mathf.Abs(basePos.z - SlabZ) <= 4.5f)
            {
                best = slabIt;
            }
        }

        focused = best;
        bool has = focused != null;
        actionButton.gameObject.SetActive(has);
        if (has)
        {
            actionLabel.text = focused.action;
            focusLabel.text = focused.label + "\n<size=62%><color=#C9D2DC>TAP OBJECT  /  " + focused.action + " BUTTON  /  [F]</color></size>";
        }
        else focusLabel.text = "";

        float target = has ? 1.4f : 1f;
        reticleRT.localScale = Vector3.one * Mathf.Lerp(reticleRT.localScale.x, target, Time.deltaTime * 12f);
        reticleRing.color = has ? new Color(UIAmber.r, UIAmber.g, UIAmber.b, 0.9f) : new Color(1f, 1f, 1f, 0.3f);
        reticleRT.gameObject.SetActive(!modal);
    }

    void TryInteractAt(Vector2 screenPos)
    {
        Ray ray = cam.ScreenPointToRay(screenPos);
        if (Physics.SphereCast(ray, 0.12f, out RaycastHit hit, 7f, ~(1 << 2), QueryTriggerInteraction.Ignore) &&
            interactables.TryGetValue(hit.collider, out Interactable it) && it.active)
        {
            if (hit.distance <= it.range + 0.5f) UseInteractable(it);
            else ShowToast("Move closer to " + it.label.ToLowerInvariant(), 1.8f);
        }
    }

    void UseInteractable(Interactable it)
    {
        if (it == null || !it.active || decisionOpen || debriefOpen || cinematicLock) return;
        // Safety equipment answers back: mechanical latch + a short haptic tick, so the
        // trainee feels the interaction land even with the phone held at arm's length.
        Play(clipLatch, 0.9f);
        Play(clipTick, 0.5f);
        Buzz(Haptic.Tick);
        it.onUse?.Invoke();
    }

    // =====================================================================================
    //  DECISION CARD LOGIC
    // =====================================================================================
    private string pendingCorrectText, pendingExplainOk, pendingExplainBad, pendingRef;
    private System.Action<bool> pendingCallback;

    void ShowDecision(int index, string category, string title, string body, string correctOpt, string wrongOpt, float seconds,
                      string explainOk, string explainBad, string reference, System.Action<bool> onResolved)
    {
        decisionOpen = true;
        ReleaseInput();
        cardRoot.SetActive(true);
        cardRoot.transform.SetAsLastSibling();
        cardStep.text = "COMPETENCY CHECK " + (index + 1) + " / " + TotalDecisions + "   -   " + category;
        cardTitle.text = title;
        cardBody.text = body;
        cardQuestionGroup.SetActive(true);
        cardFeedbackGroup.SetActive(false);

        pendingCorrectText = correctOpt;
        pendingExplainOk = explainOk;
        pendingExplainBad = explainBad;
        pendingRef = reference;
        pendingCallback = onResolved;

        bool flip = shuffleOptions && Random.value > 0.5f;
        optAText.text = flip ? wrongOpt : correctOpt;
        optBText.text = flip ? correctOpt : wrongOpt;
        optA.onClick.RemoveAllListeners();
        optB.onClick.RemoveAllListeners();
        optA.onClick.AddListener(() => ResolveDecision(!flip, false));
        optB.onClick.AddListener(() => ResolveDecision(flip, false));

        Play(clipBeep);
        Buzz(Haptic.Warning);   // double pulse: a scored decision is live
        if (decisionRoutine != null) StopCoroutine(decisionRoutine);
        decisionRoutine = StartCoroutine(DecisionTimer(seconds));
        StartCoroutine(PopIn(cardRoot.transform.GetChild(0)));
    }

    IEnumerator PopIn(Transform t)
    {
        float a = 0f;
        while (a < 1f)
        {
            a += Time.deltaTime / 0.18f;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(a), 3f);
            t.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    IEnumerator DecisionTimer(float seconds)
    {
        float t = seconds;
        int lastWhole = Mathf.CeilToInt(t);
        RectTransform fill = cardTimerFill.rectTransform;
        while (t > 0f)
        {
            t -= Time.deltaTime;
            float frac = Mathf.Clamp01(t / seconds);
            fill.anchorMax = new Vector2(Mathf.Max(0.002f, frac), 1f);
            cardTimerFill.color = frac < 0.3f ? Color.Lerp(UIRed, Color.white, Mathf.PingPong(Time.time * 4f, 0.3f)) : UIAmber;
            cardTimerText.text = Mathf.Max(0f, t).ToString("0.0") + " s";
            cardTimerText.color = frac < 0.3f ? UIRed : UITextCol;
            int whole = Mathf.CeilToInt(t);
            if (whole != lastWhole && whole <= 5) Play(clipTick, 1f);
            lastWhole = whole;
            yield return null;
        }
        decisionRoutine = null;
        ResolveDecision(false, true);
    }

    void ResolveDecision(bool correct, bool timedOut)
    {
        if (!decisionOpen || cardFeedbackGroup.activeSelf) return;
        if (decisionRoutine != null) { StopCoroutine(decisionRoutine); decisionRoutine = null; }

        cardQuestionGroup.SetActive(false);
        cardFeedbackGroup.SetActive(true);
        cardTimerText.text = "";
        cardResultBanner.color = correct ? new Color(0.12f, 0.55f, 0.32f) : new Color(0.62f, 0.14f, 0.13f);
        cardResultText.text = correct ? "SAFE DECISION" : (timedOut ? "NO ACTION TAKEN  -  TIME EXPIRED" : "UNSAFE DECISION");
        cardExplainText.text = correct ? pendingExplainOk
            : pendingExplainBad + "\n\n<color=#FCC721><b>Correct action:</b></color> " + pendingCorrectText;
        cardRefText.text = pendingRef;

        if (BackendSync.Instance != null)
            BackendSync.Instance.LogEvent(PhaseNames[(int)phase], "decision", cardTitle.text,
                                          correct ? pendingExplainOk : (timedOut ? "Time expired. " : "") + pendingExplainBad,
                                          correct ? "success" : "warning",
                                          correct ? Mathf.RoundToInt(PointsPerCheck) : 0);

        // Distinct pass / fail signature. PASS: rising triad + triple haptic pulse.
        // FAIL: low buzz + one long haptic. Nothing else in the drill sounds like these.
        if (correct)
        {
            Play(clipPass, 1f);
            Play(clipGood, 0.45f);
            Buzz(Haptic.Success);
        }
        else
        {
            Play(clipBad, 1f);
            Buzz(Haptic.Failure);
        }

        System.Action<bool> cb = pendingCallback;
        cardContinue.onClick.RemoveAllListeners();
        cardContinue.onClick.AddListener(() =>
        {
            cardRoot.SetActive(false);
            decisionOpen = false;
            cb?.Invoke(correct);
        });
    }

    void Record(int i, bool correct, float points, string note)
    {
        Competency c = comps[i];
        if (c.done) return;
        c.done = true;
        c.correct = correct;
        c.points = Mathf.Clamp(points, 0f, PointsPerCheck);
        c.note = note;

        if (BackendSync.Instance != null)
            BackendSync.Instance.LogEvent(PhaseNames[(int)phase], "competency", c.title, note,
                                          correct ? "success" : "warning", Mathf.RoundToInt(c.points));
    }

    // =====================================================================================
    //  PHASE 1 - STRATA SOUNDING
    // =====================================================================================
    void OnSoundRoof()
    {
        if (soundingDone || phase != Phase.ShiftWalkIn) return;
        StartCoroutine(SoundingSequence());
    }

    IEnumerator SoundingSequence()
    {
        slabIt.active = false;
        cinematicLock = true;
        ShowToast("SOUNDING THE ROOF WITH THE BAR...", 2f);
        for (int i = 0; i < 3; i++)
        {
            Play(clipDrummy, 1f);
            shake += 0.025f;
            if (slabDust != null) slabDust.Emit(5);
            yield return new WaitForSeconds(0.6f);
        }
        ShowToast("HOLLOW  /  DRUMMY RESPONSE  -  LOOSE STRATA", 3f, UIAmber);
        yield return new WaitForSeconds(0.7f);
        cinematicLock = false;

        ShowDecision(0, "STRATA CONTROL", "The roof sounds DRUMMY",
            "Three blows with the sounding bar return a <b>hollow, drummy ring</b> instead of a solid ring. A fracture has separated a shale slab from the solid roof, and the nearby timber prop is leaning and split.\n\nWhat do you do before anyone advances?",
            "Stop. Withdraw from under it, set temporary support (prop + header) and report the defect to the Mining Sirdar.",
            "The roof looks intact. Walk quickly beneath the slab and continue the inspection.",
            decisionSeconds,
            "A drummy roof means the strata has already parted. Work stops, the place is fenced off and temporary support is set as per the Systematic Support Rules before anyone passes beneath. The defect is reported and recorded.",
            "A hollow sound means the slab is already detached and can fall without warning. Most roof-fall fatalities happen under unsupported roof that 'looked fine'. Never advance under drummy roof: support it first, then report.",
            "Ref: Coal Mines Regulations, 2017 - support of roof and sides; Systematic Support Rules; pre-shift examination by competent person.",
            ok => StartCoroutine(SoundingOutcome(ok)));
    }

    IEnumerator SoundingOutcome(bool ok)
    {
        if (ok)
        {
            Record(0, true, PointsPerCheck, "Identified drummy roof; set temporary support and reported.");
            yield return StartCoroutine(InstallTemporarySupport());
            ShowToast("TEMPORARY SUPPORT SET  -  DEFECT REPORTED", 3f, UIGreen);
        }
        else
        {
            Record(0, false, 0f, "Advanced under drummy roof - slab fell (near miss).");
            yield return StartCoroutine(SlabNearMiss());
            ShowToast("NEAR MISS!  The slab fell where you were about to walk.", 3.5f, UIRed);
        }
        CompleteSounding();
    }

    void CompleteSounding()
    {
        if (soundingDone) return;
        soundingDone = true;
        if (slabIt != null) slabIt.active = false;
        if (soundingTape != null) StartCoroutine(DropTape());
        maxZ = CaveTriggerZ + 1.5f;
        SetObjective("Continue inbye along the drift. Watch and listen for signs of roof weight.");
    }

    IEnumerator InstallTemporarySupport()
    {
        Transform root = strataSlab.parent;
        Vector3 basePt = new Vector3(0.25f, 0f, SlabZ);
        float topY = RoofHeight - 0.26f;
        GameObject propA = Prim(PrimitiveType.Cylinder, "TempProp", root, basePt + new Vector3(-0.45f, 0f, 0f), new Vector3(0.19f, 0.01f, 0.19f), mTimber);
        GameObject propB = Prim(PrimitiveType.Cylinder, "TempProp", root, basePt + new Vector3(0.55f, 0f, 0.1f), new Vector3(0.19f, 0.01f, 0.19f), mTimber);
        GameObject header = Box("TempHeader", root, new Vector3(0.3f, topY + 0.04f, SlabZ + 0.05f), new Vector3(1.6f, 0.1f, 0.24f), mTimber);
        header.SetActive(false);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.9f;
            float h = Mathf.Lerp(0.01f, topY, Mathf.SmoothStep(0f, 1f, t));
            propA.transform.localScale = new Vector3(0.19f, h * 0.5f, 0.19f);
            // h is a mine-space height: convert world -> mine, set y, convert back (no-op in classic mode).
            Vector3 mineA = WorldToMine(propA.transform.position);
            propA.transform.position = MineToWorld(new Vector3(mineA.x, h * 0.5f, mineA.z));
            propB.transform.localScale = new Vector3(0.19f, h * 0.5f, 0.19f);
            Vector3 mineB = WorldToMine(propB.transform.position);
            propB.transform.position = MineToWorld(new Vector3(mineB.x, h * 0.5f, mineB.z));
            yield return null;
        }
        header.SetActive(true);
        Play(clipDrummy, 0.5f);
        Play(clipClang, 0.15f);
    }

    IEnumerator SlabNearMiss()
    {
        Vector3 from = strataSlab.position;              // already world-space
        Quaternion r0 = strataSlab.rotation;             // already world-space
        Vector3 to = MineToWorld(new Vector3(0.85f, 0.12f, SlabZ + 0.2f));
        Quaternion r1 = MineToWorldRot(Quaternion.Euler(6f, 25f, 14f));
        Play(clipSnap, 1f);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.55f;
            float e = t * t;
            strataSlab.SetPositionAndRotation(Vector3.Lerp(from, to, e), Quaternion.Slerp(r0, r1, e));
            yield return null;
        }
        Play(clipCaveIn, 0.45f);
        shake = 0.28f;
        Vibrate();
        if (slabDust != null) { slabDust.transform.position = to + Vector3.up * 0.4f; slabDust.Emit(40); }
        yield return new WaitForSeconds(0.5f);
    }

    IEnumerator DropTape()
    {
        Transform tape = soundingTape.transform;
        float t = 0f;
        Vector3 p0 = tape.position;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.6f;
            tape.position = p0 + Vector3.down * 1.6f * t * t;
            yield return null;
        }
        soundingTape.SetActive(false);
    }

    // =====================================================================================
    //  PHASE 2 - STRATA FAILURE & CAVE-IN
    // =====================================================================================
    void UpdateTriggers()
    {
        if (debriefOpen) return;

        if (arAnchored && phase == Phase.ShiftWalkIn && !soundingDone && !decisionOpen && !cinematicLock &&
            basePos.z >= SlabZ - 0.8f)
        {
            OnSoundRoof();
        }

        if (phase == Phase.ShiftWalkIn && soundingDone && !caveInStarted && basePos.z >= CaveTriggerZ)
            StartCoroutine(CaveInSequence());

        if (phase == Phase.Wayfinding && !cinematicLock)
        {
            float xcutNear = XcutZ - XcutHalfDepth + 0.65f;
            if (!wayfindCommitted && basePos.z >= xcutNear - 0.05f)
            {
                if (basePos.x < -3.4f)
                {
                    wayfindCommitted = true;
                    Record(3, false, 0f, "Turned into the smoke-logged return airway / abandoned workings.");
                    Play(clipBad);
                    Buzz(Haptic.Failure);
                }
                else if (basePos.x > 3.4f)
                {
                    wayfindCommitted = true;
                    Record(3, true, PointsPerCheck, "Chose the intake escapeway (green chevrons + lifeline).");
                    Play(clipPass, 0.9f);
                    Play(clipGood);
                    Buzz(Haptic.Success);
                    ShowToast("INTAKE ESCAPEWAY  -  FRESH AIR. FOLLOW THE LIFELINE.", 3f, UIGreen);
                    SetObjective("Follow the green chevrons and lifeline to the SHAFT BOTTOM and step into the cage.");
                }
            }
            if (basePos.x < -4.2f && !leftWarned)
            {
                leftWarned = true;
                ShowToast("CO > 900 ppm  -  BLACKDAMP!  TURN BACK NOW!", 4f, UIRed);
                SetObjective("WRONG AIRWAY. Turn back to the junction and take the INTAKE ESCAPEWAY (right).");
            }
            if (basePos.x < -9f)
                Fatal("You entered sealed abandoned workings. Oxygen-deficient blackdamp, dense smoke and a run-in of old roof trapped you beyond the reach of rescue teams, who search the designated escapeways first.");
            if (basePos.x > ShaftX - 1.0f && !cageEntered)
                StartCoroutine(CageSequence());
        }
    }

    IEnumerator CaveInSequence()
    {
        caveInStarted = true;
        SetPhase(Phase.StrataFailure);
        minZ = basePos.z - 0.4f;
        maxZ = basePos.z + 1.2f;
        SetObjective("ROOF WEIGHT! The strata is working - be ready to react.");

        if (gritFall != null)
        {
            Vector3 gritMine = WorldToMine(cam.transform.position); // falls just in front of the miner
            Place(gritFall.transform, new Vector3(gritMine.x, RoofHeight - 0.05f, gritMine.z - 1f));
            gritFall.Play();
        }
        Play(clipCreak, 0.9f);
        shake = 0.05f;
        yield return new WaitForSeconds(1.0f);
        Play(clipCreak, 1f);
        shake = 0.09f;
        StartCoroutine(FlickerLights(roofLights.FindAll(l => Mathf.Abs(WorldToMine(l.transform.position).z - CollapseZ) < 7f), 1.2f, false));
        yield return new WaitForSeconds(0.9f);
        Play(clipSnap, 1f);
        shake = 0.14f;
        yield return new WaitForSeconds(0.55f);

        // Main fall: boulders seal the intake drift behind the miner.
        Play(clipCaveIn, 1f);
        conveyor.EmergencyStop(); // [confirm with guide] belt stops at the main roof fall, not at the first warning
        shake = 0.5f;
        Vibrate();
        for (int i = 0; i < roofLights.Count; i++)
        {
            if (Mathf.Abs(WorldToMine(roofLights[i].transform.position).z - CollapseZ) < 4.5f)
            {
                roofLights[i].intensity = 0f;
                SetLens(i, false);
            }
        }
        capFailRoutine = StartCoroutine(CapLampFailure());
        for (int i = 0; i < rubble.Count; i++) StartCoroutine(DropBoulder(rubble[i], rubbleTargets[i], i * 0.035f));
        foreach (Rigidbody rb in looseRocks)
        {
            rb.gameObject.SetActive(true);
            rb.isKinematic = false;
            rb.AddForce(new Vector3(Random.Range(-1f, 1f), -2f, Random.Range(-1f, 1f)), ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * 5f, ForceMode.Impulse);
        }
        if (dustBurst != null) dustBurst.Emit(140);
        StartCoroutine(LerpFog(0.12f, new Color(0.09f, 0.08f, 0.07f), 0.8f));
        minZ = CollapseZ + 2.1f;
        yield return new WaitForSeconds(1.0f);

        ShowDecision(1, "STRATA RUPTURE REACTION", "ROOF COLLAPSING BEHIND YOU",
            "A loud crack - the roof between you and the intake has failed and rock is still falling. The steel arch above you is taking weight and dust is blinding.\n\nYou have seconds. Where do you go?",
            "Dive forward under the nearest standing steel arch set and keep low - stay under supported roof.",
            "Run back toward the intake through the fall zone to reach fresh air.",
            caveInDecisionSeconds,
            "Standing arch supports are the safest refuge during an active fall. Running through or under an active shear plane exposes you to secondary falls. Once the fall stops, take stock and use the alternative escapeway.",
            "The fall zone is still active - secondary falls and run-ins of rock kill escapees and would-be rescuers. Never pass under falling or unsupported roof; retreat to the nearest standing support.",
            "Ref: Mine Emergency Action Plan (DGMS) - roof-fall response; Coal Mines Regulations, 2017 - escape and refuge.",
            ok => StartCoroutine(CaveInOutcome(ok)));
    }

    IEnumerator CaveInOutcome(bool ok)
    {
        maxZ = StationZ + 4f;
        minZ = CollapseZ + 2.1f;
        SmoothAutoLevelPitch(0.4f);

        if (ok)
        {
            Record(1, true, PointsPerCheck, "Retreated under standing arch support during the fall.");
            ShowToast("SHELTERED UNDER THE ARCH  -  THE FALL HAS SEALED THE INTAKE", 3f, UIGreen);
        }
        else
        {
            Record(1, false, 0f, "Moved into the active fall zone - struck by debris.");
            shake = 0.35f;
            Play(clipSnap, 1f);
            Vibrate();
            ShowToast("STRUCK BY FALLING ROCK  -  INJURED, BUT CONSCIOUS", 3.5f, UIRed);
            StartCoroutine(FlashScreen(new Color(0.6f, 0f, 0f, 0.55f), 0.8f));
        }
        if (gritFall != null) gritFall.Stop();
        StartCoroutine(LerpFog(0.07f, new Color(0.05f, 0.045f, 0.04f), 4f));
        yield return new WaitForSeconds(0.4f);
        StartCoroutine(GasSequence());
    }

    IEnumerator DropBoulder(Transform b, Vector3 mineTarget, float delay)
    {
        yield return new WaitForSeconds(delay);
        b.gameObject.SetActive(true);
        Vector3 from = b.position;                                  // world-space
        Vector3 target = MineToWorld(mineTarget);                   // mine-space -> world (no-op in classic mode)
        Quaternion r0 = b.rotation, r1 = r0 * Quaternion.Euler(Random.Range(-60f, 60f), Random.Range(-90f, 90f), Random.Range(-60f, 60f));
        float fallTime = Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y - target.y) / 9.81f);
        float t = 0f;
        while (t < fallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fallTime);
            b.SetPositionAndRotation(Vector3.Lerp(from, target, k * k), Quaternion.Slerp(r0, r1, k));
            yield return null;
        }
        // Small settle bounce.
        float bt = 0f;
        while (bt < 0.25f)
        {
            bt += Time.deltaTime;
            b.position = target + Vector3.up * Mathf.Sin(bt / 0.25f * Mathf.PI) * 0.08f;
            yield return null;
        }
        b.position = target;
    }

    IEnumerator CapLampFailure()
    {
        // Cap-lamp cable is damaged by the fall: violent flicker, then dim emergency backup glow.
        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.deltaTime;
            capLamp.intensity = Random.value > 0.5f ? 0.9f : 0.15f;
            yield return new WaitForSeconds(0.05f);
        }
        capLamp.intensity = 0.45f;
        capLamp.range = 6.5f;
    }

    // =====================================================================================
    //  PHASE 3 - TOXIC GAS, BLACKOUT & HYPOXIA
    // =====================================================================================
    IEnumerator GasSequence()
    {
        if (gasStarted) yield break;
        gasStarted = true;
        conveyor.EmergencyStop(); // [confirm with guide] already stopped by the roof fall; covers a direct jump to this phase
        gasArmed = false;
        gasTimer = OxyTotal;          // armed BEFORE the phase flips - fixes the instant hypoxia death
        gasStartTime = elapsed;
        SmoothAutoLevelPitch(0.5f);
        SetPhase(Phase.ToxicGas);
        SetObjective("GAS LEAK! Tap WEAR MASK (or the green cache) - you have " + Mathf.RoundToInt(OxyTotal) + " s of breathable air.");
        caveInStarted = true;
        soundingDone = true;

        // The fall shears the brattice and ruptures a gas pocket; cables short out.
        Play(clipHiss, 1f);
        if (gasHaze != null) gasHaze.Play();
        yield return new WaitForSeconds(0.5f);
        Play(clipSpark, 1f);
        if (sparks != null) sparks.Emit(90);
        yield return StartCoroutine(FlickerLights(roofLights, 0.9f, false));
        for (int i = 0; i < roofLights.Count; i++) SetLens(i, false);

        // Blackout: only battery beacons and the self-rescuer cache remain lit.
        RenderSettings.ambientLight = new Color(0.035f, 0.02f, 0.018f);
        StartCoroutine(LerpFog(0.075f, new Color(0.02f, 0.018f, 0.015f), 1.5f));
        foreach (Light l in beaconLights) l.intensity = 5.5f;
        StartLoop(alarmSrc, clipAlarm, 0.5f);
        StartLoop(breathSrc, clipBreathHeavy, 0.55f);
        if (ambSrc != null) ambSrc.volume = 0.12f; // main fan tripped - ventilation lost

        gasTimer = OxyTotal;
        gasStartTime = elapsed;
        gasArmed = true;              // countdown only runs once the blackout cinematic has finished
        maskNudgeTimer = 0f;
        o2Group.gameObject.SetActive(true);
        minZ = Mathf.Max(minZ, CollapseZ + 2.1f);
        maxZ = StationZ + 4f;
        Vibrate();
        PulseAlarm(UIRed, 0.32f, 0.9f);
        ShowToast("METHANE ALARM  -  CH4 > 1.25 %  -  CO RISING", 3.5f, UIRed);
        QueueToast("TAP  WEAR MASK  (bottom-right)", 4f, UIGreen);
        SetObjective("TOXIC GAS + BLACKOUT! Tap WEAR MASK now - or walk to the green SELF-RESCUER CACHE - before your air runs out.");
        // The smoke-maze evacuation is NOT started here: it is gated behind the self-rescuer
        // (see DonRespirator) so it can never run a second air timer alongside the O2 HUD.
    }

    private float OxyTotal { get { return Mathf.Max(oxygenSeconds, 60f); } }

    float HypoxiaLevel()
    {
        if (!gasStarted || maskOn || OxyTotal <= 0f) return 0f;
        return 1f - Mathf.Clamp01(gasTimer / OxyTotal);
    }

    void UpdateGas(float dt, bool modal)
    {
        if (phase != Phase.ToxicGas || maskOn || debriefOpen || !gasArmed) return;
        if (!modal) gasTimer -= dt;
        if (!modal)
        {
            maskNudgeTimer += dt;
            if (maskNudgeTimer > 10f && gasTimer > 0f)
            {
                maskNudgeTimer = 0f;
                ShowToast("AIR RUNNING LOW  -  TAP WEAR MASK!", 2.5f, UIRed);
                Play(clipBeep, 0.8f);
            }
        }
        float hyp = HypoxiaLevel();
        if (breathSrc != null && breathSrc.isPlaying)
        {
            breathSrc.pitch = Mathf.Lerp(1f, 1.4f, hyp);
            breathSrc.volume = Mathf.Lerp(0.45f, 0.85f, hyp);
        }
        if (gasTimer <= 0f)
            Fatal("Hypoxia. Breathable air ran out before the self-rescuer was donned. Toxic CO and oxygen-deficient air cause collapse within minutes - the self-rescuer must be worn at the first sign of gas.");
    }

    void OnSelfRescuer()
    {
        if (phase == Phase.ToxicGas && !maskOn) StartCoroutine(DonRespirator());
        else ShowToast("Self-rescuer cache: seals intact, units in date.", 2f);
    }

    IEnumerator DonRespirator()
    {
        maskOn = true;
        if (stationIt != null) stationIt.active = false;
        if (maskButton != null) maskButton.gameObject.SetActive(false);
        if (capFailRoutine != null) { StopCoroutine(capFailRoutine); capFailRoutine = null; }
        cinematicLock = true;
        maskDonFraction = Mathf.Clamp01(gasTimer / OxyTotal);
        float donTime = elapsed - gasStartTime;

        string[] steps = { "1/4  OPEN THE CASE - PULL THE RED TAB", "2/4  BITE THE MOUTHPIECE - SEAL YOUR LIPS",
                           "3/4  FIT THE NOSE CLIP", "4/4  GOGGLES ON - ADJUST NECK STRAP" };
        foreach (string s in steps)
        {
            ShowToast(s, 0.9f, UIGreen);
            Play(clipTick, 1f);
            Buzz(Haptic.Tick);              // one crisp tick per donning step
            yield return new WaitForSeconds(0.55f);
        }

        // Respirator sealed: the single most important action in the drill gets its own chime.
        Play(clipPass, 0.85f);
        Play(clipGood, 1f);
        Buzz(Haptic.Confirm);
        StartLoop(breathSrc, clipRespirator, 0.5f, 1f);
        if (alarmSrc != null) alarmSrc.volume = 0.22f;

        // Cap lamp re-engaged on the emergency 15 m beam.
        capLamp.range = 15f;
        capLamp.spotAngle = 40f;
        capLamp.innerSpotAngle = 16f;
        for (int i = 0; i < 6; i++)
        {
            capLamp.intensity = (i & 1) == 0 ? 2.8f : 0.4f;
            yield return new WaitForSeconds(0.06f);
        }
        capLamp.intensity = 2.8f;

        float points = maskDonFraction >= respiratorFullCreditFraction
            ? PointsPerCheck
            : PointsPerCheck * Mathf.Clamp01(Mathf.Lerp(0.3f, 1f, maskDonFraction / respiratorFullCreditFraction));
        bool good = maskDonFraction >= 0.3f;
        Record(2, good, points, "Donned in " + donTime.ToString("0.0") + " s with " + Mathf.RoundToInt(maskDonFraction * 100f) +
               "% breathable air left" + (good ? "." : " - too slow, risk of incapacitation."));

        o2Label.text = "SELF-RESCUER  -  CHEMICAL O2 SUPPLY";
        o2Label.color = new Color(0.55f, 1f, 0.7f);
        cinematicLock = false;
        SetPhase(Phase.Wayfinding);
        PulseAlarm(UIGreen, 0.22f, 0.6f);
        ShowToast("SELF-RESCUER ON  -  CAP LAMP: 15 m EMERGENCY BEAM", 3f, UIGreen);

        // Blackout smoke maze: the T-junction and the cage stay locked (maxZ) until the
        // trainee has followed the lifeline through the smoke. The maze owns the only air
        // timer while it runs, so the main O2 HUD is hidden (never two countdowns).
        if (StartSmokeMaze()) yield break;
        UnlockEscapeway();
    }

    bool StartSmokeMaze()
    {
        if (smokeMaze == null) smokeMaze = GetComponent<SmokeMazeController>();
        if (smokeMaze == null || !smokeMaze.isActiveAndEnabled) return false;

        smokeMaze.SetCamera(cam);
        smokeMaze.SetEscapeHeading(MineToWorldRot(Quaternion.identity) * Vector3.forward);

        // Drift AABB between the fall and the cross-cut, in world space (AR marker mode included).
        float hx = DriftHalfWidth - 0.3f;
        float z0 = CollapseZ + 2f, z1 = XcutZ + XcutHalfDepth;
        Bounds b = new Bounds(MineToWorld(new Vector3(-hx, 0.2f, z0)), Vector3.zero);
        b.Encapsulate(MineToWorld(new Vector3(hx, 0.2f, z0)));
        b.Encapsulate(MineToWorld(new Vector3(-hx, 2.6f, z1)));
        b.Encapsulate(MineToWorld(new Vector3(hx, 2.6f, z1)));
        smokeMaze.SetTunnelBounds(b);

        if (!smokeMaze.StartSmokeEvacuation(OnSmokeMazeComplete)) return false;
        smokeMazeActive = true;
        if (o2Group != null) o2Group.gameObject.SetActive(false);
        QueueToast("ZERO VISIBILITY  -  FOLLOW THE LIFELINE CHEVRONS", 3.5f, UICyan);
        SetObjective("SMOKE MAZE: follow the amber lifeline chevrons through the smoke to the escapeway. Watch your self-rescuer reserve.");
        return true;
    }

    void OnSmokeMazeComplete(bool success)
    {
        if (!smokeMazeActive) return;
        smokeMazeActive = false;
        if (debriefOpen || phase == Phase.Debrief) return;

        if (success)
        {
            smokeMazeCleared = true;
            Play(clipPass, 0.9f);
            Buzz(Haptic.Success);
            PulseAlarm(UIGreen, 0.25f, 0.7f);
            ShowToast("SMOKE ZONE CLEARED  -  ESCAPEWAY UNLOCKED", 3f, UIGreen);
            UnlockEscapeway();
        }
        else
        {
            Record(3, false, 0f, "Overcome by coal dust and smoke in the blackout maze before reaching the escapeway.");
            Fatal("Overcome by smoke. The self-rescuer reserve ran out in the zero-visibility drift. In smoke, keep one hand on the lifeline, follow the cone markers and never stop to search.");
        }
    }

    void UnlockEscapeway()
    {
        maxZ = XcutZ + XcutHalfDepth;
        if (o2Group != null) o2Group.gameObject.SetActive(true);
        SetObjective("Walk inbye to the T-JUNCTION. Identify the INTAKE ESCAPEWAY to the shaft - avoid the return airway.");
    }

    void StopSmokeMaze()
    {
        smokeMazeActive = false;
        if (smokeMaze != null) smokeMaze.StopSmokeEvacuation();
    }

    // =====================================================================================
    //  PHASE 5 - SHAFT CAGE & ASCENT
    // =====================================================================================
    IEnumerator CageSequence()
    {
        cageEntered = true;
        cinematicLock = true;
        SetPhase(Phase.Evacuation);
        if (!comps[3].done) Record(3, true, PointsPerCheck, "Reached the shaft via the intake escapeway.");
        SetObjective("Cage gate latched. Signalling the banksman: 3 bells - man riding.");

        // Step into the centre of the cage, turn to face the landing.
        Vector3 p0 = basePos, p1 = new Vector3(ShaftX + 0.1f, EyeHeight, XcutZ);
        float y0 = yaw, y1 = -90f, pt0 = pitch;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.9f;
            float e = Mathf.SmoothStep(0f, 1f, t);
            SetARLogicalPosition(Vector3.Lerp(p0, p1, e));
            yaw = Mathf.LerpAngle(y0, y1, e);
            pitch = Mathf.Lerp(pt0, 0f, e);
            yield return null;
        }

        // Drop gate slams down.
        Vector3 g0 = cageGate.localPosition, g1 = g0 + Vector3.down * (GateRaisedY - GateClosedY);
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.35f;
            cageGate.localPosition = Vector3.Lerp(g0, g1, t * t);
            yield return null;
        }
        Play(clipClang, 1f);
        shake = 0.08f;
        Buzz(Haptic.Impact);                // the drop gate lands

        for (int i = 0; i < 3; i++)
        {
            Play(clipChime, 0.8f);
            Buzz(Haptic.Tick);              // three bells, three taps: man riding
            yield return new WaitForSeconds(0.7f);
        }
        ShowToast("BANKSMAN ACKNOWLEDGED  -  RAISING CAGE", 2.5f, UIGreen);
        StartLoop(winchSrc, clipWinch, 0.7f);
        if (alarmSrc != null) alarmSrc.Stop();

        // Ascent with ease-in/out; fade to surface daylight near the top.
        const float rideTime = 8f, rise = 30f;
        t = 0f;
        bool fading = false;
        while (t < rideTime)
        {
            t += Time.deltaTime;
            float e = Mathf.SmoothStep(0f, 1f, t / rideTime);
            float y = e * rise;
            Place(cage, new Vector3(ShaftX, y, XcutZ));
            heightOffset = y;
            shake = Mathf.Max(shake, 0.006f);
            if (winchSrc != null) winchSrc.pitch = 0.85f + 0.3f * Mathf.Sin(Mathf.PI * t / rideTime);
            if (!fading && t > rideTime - 2.6f)
            {
                fading = true;
                StartCoroutine(FadeTo(new Color(1f, 0.98f, 0.93f, 1f), 2.4f));
            }
            yield return null;
        }
        if (winchSrc != null) winchSrc.Stop();
        Play(clipChime, 1f);
        Play(clipPass, 0.7f);
        Buzz(Haptic.Confirm);               // banked at the surface

        survived = true;
        outcomeReason = "Evacuated through the intake escapeway and raised to the surface in the shaft cage.";
        ShowDebrief();
        yield return StartCoroutine(FadeFrom(new Color(1f, 0.98f, 0.93f, 1f), 0.9f));
    }

    void Fatal(string reason)
    {
        if (debriefOpen || phase == Phase.Debrief) return;
        survived = false;
        outcomeReason = reason;
        StopSmokeMaze();
        if (decisionRoutine != null) { StopCoroutine(decisionRoutine); decisionRoutine = null; }
        cardRoot.SetActive(false);
        decisionOpen = false;
        Play(clipBad, 1f);
        Buzz(Haptic.Failure);
        StartCoroutine(FatalSequence());
    }

    IEnumerator FatalSequence()
    {
        phase = Phase.Debrief;
        cinematicLock = true;
        if (breathSrc != null) breathSrc.pitch = 0.7f;
        float t = 0f;
        float p0 = pitch;
        while (t < 1.6f)
        {
            t += Time.deltaTime;
            heightOffset = Mathf.Lerp(0f, -1.25f, Mathf.SmoothStep(0f, 1f, t / 1.6f));
            pitch = Mathf.Lerp(p0, 40f, t / 1.6f);
            yield return null;
        }
        yield return StartCoroutine(FadeTo(Color.black, 1.2f));
        ShowDebrief();
        yield return StartCoroutine(FadeFrom(Color.black, 0.6f));
    }

    // =====================================================================================
    //  LIVE EFFECTS
    // =====================================================================================
    void UpdateEffects(float dt)
    {
        float time = Time.time;

        // Interaction glow pulses on anything still usable.
        foreach (Interactable it in interactables.Values)
        {
            if (it.glowMat == null) continue;
            float k = it.active ? 0.55f + 0.45f * Mathf.Sin(time * 4f) : 0.25f;
            Color c = it.glowColor * k;
            c.a = 1f;
            SetMatColor(it.glowMat, c);
        }

        bool alarmActive = gasStarted && phase != Phase.Evacuation && phase != Phase.Debrief;
        for (int i = 0; i < beaconLights.Count; i++)
        {
            Light l = beaconLights[i];
            if (alarmActive)
            {
                float spin = time * 300f + i * 90f;
                l.transform.rotation = MineToWorldRot(Quaternion.Euler(12f, spin, 0f));
                float face = Mathf.Abs(Mathf.Sin(spin * Mathf.Deg2Rad));
                SetMatColor(beaconMats[i], new Color(0.35f + 0.65f * face, 0.04f, 0.02f));
                if (i < beaconGlows.Count) beaconGlows[i].haloAlpha = 0.18f + 0.5f * face;
            }
            else
            {
                if (i < beaconGlows.Count) beaconGlows[i].haloAlpha = 0f;
                if (gasStarted) l.intensity = Mathf.MoveTowards(l.intensity, 0f, dt * 3f);
            }
        }

        float hyp = HypoxiaLevel();
        float flash = 0f;
        if (alarmActive) flash = (maskOn ? 0.06f : 0.16f + 0.12f * hyp) * (0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 2.2f));
        alarmFlash.color = new Color(0.9f, 0.05f, 0.02f, flash);

        float vigA = 0.5f;
        if (phase == Phase.ToxicGas && !maskOn) vigA = Mathf.Lerp(0.6f, 1f, hyp);
        else if (maskOn && phase != Phase.Debrief) vigA = 0.72f; // respirator goggles frame
        vignette.color = Color.Lerp(new Color(0f, 0f, 0f, vigA), new Color(0.12f, 0f, 0f, vigA), hyp);
        // Tunnel vision: periodic hypoxic "grey-out" pulses as air runs low.
        float dim = hyp * hyp * (0.45f + 0.25f * Mathf.Sin(time * 2.4f));
        hypoxiaDim.color = new Color(0.02f, 0f, 0f, Mathf.Clamp01(dim));

        if (brattice != null && gasStarted)
            brattice.rotation = MineToWorldRot(Quaternion.Euler(Mathf.Sin(time * 7f) * 6f, Mathf.Sin(time * 3.1f) * 10f, 24f + Mathf.Sin(time * 5.3f) * 12f));

        if (gritFall != null && phase == Phase.StrataFailure)
        {
            Vector3 gritMine = WorldToMine(cam.transform.position);
            Place(gritFall.transform, new Vector3(gritMine.x, RoofHeight - 0.05f, gritMine.z - 0.5f));
        }

        if (stationLight != null)
        {
            stationLight.range = 11f;
            stationLight.intensity = (phase == Phase.ToxicGas && !maskOn) ? 2.8f + 0.8f * Mathf.Sin(time * 5f) : 2.8f;
        }
    }

    void SetLens(int i, bool on)
    {
        if (i < 0 || i >= lampLensMats.Count) return;
        SetMatColor(lampLensMats[i], on ? new Color(1f, 0.86f, 0.6f) : new Color(0.12f, 0.11f, 0.1f));
    }

    IEnumerator FlickerLights(List<Light> lights, float seconds, bool endOn)
    {
        Dictionary<Light, float> baseI = new Dictionary<Light, float>();
        foreach (Light l in lights) if (l != null) baseI[l] = Mathf.Max(l.intensity, 1.7f);
        float t = 0f;
        while (t < seconds)
        {
            t += 0.06f;
            foreach (KeyValuePair<Light, float> kv in baseI)
                kv.Key.intensity = Random.value > 0.45f ? kv.Value * Random.Range(0.3f, 1.1f) : 0f;
            yield return new WaitForSeconds(0.06f);
        }
        foreach (KeyValuePair<Light, float> kv in baseI) kv.Key.intensity = endOn ? kv.Value : 0f;
    }

    IEnumerator LerpFog(float density, Color color, float seconds)
    {
        float d0 = RenderSettings.fogDensity;
        Color c0 = RenderSettings.fogColor;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, seconds);
            RenderSettings.fogDensity = Mathf.Lerp(d0, density, t);
            RenderSettings.fogColor = Color.Lerp(c0, color, t);
            yield return null;
        }
    }

    IEnumerator FlashScreen(Color c, float seconds)
    {
        fadeImg.transform.SetAsLastSibling();
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            fadeImg.color = new Color(c.r, c.g, c.b, c.a * (1f - t));
            yield return null;
        }
        fadeImg.color = Color.clear;
    }

    IEnumerator FadeTo(Color c, float seconds)
    {
        fadeImg.transform.SetAsLastSibling();
        Color from = new Color(c.r, c.g, c.b, fadeImg.color.a);
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            fadeImg.color = Color.Lerp(from, new Color(c.r, c.g, c.b, 1f), t);
            yield return null;
        }
    }

    IEnumerator FadeFrom(Color c, float seconds)
    {
        fadeImg.transform.SetAsLastSibling();
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / seconds;
            fadeImg.color = new Color(c.r, c.g, c.b, 1f - Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        fadeImg.color = Color.clear;
    }

    // =====================================================================================
    //  HUD UPDATE
    // =====================================================================================
    private float ch4, co, o2 = 20.9f;

    void UpdateHUD(float dt)
    {
        timerText.text = FormatTime(elapsed);

        if (toastTimer > 0f)
        {
            toastTimer -= dt;
            float a = Mathf.Clamp01(toastTimer * 2.5f);
            toastText.alpha = a;
            toastBg.color = new Color(0.051f, 0.059f, 0.071f, 0.94f * a);
            if (toastTimer <= 0f)
            {
                toastRT.gameObject.SetActive(false);
                if (toastQueue.Count > 0)
                {
                    PendingToast next = toastQueue.Dequeue();
                    DisplayToast(next.text, next.seconds, next.color);
                }
            }
        }
        if (hintTimer > 0f)
        {
            hintTimer -= dt;
            hintText.alpha = Mathf.Clamp01(hintTimer) * 0.6f;
        }

        UpdateJoystickVisual();
        UpdateOxygenBar();
        UpdateDetector(dt);
        UpdatePressFx(Time.unscaledDeltaTime);
        UpdateCriticalPulse();
    }

    // =====================================================================================
    //  CRITICAL-ACTION PULSE
    // =====================================================================================
    //  One shared Mathf.Sin(Time.time * 6f) carrier drives a smooth, continuous breathing
    //  scale on every life-saving control, plus a soft halo and a brightening tint. Under
    //  blackout + hypoxia the trainee is panicking, so the control that saves them has to be
    //  the most alive thing on the screen. Purely visual: no layout or logic depends on it.
    void UpdateCriticalPulse()
    {
        float carrier = Mathf.Sin(Time.time * 6f);      // -1 .. 1, the requested pulse driver
        float unit = 0.5f + 0.5f * carrier;             //  0 .. 1, same phase

        if (maskButton != null)
        {
            bool showMask = phase == Phase.ToxicGas && gasArmed && !maskOn && !decisionOpen && !debriefOpen;
            if (maskButton.gameObject.activeSelf != showMask) maskButton.gameObject.SetActive(showMask);
            if (maskHalo != null && maskHalo.gameObject.activeSelf != showMask) maskHalo.gameObject.SetActive(showMask);

            if (showMask)
            {
                // Urgency rises as the breathable air runs out: 4% swing at full air, 8% at empty.
                float urgency = Mathf.Clamp01(HypoxiaLevel());
                float amp = Mathf.Lerp(0.040f, 0.080f, urgency);
                float scale = 1f + amp * carrier;
                scale *= PressScale(maskButton);
                maskButton.transform.localScale = new Vector3(scale, scale, 1f);

                if (maskBtnImg != null)
                    maskBtnImg.color = Color.Lerp(maskBtnBase, new Color(0.35f, 0.95f, 0.55f, 1f), unit * 0.55f);
                if (maskLabel != null)
                    maskLabel.color = Color.Lerp(Color.white, new Color(0.88f, 1f, 0.92f), unit);

                if (maskHalo != null)
                {
                    float hs = 1f + amp * 1.9f * carrier;
                    maskHalo.rectTransform.localScale = new Vector3(hs, hs, 1f);
                    maskHalo.color = new Color(0.22f, 0.95f, 0.48f, Mathf.Lerp(0.07f, 0.26f, unit) * (0.55f + 0.45f * urgency));
                }
            }
            else
            {
                float ps = PressScale(maskButton);
                maskButton.transform.localScale = new Vector3(ps, ps, 1f);
                if (maskBtnImg != null) maskBtnImg.color = maskBtnBase;
            }
        }

        // The context action button pulses too, but only while it offers a life-saving
        // interaction (the self-rescuer cache during the gas leak). Routine inspections
        // stay perfectly still so the pulse never loses its meaning.
        if (actionButton != null && actionButton.gameObject.activeSelf)
        {
            bool lifeSaving = focused != null && stationIt != null && focused == stationIt &&
                              phase == Phase.ToxicGas && !maskOn;
            float s2 = (lifeSaving ? 1f + 0.035f * carrier : 1f) * PressScale(actionButton);
            actionButton.transform.localScale = new Vector3(s2, s2, 1f);
        }
    }

    void UpdateJoystickVisual()
    {
        bool touchDevice = Touchscreen.current != null;
        bool show = touchDevice && !debriefOpen && !decisionOpen && !cinematicLock;
        joyBaseRT.gameObject.SetActive(show);
        joyKnobRT.gameObject.SetActive(show);
        if (!show) return;

        if (joyTouchId >= 0 &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(joyLayerRT, joyOrigin, null, out Vector2 o) &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(joyLayerRT, joyCurrent, null, out Vector2 c))
        {
            Vector2 local0 = o - joyLayerRT.rect.min;
            Vector2 local1 = c - joyLayerRT.rect.min;
            joyBaseRT.anchoredPosition = local0;
            joyKnobRT.anchoredPosition = local0 + Vector2.ClampMagnitude(local1 - local0, joystickRadius);
            joyBase.color = new Color(1f, 1f, 1f, 0.45f);
            joyKnob.color = new Color(1f, 1f, 1f, 0.7f);
        }
        else
        {
            joyBaseRT.anchoredPosition = joyRestPos;
            joyKnobRT.anchoredPosition = joyRestPos;
            joyBase.color = new Color(1f, 1f, 1f, 0.18f);
            joyKnob.color = new Color(1f, 1f, 1f, 0.25f);
        }
    }

    void UpdateOxygenBar()
    {
        if (!o2Group.gameObject.activeSelf) return;
        RectTransform fill = o2Fill.rectTransform;
        if (maskOn)
        {
            fill.anchorMax = Vector2.Lerp(fill.anchorMax, Vector2.one, Time.deltaTime * 3f);
            o2Fill.color = UIGreen;
            o2Text.text = "~30 MIN";
            o2Text.color = UIGreen;
            o2Group.localScale = Vector3.one;
            return;
        }
        float frac = Mathf.Clamp01(gasTimer / OxyTotal);
        fill.anchorMax = new Vector2(Mathf.Max(0.004f, frac), 1f);
        bool low = frac < 0.35f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (low ? 14f : 6f));
        o2Fill.color = Color.Lerp(new Color(0.75f, 0.12f, 0.1f), new Color(1f, 0.4f, 0.32f), pulse);
        o2Text.text = Mathf.Max(0f, gasTimer).ToString("0.0") + " s";
        o2Text.color = low ? Color.Lerp(UIRed, Color.white, pulse) : UITextCol;
        o2Group.localScale = Vector3.one * (low ? 1f + 0.025f * pulse : 1f);
    }

    void UpdateDetector(float dt)
    {
        float tCH4 = 0.12f, tCO = 4f, tO2 = 20.9f;
        if (gasStarted)
        {
            float t = elapsed - gasStartTime;
            float k = 1f - Mathf.Exp(-t / 6f);
            tCH4 = Mathf.Lerp(0.3f, 2.6f, k);
            tCO = Mathf.Lerp(15f, 480f, 1f - Mathf.Exp(-t / 8f));
            tO2 = Mathf.Lerp(20.9f, 16.2f, 1f - Mathf.Exp(-t / 10f));
            if (phase == Phase.Wayfinding || phase == Phase.Evacuation || cageEntered)
            {
                if (basePos.x > 3f) { tCH4 = 0.35f; tCO = 28f; tO2 = 20.4f; }     // intake air
                else if (basePos.x < -3f) { tCH4 = 3.8f; tCO = 940f; tO2 = 14.1f; } // return / abandoned
            }
        }
        float rate = 1f - Mathf.Exp(-dt * 1.5f);
        ch4 = Mathf.Lerp(ch4, tCH4, rate);
        co = Mathf.Lerp(co, tCO, rate);
        o2 = Mathf.Lerp(o2, tO2, rate);

        float n = Mathf.PerlinNoise(Time.time * 0.7f, 0.3f) - 0.5f;
        ch4Text.text = (ch4 + n * 0.02f).ToString("0.00") + "<size=60%> %</size>";
        coText.text = Mathf.RoundToInt(Mathf.Max(0f, co + n * 2f)) + "<size=60%> ppm</size>";
        o2DetText.text = (o2 + n * 0.05f).ToString("0.0") + "<size=60%> %</size>";
        ch4Text.color = ch4 >= 1.25f ? UIRed : ch4 >= 0.75f ? UIAmber : UITextCol;
        coText.color = co >= 50f ? UIRed : co >= 25f ? UIAmber : UITextCol;
        o2DetText.color = o2 < 19f ? UIRed : o2 < 19.5f ? UIAmber : UITextCol;

        bool alarm = ch4 >= 1.25f || co >= 50f || o2 < 19f;
        bool caution = !alarm && (ch4 >= 0.75f || co >= 25f || o2 < 19.5f);
        float blink = Mathf.PingPong(Time.time * 3f, 1f);
        detStatusText.text = alarm ? "ALARM" : caution ? "CAUTION" : "NORMAL";
        detStatusText.color = alarm ? Color.Lerp(UIRed, Color.white, blink * 0.5f) : caution ? UIAmber : UIGreen;
        detHeader.color = alarm ? new Color(0.9f, 0.2f, 0.18f, 0.12f + 0.2f * blink) : new Color(1f, 1f, 1f, 0.06f);
    }

    // =====================================================================================
    //  DEBRIEF, CLOUD SYNC, NAVIGATION
    // =====================================================================================
    int CorrectDecisions()
    {
        int n = 0;
        foreach (Competency c in comps) if (c.correct) n++;
        return n;
    }

    float SafetyPoints()
    {
        float p = 0f;
        foreach (Competency c in comps) p += c.points;
        return p;
    }

    void ShowDebrief()
    {
        if (debriefOpen) return;
        StopSmokeMaze();
        debriefOpen = true;
        phase = Phase.Debrief;
        cinematicLock = true;
        ReleaseInput();

        if (alarmSrc != null) alarmSrc.Stop();
        if (winchSrc != null) winchSrc.Stop();
        if (breathSrc != null) breathSrc.Stop();
        if (ambSrc != null) ambSrc.volume = 0.15f;
        safeRoot.gameObject.SetActive(false);
        alarmFlash.color = Color.clear;
        hypoxiaDim.color = Color.clear;

        int correct = CorrectDecisions();
        float pct = SafetyPoints() / (PointsPerCheck * TotalDecisions);
        bool passed = survived && pct >= passPercent;

        string activeSession = BackendSync.Instance != null ? BackendSync.Instance.ActiveSessionId : "";
        dbMeta.text = "TRAINEE ID  <b>" + traineeId + "</b>   |   SCENARIO 01  -  ROOF FALL, TOXIC GAS & SMOKE MAZE   |   " + System.DateTime.Now.ToString("dd MMM yyyy  HH:mm");
        if (!string.IsNullOrEmpty(activeSession))
            dbMeta.text += "\nSESSION  <b><color=#38BDF8>" + activeSession + "</color></b>";
        Color stampCol = passed ? UIGreen : UIRed;
        dbStamp.text = passed ? "PASS" : survived ? "FAIL\n<size=45%>RETRAINING REQUIRED</size>" : "FAIL\n<size=45%>FATALITY</size>";
        dbStamp.color = stampCol;
        dbStampFrame.color = stampCol;

        dbTime.text = FormatTime(elapsed);
        dbDecisions.text = correct + "<size=55%><color=#9FB0C4> / " + TotalDecisions + "</color></size>";
        dbScore.text = Mathf.RoundToInt(pct * 100f) + "<size=55%>%</size>";
        dbScore.color = pct >= passPercent ? UIGreen : pct >= 0.5f ? UIAmber : UIRed;
        dbO2.text = maskOn ? Mathf.RoundToInt(maskDonFraction * 100f) + "<size=55%>%</size>" : "--";

        for (int i = 0; i < TotalDecisions; i++)
        {
            Competency c = comps[i];
            string status;
            Color col;
            if (!c.done) { status = "[FAIL] N/R"; col = UIMuted; }
            else if (c.correct && c.points >= PointsPerCheck - 0.01f) { status = "[PASS]"; col = UIGreen; }
            else if (c.correct) { status = "[PASS] " + Mathf.RoundToInt(c.points); col = UIGreen; }
            else if (c.points > 0f) { status = "[FAIL] " + Mathf.RoundToInt(c.points); col = UIAmber; }
            else { status = "[FAIL]"; col = UIRed; }
            dbRowStatus[i].text = status;
            dbRowStatus[i].color = col;
            dbRowChip[i].color = col;
            dbRowNote[i].text = c.note;
        }

        string verdict = passed ? "<color=#2ED573><b>CERTIFIED SAFE.</b></color> "
                       : survived ? "<color=#FCC721><b>RETAKE MANDATORY.</b></color> "
                       : "<color=#EB4D4B><b>CRITICAL FAILURE.</b></color> ";
        dbOutcome.text = verdict + outcomeReason + "  Pass mark: " + Mathf.RoundToInt(passPercent * 100f) + "% safety score and a successful evacuation.";

        SyncResults();
        dbSync.text = (lastSyncCloud ? "RECORDED  -  " : "OFFLINE  -  ") + syncStatus + "   |   TAP HERE FOR PDF REPORT";
        dbSync.color = lastSyncCloud ? UIGreen : UIAmber;
        if (dbSyncLed != null) dbSyncLed.color = lastSyncCloud ? UIGreen : UIAmber;
        PulseAlarm(stampCol, 0.25f, 0.7f);

        // Verdict signature: the certificate stamp lands with its own audio + haptic.
        if (passed) { Play(clipPass, 1f); Buzz(Haptic.Success); }
        else if (survived) { Play(clipBeep, 1f); Buzz(Haptic.Warning); }
        else { Play(clipBad, 1f); Buzz(Haptic.Failure); }

        debriefRoot.SetActive(true);
        debriefRoot.transform.SetAsLastSibling();
        StartCoroutine(PopIn(debriefRoot.transform.GetChild(0)));
    }

    void SyncResults()
    {
        if (resultsSynced) return;
        resultsSynced = true;
        int correct = CorrectDecisions();
        int pct = Mathf.RoundToInt(SafetyPoints() / (PointsPerCheck * TotalDecisions) * 100f);

        // Local backup so results survive offline sessions.
        PlayerPrefs.SetInt("CMVR_LastDecisions", correct);
        PlayerPrefs.SetInt("CMVR_LastSafetyPct", pct);
        PlayerPrefs.SetFloat("CMVR_LastTime", elapsed);
        PlayerPrefs.SetInt("CMVR_LastSurvived", survived ? 1 : 0);
        PlayerPrefs.SetInt("CMVR_LastSmokeMazeCleared", smokeMazeCleared ? 1 : 0);
        PlayerPrefs.SetString("CMVR_LastTraineeId", traineeId);
        PlayerPrefs.SetString(LastScenarioPrefKey, ScenarioCode);
        PlayerPrefs.Save();
        lastSyncCloud = false;

        try
        {
            if (BackendSync.Instance != null)
            {
                BackendSync.SessionCompetency[] competencyPayload = new BackendSync.SessionCompetency[TotalDecisions];
                for (int i = 0; i < TotalDecisions; i++)
                {
                    competencyPayload[i] = new BackendSync.SessionCompetency
                    {
                        code = comps[i].code,
                        title = comps[i].title,
                        correct = comps[i].correct,
                        points = comps[i].points,
                        maxPoints = PointsPerCheck,
                        note = comps[i].note
                    };
                }

                bool passed = survived && (SafetyPoints() / (PointsPerCheck * TotalDecisions)) >= passPercent;
                BackendSync.Instance.EndSession(correct, TotalDecisions, elapsed, passPercent, passed,
                                                competencyPayload, outcomeReason, 0);
                lastSyncCloud = true;
                syncStatus = "[" + ScenarioCode + "] Session " + BackendSync.Instance.ActiveSessionId +
                             " recorded: " + correct + "/" + TotalDecisions + " decisions, " + pct + "% safety score.";
            }
            else syncStatus = "Standalone mode: BackendSync not present - results saved on this device only.";
        }
        catch (System.Exception e)
        {
            syncStatus = "Cloud sync failed (" + e.Message + ") - results saved on this device.";
            Debug.LogWarning("[MineSimulationManager] BackendSync failed: " + e);
        }
    }

    void SaveAndReturn()
    {
        SyncResults();
        ReturnToMenu();
    }

    void OpenSessionReport()
    {
        if (BackendSync.Instance == null) return;
        string url = BackendSync.Instance.GetReportUrl();
        if (string.IsNullOrEmpty(url))
        {
            ShowToast("No recorded session yet.", 2.5f);
            return;
        }
        Application.OpenURL(url);
        ShowToast("Opening session report in browser...", 2.5f);
    }

    void ReturnToMenu()
    {
        if (!string.IsNullOrEmpty(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            SceneManager.LoadScene(mainMenuSceneName);
        else
            SceneManager.LoadScene(0);
    }
    // =====================================================================================
    //  AR WALK MULTIPLIER   (Classic VR Mode never reaches the body of this method)
    // v6: helmet-mounted cap lamp with physical lag + walking sway, camera-facing lamp/beacon
    // halos that track each light's live intensity, and the dust-mote emitter kept on the camera.
    void UpdateAtmosphere(float dt)
    {
        if (cam == null) return;
        if (capLamp != null)
        {
            Quaternion target = cam.transform.rotation;
            if (!capLampRotInit) { capLampRot = target; capLampRotInit = true; }
            capLampRot = Quaternion.Slerp(capLampRot, target, 1f - Mathf.Exp(-11f * dt));
            capLampSwayPhase += dt * (moving ? 7.5f : 1.3f);
            float amp = moving ? 1.4f : 0.35f;
            Quaternion sway = Quaternion.Euler(Mathf.Sin(capLampSwayPhase) * amp * 0.6f, Mathf.Sin(capLampSwayPhase * 0.5f) * amp, 0f);
            capLamp.transform.rotation = capLampRot * sway;
        }
        glows.Update(cam, 1f);
        if (dustMotes != null && dustMotes.transform.parent != cam.transform)
            dustMotes.transform.SetParent(cam.transform, false);
    }

    // =====================================================================================
    //  1 physical metre walked in (X, Z) advances the camera AND basePos by arWalkMultiplier
    //  virtual metres (default 3) via arCameraOffset. Y (head height) stays 1:1.
    void LateUpdate()
    {
        UpdateAtmosphere(Time.deltaTime);
        ApplyARWalkMultiplierAndSync();
    }
    // =====================================================================================
    //  EDITOR DEVELOPER PANEL
    // =====================================================================================
#if UNITY_EDITOR
    void OnGUI()
    {
        if (Event.current != null && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F12)
            showDebugPanel = !showDebugPanel;

        if (!showDebugPanel || debriefOpen) return;
        GUILayout.BeginArea(new Rect(Screen.width - 260, Screen.height * 0.35f, 250, 280), GUI.skin.box);
        GUILayout.Label("DEV  |  " + phase + "  |  z " + basePos.z.ToString("0.0") + "  x " + basePos.x.ToString("0.0"));
        GUILayout.Label("Pts " + SafetyPoints().ToString("0") + "  |  O2 " + gasTimer.ToString("0.0") + "s  |  " + FormatTime(elapsed));
        if (GUILayout.Button("1  Strata sounding (stand at barrier)")) { basePos = new Vector3(0f, EyeHeight, SoundingGateZ - 0.3f); yaw = 0f; pitch = -35f; }
        if (GUILayout.Button("2  Skip to cave-in") && !caveInStarted)
        {
            if (!soundingDone) { Record(0, true, PointsPerCheck, "[DEV] skipped"); CompleteSounding(); }
            basePos = new Vector3(0f, EyeHeight, CaveTriggerZ + 0.1f);
        }
        if (GUILayout.Button("3  Skip to gas leak") && !gasStarted && !decisionOpen)
        {
            if (!soundingDone) { Record(0, true, PointsPerCheck, "[DEV] skipped"); CompleteSounding(); }
            Record(1, true, PointsPerCheck, "[DEV] skipped");
            basePos = new Vector3(0f, EyeHeight, CaveTriggerZ + 0.5f);
            StartCoroutine(GasSequence());
        }
        if (GUILayout.Button("4  Don self-rescuer") && gasStarted && !maskOn)
        {
            basePos = new Vector3(0.8f, EyeHeight, StationZ - 1.2f);
            StartCoroutine(DonRespirator());
        }
        if (GUILayout.Button("5  Teleport to T-junction") && maskOn && phase == Phase.Wayfinding)
        { basePos = new Vector3(0f, EyeHeight, XcutZ - 1.2f); yaw = 0f; pitch = 0f; }
        if (GUILayout.Button("6  Teleport to shaft landing") && maskOn && phase == Phase.Wayfinding)
        { basePos = new Vector3(ShaftX - 2.5f, EyeHeight, XcutZ); yaw = 90f; pitch = 0f; }
        if (GUILayout.Button("Show debrief now")) { survived = maskOn; outcomeReason = "[DEV] Debrief forced."; ShowDebrief(); }
        GUILayout.EndArea();
    }
#endif
}

// =====================================================================================
//  CmvrCaveKit (v6) - shared underground architecture toolkit
//  Used by MineSimulationManager (Scenario 01) and BlastingSimulationManager (Scenario 02).
//
//  Runtime-generated assets are handed back through a caller-owned
//  List<UnityEngine.Object>, so each scene destroys exactly what it created in OnDestroy():
//   - Tileable PBR surface sets: albedo + tangent-space normal map (_BumpMap) +
//     metallic/smoothness map (_MetallicGlossMap) for coal, shale, gravel, timber,
//     rusted steel, galvanised wire mesh, ribbed vent duct, painted pipe, concrete,
//     ballast and armoured cable.
//   - Continuous vertex-displaced tunnel shells (multi-octave 3D noise, coal-seam strata
//     ledges, rubble-filled floor/rib corners, drainage channel + wet seepage patches,
//     arched fractured roof) with recalculated normals + tangents and baked vertex-colour
//     ambient occlusion in four sub-meshes: dry floor, wet floor, coal rib, roof rock.
//   - Swept meshes: chamfered steel I-beam arches, rough-hewn timber, rails, pipes,
//     sagging armoured cable, hand wheels; displaced rock blobs; wedges and halo billboards.
// =====================================================================================
internal static class CmvrCaveKit
{
    // ------------------------------------------------------------------ shaders / assets
    public static Shader FindShader(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Shader s = Shader.Find(names[i]);
            if (s != null && s.isSupported) return s;
        }
        return null;
    }

    public static T Track<T>(List<UnityEngine.Object> track, T asset) where T : UnityEngine.Object
    {
        if (asset != null && track != null) track.Add(asset);
        return asset;
    }

    public static void SetColor(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    // ------------------------------------------------------------------ noise
    static float Hash(int x, int y, int z, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    public static float Hash01(int x, int y, int seed) { return Hash(x, y, 0, seed); }

    static float Smooth(float t) { return t * t * (3f - 2f * t); }

    static int Wrap(int i, int p)
    {
        int r = i % p;
        return r < 0 ? r + p : r;
    }

    // Trilinear value noise in [0, 1].
    public static float Noise3(float x, float y, float z, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), z0 = Mathf.FloorToInt(z);
        float fx = Smooth(x - x0), fy = Smooth(y - y0), fz = Smooth(z - z0);
        float a = Mathf.Lerp(Hash(x0, y0, z0, seed), Hash(x0 + 1, y0, z0, seed), fx);
        float b = Mathf.Lerp(Hash(x0, y0 + 1, z0, seed), Hash(x0 + 1, y0 + 1, z0, seed), fx);
        float c = Mathf.Lerp(Hash(x0, y0, z0 + 1, seed), Hash(x0 + 1, y0, z0 + 1, seed), fx);
        float d = Mathf.Lerp(Hash(x0, y0 + 1, z0 + 1, seed), Hash(x0 + 1, y0 + 1, z0 + 1, seed), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
    }

    // Multi-octave 3D fBm in [0, 1]. Sampled in mine space, so neighbouring meshes match at seams.
    public static float Fbm3(Vector3 p, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f, f = 1f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Noise3(p.x * f, p.y * f, p.z * f, seed + i * 31);
            norm += amp;
            amp *= 0.5f;
            f *= 2.03f;
        }
        return sum / norm;
    }

    // Tileable 2D value noise / fBm (period in cells) for seamless textures.
    public static float TileNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = Smooth(x - x0), fy = Smooth(y - y0);
        int xa = Wrap(x0, period), xb = Wrap(x0 + 1, period), ya = Wrap(y0, period), yb = Wrap(y0 + 1, period);
        float a = Mathf.Lerp(Hash(xa, ya, 0, seed), Hash(xb, ya, 0, seed), fx);
        float b = Mathf.Lerp(Hash(xa, yb, 0, seed), Hash(xb, yb, 0, seed), fx);
        return Mathf.Lerp(a, b, fy);
    }

    public static float TileFbm(float u, float v, int basePeriod, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int per = basePeriod;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * TileNoise(u * per, v * per, per, seed + i * 31);
            norm += amp;
            amp *= 0.5f;
            per *= 2;
        }
        return sum / norm;
    }

    // Tileable Worley (cellular) noise: distance to the nearest feature point in cell units.
    public static float Worley(float u, float v, int period, int seed, out float cellHash)
    {
        float x = u * period, y = v * period;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        float best = 9f;
        cellHash = 0f;
        for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int gx = cx + ox, gy = cy + oy;
                int wx = Wrap(gx, period), wy = Wrap(gy, period);
                float px = gx + 0.12f + 0.76f * Hash(wx, wy, 1, seed);
                float py = gy + 0.12f + 0.76f * Hash(wx, wy, 2, seed);
                float dx = px - x, dy = py - y;
                float d = dx * dx + dy * dy;
                if (d < best)
                {
                    best = d;
                    cellHash = Hash(wx, wy, 3, seed);
                }
            }
        return Mathf.Sqrt(best);
    }

    // Black-body colour temperature -> linear-ish RGB (Tanner Helland fit).
    public static Color Kelvin(float kelvin)
    {
        float t = Mathf.Clamp(kelvin, 1000f, 40000f) / 100f;
        float r, g, b;
        if (t <= 66f)
        {
            r = 255f;
            g = 99.4708025861f * Mathf.Log(t) - 161.1195681661f;
        }
        else
        {
            r = 329.698727446f * Mathf.Pow(t - 60f, -0.1332047592f);
            g = 288.1221695283f * Mathf.Pow(t - 60f, -0.0755148492f);
        }
        if (t >= 66f) b = 255f;
        else if (t <= 19f) b = 0f;
        else b = 138.5177312231f * Mathf.Log(t - 10f) - 305.0447927307f;
        return new Color(Mathf.Clamp01(r / 255f), Mathf.Clamp01(g / 255f), Mathf.Clamp01(b / 255f), 1f);
    }

    // ------------------------------------------------------------------ PBR surfaces
    public sealed class Surface
    {
        public string name;
        public Texture2D albedo, normal, mask;
    }

    public delegate void SurfaceFn(float u, float v, int x, int y, out float height, out Color albedo, out float smooth, out float metal);

    // Builds a tileable albedo (sRGB), a tangent-space normal map (linear, derived from the height
    // field with wrapped central differences) and a metallic (R) / smoothness (A) map (linear).
    public static Surface MakeSurface(List<UnityEngine.Object> track, string name, int size, float normalStrength, SurfaceFn fn)
    {
        int n = size * size;
        float[] h = new float[n];
        Color[] alb = new Color[n];
        Color[] msk = new Color[n];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                float hh, sm, me;
                Color c;
                fn((x + 0.5f) / size, (y + 0.5f) / size, x, y, out hh, out c, out sm, out me);
                h[i] = hh;
                alb[i] = c;
                msk[i] = new Color(Mathf.Clamp01(me), 1f, 0f, Mathf.Clamp01(sm));
            }

        Color[] nrm = new Color[n];
        float s = normalStrength * size / 128f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                float hl = h[y * size + Wrap(x - 1, size)], hr = h[y * size + Wrap(x + 1, size)];
                float hd = h[Wrap(y - 1, size) * size + x], hu = h[Wrap(y + 1, size) * size + x];
                Vector3 nv = new Vector3((hl - hr) * s, (hd - hu) * s, 1f).normalized;
                float nx = nv.x * 0.5f + 0.5f, ny = nv.y * 0.5f + 0.5f, nz = nv.z * 0.5f + 0.5f;
#if UNITY_ANDROID && !UNITY_EDITOR
                // XYZ (UNITY_NO_DXT5nm) reads RGB; DXT5nm-style ASTC encoding reads AG -> A = X covers both.
                nrm[i] = new Color(nx, ny, nz, nx);
#else
                // Desktop / editor unpack (RG or AG with a *= r) needs A = 1.
                nrm[i] = new Color(nx, ny, nz, 1f);
#endif
            }

        Surface sf = new Surface { name = name };
        sf.albedo = Tex(track, name + "_Albedo", size, alb, false);
        sf.normal = Tex(track, name + "_Normal", size, nrm, true);
        sf.mask = Tex(track, name + "_MetalSmooth", size, msk, true);
        return sf;
    }

    static Texture2D Tex(List<UnityEngine.Object> track, string name, int size, Color[] px, bool linear)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true, linear);
        t.name = name;
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = linear ? 1 : 4;
        t.SetPixels(px);
        t.Apply(true, true);
        return Track(track, t);
    }

    public static Texture2D SoftDot(List<UnityEngine.Object> track, int size, float power)
    {
        Color[] px = new Color[size * size];
        float r0 = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - r0, y + 0.5f - r0).magnitude / r0;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), power);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
        t.name = "SoftDot";
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.SetPixels(px);
        t.Apply(true, true);
        return Track(track, t);
    }

    // URP Lit (or Particles/Lit when per-vertex AO colour is needed) with albedo + normal + metal/smooth maps.
    // With _METALLICSPECGLOSSMAP, URP takes metallic from mask.R and multiplies mask.A by _Smoothness,
    // so 'smoothness' is the absolute target and the map adds per-texel variation.
    public static Material Pbr(List<UnityEngine.Object> track, string name, Surface s, Color tint, float tiling, float smoothness,
                               float bump, bool vertexColor, float metal = 0f)
    {
        Shader sh = vertexColor
            ? FindShader("Universal Render Pipeline/Particles/Lit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard")
            : FindShader("Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard");
        if (sh == null) sh = FindShader("Sprites/Default");
        Material m = Track(track, new Material(sh));
        m.name = name;
        SetColor(m, tint);
        Vector2 sc = Vector2.one * tiling;
        if (s != null)
        {
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", s.albedo); m.SetTextureScale("_BaseMap", sc); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", s.albedo); m.SetTextureScale("_MainTex", sc); }
            if (bump > 0f && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", s.normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", s.mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_METALLICGLOSSMAP");
            }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        }
        else if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", smoothness);
        return m;
    }

    public static void MakeCutout(Material m, float cutoff)
    {
        if (m == null) return;
        if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
        if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", cutoff);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
    }

    // Additive soft glow (halos and dust motes). Falls back to the always-present
    // Sprites/Default (alpha blended) if the URP particle shader was stripped from the build.
    public static Material Additive(List<UnityEngine.Object> track, string name, Texture tex, Color c)
    {
        Shader sh = FindShader("Universal Render Pipeline/Particles/Unlit", "Sprites/Default", "Universal Render Pipeline/Unlit");
        Material m = Track(track, new Material(sh));
        m.name = name;
        if (sh != null && sh.name == "Universal Render Pipeline/Particles/Unlit")
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
        }
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
        if (tex != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        }
        SetColor(m, c);
        return m;
    }

    // Underground reflection environment: a tiny warm, dim cubemap so wet floors and steel
    // reflect lamp-lit rock instead of the default bright sky.
    public static void ApplyUndergroundReflections(List<UnityEngine.Object> track, Color roofGlow, Color floorTone, float intensity)
    {
        const int S = 16;
        Cubemap cube = Track(track, new Cubemap(S, TextureFormat.RGBA32, false));
        cube.name = "UndergroundReflection";
        Color[] px = new Color[S * S];
        CubemapFace[] faces = { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
        for (int f = 0; f < 6; f++)
        {
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float up;
                    if (faces[f] == CubemapFace.PositiveY) up = 1f;
                    else if (faces[f] == CubemapFace.NegativeY) up = 0f;
                    else up = 1f - (y + 0.5f) / S;   // cubemap rows run top -> bottom on the side faces
                    float spot = Hash(x / 4, y / 4, f, 99) > 0.8f ? 0.35f : 0f;
                    Color c = Color.Lerp(floorTone, roofGlow, Mathf.SmoothStep(0f, 1f, up)) * (1f + spot * up);
                    c.a = 1f;
                    px[y * S + x] = c;
                }
            cube.SetPixels(px, faces[f]);
        }
        cube.Apply(false, true);
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = cube;
        RenderSettings.reflectionIntensity = intensity;
    }

    // ------------------------------------------------------------------ material library
    public sealed class Library
    {
        public Surface coal, rock, gravel, timber, rust, galv, duct, paint, concrete, ballast, armour;
        public Material shellFloor, shellWet, shellRib, shellRoof;   // vertex-colour AO cave shell
        public Material coalM, rockM, gravelM, timberM, sleeperM, steelM, railM, boltM, galvMesh, ductM,
                        airPipeM, waterPipeM, cableM, porcelainM, ballastM, concreteM, brassM, darkM, redPaintM;
        public Texture2D soft;
        public readonly Dictionary<Texture2D, Surface> byAlbedo = new Dictionary<Texture2D, Surface>();

        public Material[] Shell() { return new[] { shellFloor, shellWet, shellRib, shellRoof }; }
    }

    public static Mesh ResourceMesh(string path)
    {
        return Resources.Load<GameObject>(path).GetComponentInChildren<MeshFilter>().sharedMesh;
    }

    public static Surface LoadGeology(string name)
    {
        string path = "Geology/" + name;
        return new Surface {
            name = name,
            albedo = Resources.Load<Texture2D>(path + "Color"),
            normal = Resources.Load<Texture2D>(path + "Normal"),
            mask = Resources.Load<Texture2D>(path + "Mask")
        };
    }

    // Unity SmoothStep interpolates output values. Texture masks need input thresholds.
    static float MaskRamp(float low, float high, float value)
        => Smooth(Mathf.InverseLerp(low, high, value));

    public static Library BuildLibrary(List<UnityEngine.Object> track)
    {
        Library L = new Library();

        L.coal = LoadGeology("BandedCoal");
        L.rock = LoadGeology("RoofShale");

        // Floor: rounded gravel in coal-dust mud. Crevices hold moisture (higher smoothness).
        L.gravel = MakeSurface(track, "Gravel", 256, 7f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float cell, cell2;
            float d = Worley(u, v, 22, 41, out cell);
            float d2 = Worley(u, v, 47, 43, out cell2);
            float stone = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.62f, d));
            float small = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.5f, d2));
            float mud = TileFbm(u, v, 3, 3, 9);
            float fines = MaskRamp(0.38f, 0.69f, mud);
            h = Mathf.Lerp(stone * 0.42f + small * 0.18f, 0.23f + small * 0.06f, fines) + mud * 0.15f;
            float tone = 0.55f + cell * 0.6f;
            float b = (0.07f + 0.085f * tone) * (0.55f + 0.45f * Mathf.Max(stone, small * 0.7f)) + mud * 0.03f;
            c = new Color(b * (1.04f + cell2 * 0.06f), b, b * 0.88f, 1f);
            sm = Mathf.Lerp(0.74f - stone * 0.36f, 0.88f, fines);
            me = 0f;
        });

        // Timber: rough-sawn grain along V, drying checks and knots.
        L.timber = MakeSurface(track, "Timber", 128, 5f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float n = TileFbm(u, v, 4, 4, 63);
            float grain = Mathf.Sin((u * 18f + n * 4f) * Mathf.PI) * 0.5f + 0.5f;
            float cu = u * 5f + (TileFbm(u, v, 2, 2, 64) - 0.5f) * 0.3f;
            float check = (1f - MaskRamp(0f, 0.025f, Mathf.Abs(cu - Mathf.Round(cu)))) * (TileFbm(u, v, 3, 2, 65) > 0.52f ? 1f : 0f);
            float kc;
            float kd = Worley(u, v, 3, 66, out kc);
            float knot = kc > 0.6f ? 1f - MaskRamp(0.05f, 0.16f, kd) : 0f;
            h = grain * 0.3f + n * 0.4f - check * 0.55f - knot * 0.25f;
            float k = (0.62f + grain * 0.3f + (TileFbm(u, v, 16, 2, 3) - 0.5f) * 0.12f) * (1f - check * 0.6f) * (1f - knot * 0.45f);
            c = new Color(0.43f * k, 0.29f * k, 0.16f * k, 1f);
            sm = 0.35f + grain * 0.25f;
            me = 0f;
        });

        // Oxidised steel: mill-scale with rust blooms and pitting. Metallic where clean.
        L.rust = MakeSurface(track, "RustSteel", 128, 4.5f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float n = TileFbm(u, v, 4, 5, 87);
            float r = MaskRamp(0.45f, 0.68f, n);
            float pit = Worley(u, v, 32, 7, out _);
            float pits = 1f - MaskRamp(0.05f, 0.2f, pit);
            h = n * 0.4f + r * 0.35f - pits * 0.3f * r;
            Color steel = new Color(0.30f, 0.31f, 0.33f) * (0.85f + TileFbm(u, v, 16, 2, 4) * 0.3f);
            Color rust = new Color(0.42f, 0.19f, 0.07f) * (0.8f + TileFbm(u, v, 8, 3, 6) * 0.4f);
            c = Color.Lerp(steel, rust, r);
            c.a = 1f;
            sm = Mathf.Lerp(0.85f, 0.3f, r);
            me = Mathf.Lerp(0.85f, 0.12f, r);
        });

        // Galvanised weld-mesh (alpha = wire): 4 x 4 cells per tile, rust bleeding at the welds.
        L.galv = MakeSurface(track, "WireMesh", 128, 4f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float gu = u * 4f, gv = v * 4f;
            float du = Mathf.Abs(gu - Mathf.Round(gu)), dv = Mathf.Abs(gv - Mathf.Round(gv));
            float wu = 1f - MaskRamp(0.025f, 0.055f, du);
            float wv = 1f - MaskRamp(0.025f, 0.055f, dv);
            float wire = Mathf.Max(wu, wv);
            float weld = wu * wv;
            float rustA = Mathf.Clamp01(weld * 0.8f + (TileFbm(u, v, 8, 3, 71) - 0.55f) * 2f);
            h = wire * 0.6f + weld * 0.4f;
            Color g = Color.Lerp(new Color(0.55f, 0.56f, 0.58f), new Color(0.36f, 0.2f, 0.09f), rustA);
            c = new Color(g.r, g.g, g.b, wire);
            sm = Mathf.Lerp(0.8f, 0.3f, rustA);
            me = Mathf.Lerp(0.8f, 0.1f, rustA);
        });

        // Flexible vent duct: 12 corrugations per tile, coal-dust streaks.
        L.duct = MakeSurface(track, "VentDuct", 128, 6f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float rib = 0.5f + 0.5f * Mathf.Cos(v * Mathf.PI * 2f * 12f);
            float dirt = TileFbm(u, v, 4, 4, 91);
            float streak = TileFbm(u * 0.25f, v, 1, 3, 92);
            h = rib * 0.75f + dirt * 0.25f;
            float k = (0.72f + 0.28f * rib) * (1f - Mathf.Clamp01((dirt - 0.45f) * 1.4f) * 0.55f) * (0.8f + streak * 0.2f);
            c = new Color(0.88f * k, 0.6f * k, 0.1f * k, 1f);
            sm = 0.45f + 0.4f * rib;
            me = 0f;
        });

        // Chipped industrial paint over rust (tint picks the paint colour).
        L.paint = MakeSurface(track, "ChippedPaint", 128, 3.5f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float n = TileFbm(u, v, 4, 5, 131);
            float chip = MaskRamp(0.6f, 0.66f, n);
            float grime = TileFbm(u, v, 2, 3, 132);
            h = (1f - chip) * 0.5f + grime * 0.2f;
            Color paint = Color.white * (0.82f + 0.18f * (1f - grime));
            Color rust = new Color(0.35f, 0.18f, 0.08f);
            c = Color.Lerp(paint, rust, chip);
            c.a = 1f;
            sm = Mathf.Lerp(0.75f, 0.25f, chip);
            me = Mathf.Lerp(0.15f, 0.5f, chip);
        });

        L.concrete = MakeSurface(track, "Concrete", 128, 3.5f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float n = TileFbm(u, v, 8, 4, 101);
            float pore = Worley(u, v, 40, 102, out _);
            float pores = 1f - MaskRamp(0.04f, 0.12f, pore);
            h = n * 0.6f - pores * 0.4f;
            float b = 0.3f + n * 0.14f - pores * 0.08f;
            c = new Color(b, b * 0.98f, b * 0.95f, 1f);
            sm = 0.35f + n * 0.2f;
            me = 0f;
        });

        // Crushed-stone ballast: angular grey stones.
        L.ballast = MakeSurface(track, "Ballast", 128, 7f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float cell;
            float d = Worley(u, v, 14, 151, out cell);
            float stone = 1f - Mathf.Pow(Mathf.Clamp01(d * 1.6f), 1.5f);
            float dust = TileFbm(u, v, 4, 3, 152);
            h = stone * 0.8f + dust * 0.2f;
            float b = (0.16f + cell * 0.14f) * (0.55f + 0.45f * stone);
            c = new Color(b * 0.98f, b, b * 1.04f, 1f);
            sm = 0.3f + (1f - stone) * 0.4f;
            me = 0f;
        });

        // Armoured cable: helical galvanised wires under a tar coat.
        L.armour = MakeSurface(track, "ArmourCable", 64, 4f, (float u, float v, int x, int y, out float h, out Color c, out float sm, out float me) =>
        {
            float hel = 0.5f + 0.5f * Mathf.Sin((u * 8f + v * 8f) * Mathf.PI * 2f);
            h = hel;
            float b = 0.06f + hel * 0.06f;
            c = new Color(b, b, b * 1.05f, 1f);
            sm = 0.4f + hel * 0.4f;
            me = 0.3f + hel * 0.3f;
        });

        L.soft = SoftDot(track, 64, 2.2f);
        foreach (Surface s in new[] { L.coal, L.rock, L.gravel, L.timber, L.rust, L.galv, L.duct, L.paint, L.concrete, L.ballast, L.armour })
            L.byAlbedo[s.albedo] = s;

        // Cave shell (Particles/Lit multiplies the baked vertex-colour AO; Lit fallback ignores it).
        L.shellFloor = Pbr(track, "ShellFloor", L.gravel, new Color(0.95f, 0.92f, 0.88f), 0.65f, 0.32f, 1.4f, true);
        L.shellWet = Pbr(track, "ShellWetFloor", L.gravel, new Color(0.40f, 0.40f, 0.43f), 0.65f, 0.78f, 0.55f, true);
        L.shellRib = Pbr(track, "ShellCoalRib", L.coal, Color.white, 0.55f, 0.54f, 1.2f, true);
        L.shellRoof = Pbr(track, "ShellRoofRock", L.rock, Color.white, 0.5f, 0.25f, 1.4f, true);

        L.coalM = Pbr(track, "Coal", L.coal, Color.white, 1f, 0.42f, 1.2f, false);
        L.rockM = Pbr(track, "Rock", L.rock, Color.white, 1f, 0.25f, 1.3f, false);
        L.gravelM = Pbr(track, "Gravel", L.gravel, Color.white, 1f, 0.3f, 1.2f, false);
        L.timberM = Pbr(track, "Timber", L.timber, Color.white, 1f, 0.14f, 1.3f, false);
        L.sleeperM = Pbr(track, "Sleeper", L.timber, new Color(0.62f, 0.56f, 0.5f), 1f, 0.2f, 1.3f, false);
        L.steelM = Pbr(track, "SteelSet", L.rust, Color.white, 1.4f, 0.55f, 1.2f, false);
        L.railM = Pbr(track, "Rail", L.rust, new Color(0.78f, 0.78f, 0.8f), 2f, 0.8f, 0.6f, false);
        L.boltM = Pbr(track, "Bolt", L.rust, new Color(0.6f, 0.6f, 0.6f), 2f, 0.5f, 0.8f, false);
        L.galvMesh = Pbr(track, "WeldMesh", L.galv, Color.white, 1f, 0.6f, 0.8f, false);
        MakeCutout(L.galvMesh, 0.5f);
        L.ductM = Pbr(track, "VentDuct", L.duct, Color.white, 1f, 0.45f, 1.4f, false);
        L.airPipeM = Pbr(track, "AirPipe", L.paint, new Color(0.86f, 0.58f, 0.1f), 1f, 0.55f, 0.9f, false);
        L.waterPipeM = Pbr(track, "WaterPipe", L.paint, new Color(0.14f, 0.36f, 0.62f), 1f, 0.55f, 0.9f, false);
        L.redPaintM = Pbr(track, "RedValve", L.paint, new Color(0.75f, 0.08f, 0.06f), 2f, 0.6f, 0.9f, false);
        L.cableM = Pbr(track, "ArmourCable", L.armour, Color.white, 1f, 0.55f, 1f, false);
        L.porcelainM = Pbr(track, "Porcelain", null, new Color(0.9f, 0.88f, 0.82f), 1f, 0.9f, 0f, false, 0f);
        L.ballastM = Pbr(track, "Ballast", L.ballast, Color.white, 1f, 0.3f, 1.4f, false);
        L.concreteM = Pbr(track, "Concrete", L.concrete, Color.white, 1f, 0.25f, 1f, false);
        L.brassM = Pbr(track, "Brass", null, new Color(0.8f, 0.62f, 0.26f), 1f, 0.78f, 0f, false, 1f);
        L.darkM = Pbr(track, "DarkSteel", L.rust, new Color(0.35f, 0.36f, 0.38f), 2f, 0.5f, 0.6f, false);
        return L;
    }

    // ------------------------------------------------------------------ mesh builder
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>(1024);
        public readonly List<Vector2> uv = new List<Vector2>(1024);
        public readonly List<Color> col = new List<Color>(1024);
        public readonly List<int>[] sub;

        public MeshBuilder(int subMeshes)
        {
            sub = new List<int>[Mathf.Max(1, subMeshes)];
            for (int i = 0; i < sub.Length; i++) sub[i] = new List<int>(2048);
        }

        public int Vert(Vector3 p, Vector2 t, Color c)
        {
            v.Add(p);
            uv.Add(t);
            col.Add(c);
            return v.Count - 1;
        }

        public void Tri(int s, int a, int b, int c)
        {
            List<int> l = sub[s];
            l.Add(a); l.Add(b); l.Add(c);
        }

        // Unity front faces are clockwise; Cross(b - a, c - a) points to the front side.
        public void TriFacing(int s, int a, int b, int c, Vector3 facing)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, facing) < 0f) Tri(s, a, c, b);
            else Tri(s, a, b, c);
        }

        public void QuadFacing(int s, int a, int b, int c, int d, Vector3 facing)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]) + Vector3.Cross(v[c] - v[a], v[d] - v[a]);
            if (Vector3.Dot(n, facing) < 0f) { Tri(s, a, c, b); Tri(s, a, d, c); }
            else { Tri(s, a, b, c); Tri(s, a, c, d); }
        }

        public Mesh ToMesh(List<UnityEngine.Object> track, string name)
        {
            Mesh m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(col);
            m.subMeshCount = sub.Length;
            for (int i = 0; i < sub.Length; i++) m.SetTriangles(sub[i], i, false);
            m.RecalculateBounds();
            m.RecalculateNormals();
            m.RecalculateTangents();
            return Track(track, m);
        }
    }

    public static GameObject Spawn(string name, Transform parent, Mesh mesh, Material[] mats, Vector3 localPos, Quaternion localRot, Vector3 localScale)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = localRot;
        g.transform.localScale = localScale;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return g;
    }

    public static GameObject Spawn(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot)
    {
        return Spawn(name, parent, mesh, new[] { mat }, localPos, localRot, Vector3.one);
    }

    // ------------------------------------------------------------------ cave tunnel shell
    public sealed class Tunnel
    {
        public Vector3 origin;              // floor centre-line at along = 0 (mine space)
        public Vector3 axis = Vector3.forward;
        public float length = 10f;
        public float halfWidth = 2.38f;
        public float shoulderY = 2.6f;
        public float crownY = 3.52f;
        public int seed = 1;
        public float wallRelief = 0.42f;    // max outward rib displacement (never intrudes inward)
        public float roofRelief = 0.2f;
        public float strataBand = 0.42f;    // coal-seam bed thickness
        public float step = 0.25f;
        public bool capStart, capEnd;
        public float capRelief = 0.35f;
        public float capFlatRadius;         // undisturbed area round the face centre (blast face)
        public float drainOffset = float.NaN;
        public float ballastHalfWidth = 0.95f;
        public float puddles = 0.35f;
        public readonly List<Vector4> openings = new List<Vector4>();   // (side +1 right / -1 left, along0, along1, 0)

        public const int SubFloor = 0, SubWet = 1, SubRib = 2, SubRoof = 3;
        const int NF = 19, NW = 15, NR = 21;
        static readonly Color AoDeep = new Color(0.25f, 0.25f, 0.28f, 1f);

        Vector3 ax, rgt;

        public Vector3 Right { get { return Vector3.Cross(Vector3.up, axis.normalized).normalized; } }

        void Frame()
        {
            ax = axis.normalized;
            rgt = Vector3.Cross(Vector3.up, ax).normalized;
        }

        Vector3 P(float along, float lat, float y) { return origin + ax * along + rgt * lat + Vector3.up * y; }

        public bool InOpening(int side, float along, float margin)
        {
            for (int i = 0; i < openings.Count; i++)
            {
                Vector4 o = openings[i];
                if (Mathf.RoundToInt(o.x) == side && along > o.y - margin && along < o.z + margin) return true;
            }
            return false;
        }

        // 0..1 rib relief: broad bulges + per-bed strata ledges + fine fracture noise.
        float RibRelief(Vector3 p, float y)
        {
            float big = Fbm3(p * 0.33f, 3, seed);
            float warp = (Fbm3(p * 0.9f, 2, seed + 5) - 0.5f) * 0.3f;
            // Bedding dips gradually along the roadway and steps at irregular joints.
            float dip = Fbm3(new Vector3(p.x, 0f, p.z) * 0.16f, 2, seed + 73);
            float bandF = (y + warp + 0.58f * dip) / strataBand;
            int band = Mathf.FloorToInt(bandF);
            float frac = bandF - band;
            float a = Hash01(band, 7, seed), b = Hash01(band + 1, 7, seed);
            float ledge = Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.73f, 0.97f, frac))) * (0.55f + 0.45f * Fbm3(p * 0.45f, 2, seed + 9));
            float fine = Fbm3(p * 2.4f, 2, seed + 11);
            return Mathf.Clamp01(big * 0.48f + ledge * 0.34f + fine * 0.18f);
        }

        float RoofRelief(Vector3 p)
        {
            float r = Fbm3(p * 0.45f, 3, seed + 17) * 0.6f + Fbm3(p * 1.8f, 2, seed + 19) * 0.4f;
            // Slabby fracture: quantise softly into plates.
            float q = Mathf.Floor(r * 5f) / 5f;
            float joint = Mathf.Abs(Fbm3(new Vector3(p.x * 0.95f, 0f, p.z * 0.52f), 2, seed + 79) - 0.5f);
            return Mathf.Clamp01(Mathf.Lerp(r, q, 0.6f) + 0.18f * (1f - Mathf.InverseLerp(0.015f, 0.11f, joint)));
        }

        float FloorY(float along, float lat, out float wetness)
        {
            Vector3 p = P(along, lat, 0f);
            float al = Mathf.Abs(lat);
            int side = lat >= 0f ? 1 : -1;
            float y = -0.015f - 0.04f * Fbm3(p * 1.2f, 2, seed + 23);
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfWidth - 0.55f, halfWidth, al)) * (0.06f + 0.18f * Fbm3(p * 1.7f, 2, seed + 29));
            if (InOpening(side, along, 0.4f)) rise = 0f;
            y += rise;
            if (al < ballastHalfWidth) y = Mathf.Min(y, -0.02f);
            wetness = 0f;
            if (!float.IsNaN(drainOffset))
            {
                float dd = Mathf.Abs(lat - drainOffset);
                float ch = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.22f, dd));
                y -= 0.07f * ch;
                wetness = Mathf.Max(wetness, ch);
            }
            if (al > ballastHalfWidth + 0.05f && al < halfWidth - 0.15f)
            {
                float pud = Fbm3(new Vector3(p.x * 0.55f, 0f, p.z * 0.55f), 3, seed + 31);
                float seep = (al > halfWidth - 0.6f) ? Fbm3(new Vector3(p.x * 0.25f, 3f, p.z * 0.25f), 2, seed + 37) : 0f;
                float w = Mathf.Max(Mathf.InverseLerp(1f - puddles * 0.55f, 1f - puddles * 0.45f, pud), Mathf.InverseLerp(0.56f, 0.6f, seep));
                if (w > 0f) y -= 0.012f * w;
                wetness = Mathf.Max(wetness, w);
            }
            return y;
        }

        float RibFade(float yAboveFloor) { return Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0f, 1f, yAboveFloor / 0.6f)); }

        Vector3 RibVertex(float along, int side, float y, float floorY, out float relief01)
        {
            Vector3 b = P(along, side * halfWidth, y);
            relief01 = RibRelief(b, y);
            float d = wallRelief * relief01 * RibFade(y - floorY);
            return P(along, side * (halfWidth + d), y);
        }

        Vector3 RoofVertex(float along, float theta, float dTopR, float dTopL, out float relief01, out float edge)
        {
            float a = halfWidth, bb = crownY - shoulderY;
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta);
            float lat = a * c, y = shoulderY + bb * s;
            Vector2 n = new Vector2(bb * c, a * s).normalized;
            Vector3 basePt = P(along, lat, y);
            relief01 = RoofRelief(basePt);
            edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(theta, Mathf.PI - theta) / 0.45f);
            float side = theta < Mathf.PI * 0.5f ? dTopR : dTopL;
            float d = Mathf.Lerp(side, roofRelief * relief01, edge);
            return basePt + (rgt * n.x + Vector3.up * n.y) * d;
        }

        // Analytic surface probes for prop placement (rock bolts, cable brackets, wedges).
        public Vector3 FloorPoint(float along, float lateral)
        {
            Frame();
            return P(along, lateral, FloorY(along, lateral, out _));
        }

        public Vector3 RibPoint(float along, int side, float y)
        {
            Frame();
            float wet;
            float fy = FloorY(along, side * halfWidth, out wet);
            float r;
            return RibVertex(along, side, Mathf.Max(y, fy), fy, out r);
        }

        public Vector3 RoofPoint(float along, float lat)
        {
            Frame();
            float wet, r, e;
            float fyR = FloorY(along, halfWidth, out wet), fyL = FloorY(along, -halfWidth, out wet);
            float dR, dL;
            Vector3 tr = RibVertex(along, 1, shoulderY, fyR, out r);
            Vector3 tl = RibVertex(along, -1, shoulderY, fyL, out r);
            dR = Vector3.Dot(tr - origin - ax * along, rgt) - halfWidth;
            dL = -Vector3.Dot(tl - origin - ax * along, rgt) - halfWidth;
            float theta = Mathf.Acos(Mathf.Clamp(lat / halfWidth, -1f, 1f));
            return RoofVertex(along, theta, dR, dL, out r, out e);
        }

        public Vector3 Inward(float lat) { Frame(); return lat >= 0f ? -rgt : rgt; }

        // Bake metre-scale variation into the shell once. The normal maps carry fine detail.
        Color RibTint(Vector3 p, float bedY, float ao)
        {
            float bed = Fbm3(new Vector3(p.x * 0.21f, bedY / strataBand, p.z * 0.21f), 2, seed + 101);
            float runoff = Fbm3(new Vector3(p.x * 1.65f, p.y * 0.22f, p.z * 1.65f), 2, seed + 103);
            float stain = MaskRamp(0.53f, 0.76f, runoff);
            Color strata = Color.Lerp(new Color(0.57f, 0.61f, 0.67f), Color.white, MaskRamp(0.24f, 0.73f, bed));
            return Color.Lerp(AoDeep, Color.white, ao) * strata
                * Color.Lerp(Color.white, new Color(0.76f, 0.60f, 0.48f), stain);
        }

        public Mesh Build(List<UnityEngine.Object> track, string name)
        {
            Frame();
            int rings = Mathf.Max(2, Mathf.CeilToInt(length / step) + 1);
            int per = NF + NW + NR + NW;
            int oR = NF, oF = NF + NW, oL = NF + NW + NR;
            MeshBuilder b = new MeshBuilder(4);
            int[,] idx = new int[rings, per];
            Vector3[,] pos = new Vector3[rings, per];
            float[,] wetQ = new float[rings, NF];

            Vector3[] ribR = new Vector3[NW], ribL = new Vector3[NW];
            float[] ribRr = new float[NW], ribLr = new float[NW];

            for (int i = 0; i < rings; i++)
            {
                float s = length * i / (rings - 1);
                float wetE;
                float fyR = FloorY(s, halfWidth, out wetE), fyL = FloorY(s, -halfWidth, out wetE);
                for (int k = 0; k < NW; k++)
                {
                    float t = (float)k / (NW - 1);
                    ribR[k] = RibVertex(s, 1, Mathf.Lerp(fyR, shoulderY, t), fyR, out ribRr[k]);
                    ribL[k] = RibVertex(s, -1, Mathf.Lerp(fyL, shoulderY, t), fyL, out ribLr[k]);
                }
                float dR0 = Vector3.Dot(ribR[0] - origin - ax * s, rgt) - halfWidth;
                float dL0 = -Vector3.Dot(ribL[0] - origin - ax * s, rgt) - halfWidth;
                float dTopR = Vector3.Dot(ribR[NW - 1] - origin - ax * s, rgt) - halfWidth;
                float dTopL = -Vector3.Dot(ribL[NW - 1] - origin - ax * s, rgt) - halfWidth;

                // Floor (left -> right). End vertices coincide with the rib bottoms: watertight corners.
                for (int j = 0; j < NF; j++)
                {
                    float t = (float)j / (NF - 1);
                    Vector3 p;
                    float wet = 0f;
                    if (j == 0) p = ribL[0];
                    else if (j == NF - 1) p = ribR[0];
                    else
                    {
                        float lat = Mathf.Lerp(-(halfWidth + dL0), halfWidth + dR0, t);
                        float fy = FloorY(s, Mathf.Clamp(lat, -halfWidth, halfWidth), out wet);
                        p = P(s, lat, fy);
                    }
                    wetQ[i, j] = wet;
                    float latAbs = Mathf.Abs(Vector3.Dot(p - origin - ax * s, rgt));
                    float ao = 1f - 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfWidth - 0.75f, halfWidth + 0.1f, latAbs));
                    float dust = Fbm3(p * 0.87f, 3, seed + 41);
                    float path = MaskRamp(0.1f, 0.44f, Mathf.Abs(latAbs - ballastHalfWidth - 0.46f + (dust - 0.5f) * 0.36f));
                    float wear = ballastHalfWidth > 0f ? 1f - path : 0f;
                    ao *= 1f - 0.22f * wet - 0.15f * wear;
                    Color grit = Color.Lerp(new Color(0.60f, 0.63f, 0.69f), Color.white, MaskRamp(0.28f, 0.7f, dust));
                    idx[i, j] = b.Vert(p, new Vector2(Vector3.Dot(p - origin, rgt), s + 0.22f * dust), Color.Lerp(AoDeep, Color.white, ao) * grit);
                    pos[i, j] = p;
                }
                // Right rib (bottom -> top), roof (right -> left), left rib (top -> bottom).
                for (int k = 0; k < NW; k++)
                {
                    float yb = (float)k / (NW - 1);
                    float ao = Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, yb / 0.3f)) * Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0f, 1f, (1f - yb) / 0.2f));
                    float dipR = 0.32f * Mathf.Sin(s * 0.53f + seed) + 0.14f * Mathf.Sin(s * 1.23f);
                    float dipL = 0.24f * Mathf.Sin(s * 0.43f - seed) + 0.17f * Mathf.Sin(s * 0.87f);
                    float aoR = ao * Mathf.Lerp(1f, 0.5f, Mathf.Pow(ribRr[k], 1.6f));
                    idx[i, oR + k] = b.Vert(ribR[k], new Vector2(s * 0.79f, ribR[k].y + dipR), RibTint(ribR[k], ribR[k].y + dipR, aoR));
                    pos[i, oR + k] = ribR[k];
                    int kl = NW - 1 - k;
                    float aoL = Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, ((float)kl / (NW - 1)) / 0.3f))
                              * Mathf.Lerp(0.72f, 1f, Mathf.SmoothStep(0f, 1f, (1f - (float)kl / (NW - 1)) / 0.2f))
                              * Mathf.Lerp(1f, 0.5f, Mathf.Pow(ribLr[kl], 1.6f));
                    idx[i, oL + k] = b.Vert(ribL[kl], new Vector2(-s * 0.83f, ribL[kl].y + dipL), RibTint(ribL[kl], ribL[kl].y + dipL, aoL));
                    pos[i, oL + k] = ribL[kl];
                }
                float arcR = (halfWidth + (crownY - shoulderY)) * 0.5f;
                for (int k = 0; k < NR; k++)
                {
                    float th = Mathf.PI * k / (NR - 1);
                    Vector3 p;
                    float rr = 0f, edge = 0f;
                    if (k == 0) p = ribR[NW - 1];
                    else if (k == NR - 1) p = ribL[NW - 1];
                    else p = RoofVertex(s, th, dTopR, dTopL, out rr, out edge);
                    float ao = Mathf.Lerp(0.6f, 1f, edge) * Mathf.Lerp(1f, 0.55f, Mathf.Pow(rr, 1.5f) * edge);
                    float shale = Fbm3(p * 0.74f, 2, seed + 107);
                    ao *= 0.68f + 0.32f * MaskRamp(0.26f, 0.68f, shale);
                    idx[i, oF + k] = b.Vert(p, new Vector2(s + 0.28f * shale, th * arcR), Color.Lerp(AoDeep, Color.white, ao));
                    pos[i, oF + k] = p;
                }
            }

            // Quads: (a, d, c) + (a, c, b) is front-facing towards the tunnel axis for this loop order.
            for (int i = 0; i < rings - 1; i++)
            {
                float sMid = length * (i + 0.5f) / (rings - 1);
                bool openR = InOpening(1, sMid, 0f), openL = InOpening(-1, sMid, 0f);
                for (int j = 0; j < NF - 1; j++)
                {
                    float w = (wetQ[i, j] + wetQ[i, j + 1] + wetQ[i + 1, j] + wetQ[i + 1, j + 1]) * 0.25f;
                    Quad(b, w > 0.35f ? SubWet : SubFloor, idx[i, j], idx[i, j + 1], idx[i + 1, j + 1], idx[i + 1, j]);
                }
                if (!openR) for (int k = 0; k < NW - 1; k++) Quad(b, SubRib, idx[i, oR + k], idx[i, oR + k + 1], idx[i + 1, oR + k + 1], idx[i + 1, oR + k]);
                for (int k = 0; k < NR - 1; k++) Quad(b, SubRoof, idx[i, oF + k], idx[i, oF + k + 1], idx[i + 1, oF + k + 1], idx[i + 1, oF + k]);
                if (!openL) for (int k = 0; k < NW - 1; k++) Quad(b, SubRib, idx[i, oL + k], idx[i, oL + k + 1], idx[i + 1, oL + k + 1], idx[i + 1, oL + k]);
            }

            if (capStart) Cap(b, pos, 0, -ax);
            if (capEnd) Cap(b, pos, rings - 1, ax);
            return b.ToMesh(track, name);
        }

        static void Quad(MeshBuilder b, int sub, int a, int bb, int c, int d)
        {
            b.Tri(sub, a, d, c);
            b.Tri(sub, a, c, bb);
        }

        // End face: concentric rings from the outline to a displaced centre, pushed into the rock.
        void Cap(MeshBuilder b, Vector3[,] pos, int ring, Vector3 outward)
        {
            List<Vector3> loop = new List<Vector3>();
            for (int j = 0; j < NF - 1; j++) loop.Add(pos[ring, j]);
            for (int k = 0; k < NW - 1; k++) loop.Add(pos[ring, NF + k]);
            for (int k = 0; k < NR - 1; k++) loop.Add(pos[ring, NF + NW + k]);
            for (int k = 0; k < NW - 1; k++) loop.Add(pos[ring, NF + NW + NR + k]);
            Vector3 c = Vector3.zero;
            for (int i = 0; i < loop.Count; i++) c += loop[i];
            c /= loop.Count;
            const int K = 6;
            int n = loop.Count;
            int[,] id = new int[K + 1, n];
            Vector3 face = -outward;   // visible side looks back into the tunnel
            for (int k = 0; k <= K; k++)
            {
                float t = (float)k / K;
                for (int j = 0; j < n; j++)
                {
                    if (k == 0 && j > 0) { id[k, j] = id[0, 0]; continue; }
                    Vector3 p = Vector3.Lerp(c, loop[j], t);
                    float flat = capFlatRadius > 0f ? Mathf.SmoothStep(0f, 1f, (Vector3.Distance(p, c) - capFlatRadius) / 0.6f) : 1f;
                    float relief = Fbm3(p * 0.6f, 3, seed + 53) * 0.7f + Fbm3(p * 2.2f, 2, seed + 59) * 0.3f;
                    float d = k == K ? 0f : capRelief * relief * (1f - t * t) * Mathf.Lerp(0.15f, 1f, flat);
                    p += outward * d;
                    float ao = Mathf.Lerp(1f, 0.55f, t * t) * Mathf.Lerp(1f, 0.7f, relief);
                    id[k, j] = b.Vert(p, new Vector2(Vector3.Dot(p - origin, rgt), p.y), Color.Lerp(AoDeep, Color.white, ao));
                }
            }
            for (int j = 0; j < n; j++)
            {
                int j2 = (j + 1) % n;
                b.TriFacing(SubRib, id[0, 0], id[1, j], id[1, j2], face);
                for (int k = 1; k < K; k++)
                    b.QuadFacing(SubRib, id[k, j], id[k + 1, j], id[k + 1, j2], id[k, j2], face);
            }
        }
    }

    // ------------------------------------------------------------------ swept geometry
    static float SignedArea(Vector2[] p)
    {
        float a = 0f;
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 q = p[(i + 1) % p.Length];
            a += p[i].x * q.y - q.x * p[i].y;
        }
        return a * 0.5f;
    }

    // Sweeps a closed 2D profile (x -> frame right, y -> frame up) along a path.
    //  hard      : duplicate vertices per profile edge (flat-shaded chamfers / hewn faces)
    //  normalHint: the frame's right = Cross(normalHint, tangent)
    //  scale     : optional per-ring profile scale (taper, tenons)
    //  jitter    : per-vertex radial noise (rough-hewn timber, rock-like irregularity)
    public static void Sweep(MeshBuilder b, int sub, Vector2[] prof, bool hard, IList<Vector3> path, Vector3 normalHint, bool closedPath,
                             bool caps, Color col, System.Func<int, Vector2> scale = null, float jitter = 0f, int seed = 0)
    {
        int np = path.Count, nv = prof.Length;
        if (np < 2 || nv < 3) return;
        float area = SignedArea(prof);
        Vector3[] R = new Vector3[np], U = new Vector3[np], T = new Vector3[np];
        float[] dist = new float[np];
        for (int i = 0; i < np; i++)
        {
            Vector3 prev = (i > 0) ? path[i - 1] : (closedPath ? path[np - 1] : path[i]);
            Vector3 next = (i < np - 1) ? path[i + 1] : (closedPath ? path[0] : path[i]);
            Vector3 t = (next - prev).normalized;
            Vector3 r = Vector3.Cross(normalHint, t);
            if (r.sqrMagnitude < 1e-6f) r = Vector3.Cross(Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right, t);
            r.Normalize();
            T[i] = t;
            R[i] = r;
            U[i] = Vector3.Cross(t, r);
            dist[i] = i == 0 ? 0f : dist[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }
        float perim = 0f;
        float[] pu = new float[nv + 1];
        for (int k = 0; k < nv; k++) { pu[k] = perim; perim += Vector2.Distance(prof[k], prof[(k + 1) % nv]); }
        pu[nv] = perim;

        int rings = closedPath ? np + 1 : np;
        Vector3 Pt(int i, int k)
        {
            int ii = i % np;
            Vector2 p = prof[k % nv];
            if (scale != null) p = Vector2.Scale(p, scale(ii));
            if (jitter > 0f) p *= 1f + (Hash(ii, k % nv, 5, seed) - 0.5f) * 2f * jitter;
            return path[ii] + R[ii] * p.x + U[ii] * p.y;
        }
        Vector3 EdgeNormal(int i, int k)
        {
            int ii = i % np;
            Vector2 e = prof[(k + 1) % nv] - prof[k];
            Vector2 n = area > 0f ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x);
            return R[ii] * n.x + U[ii] * n.y;
        }

        if (hard)
        {
            for (int k = 0; k < nv; k++)
            {
                int[] a0 = new int[rings], a1 = new int[rings];
                for (int i = 0; i < rings; i++)
                {
                    float d = (i < np) ? dist[i] : dist[np - 1] + Vector3.Distance(path[np - 1], path[0]);
                    a0[i] = b.Vert(Pt(i, k), new Vector2(pu[k], d), col);
                    a1[i] = b.Vert(Pt(i, k + 1), new Vector2(pu[k + 1], d), col);
                }
                for (int i = 0; i < rings - 1; i++)
                    b.QuadFacing(sub, a0[i], a1[i], a1[i + 1], a0[i + 1], EdgeNormal(i, k));
            }
        }
        else
        {
            int[,] id = new int[rings, nv + 1];
            for (int i = 0; i < rings; i++)
            {
                float d = (i < np) ? dist[i] : dist[np - 1] + Vector3.Distance(path[np - 1], path[0]);
                for (int k = 0; k <= nv; k++) id[i, k] = b.Vert(Pt(i, k), new Vector2(pu[k], d), col);
            }
            for (int i = 0; i < rings - 1; i++)
                for (int k = 0; k < nv; k++)
                    b.QuadFacing(sub, id[i, k], id[i, k + 1], id[i + 1, k + 1], id[i + 1, k], EdgeNormal(i, k));
        }

        if (caps && !closedPath)
        {
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : np - 1;
                Vector3 face = e == 0 ? -T[0] : T[np - 1];
                Vector3 c = Vector3.zero;
                int[] ring = new int[nv];
                for (int k = 0; k < nv; k++)
                {
                    Vector3 p = Pt(i, k);
                    c += p;
                    ring[k] = b.Vert(p, prof[k], col);
                }
                int ci = b.Vert(c / nv, Vector2.zero, col);
                for (int k = 0; k < nv; k++) b.TriFacing(sub, ci, ring[k], ring[(k + 1) % nv], face);
            }
        }
    }

    public static Vector2[] Circle(int sides, float radius)
    {
        Vector2[] p = new Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = Mathf.PI * 2f * i / sides;
            p[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        }
        return p;
    }

    // Chamfered I-section: x = radial depth (flanges inner/outer), y = flange width.
    public static Vector2[] IBeamProfile(float depth, float flange, float tf, float tw, float chamfer)
    {
        float h = depth * 0.5f, f = flange * 0.5f, w = tw * 0.5f, c = chamfer;
        return new[]
        {
            new Vector2(-h, -f + c), new Vector2(-h + c, -f), new Vector2(-h + tf, -f), new Vector2(-h + tf, -w),
            new Vector2(h - tf, -w), new Vector2(h - tf, -f), new Vector2(h - c, -f), new Vector2(h, -f + c),
            new Vector2(h, f - c), new Vector2(h - c, f), new Vector2(h - tf, f), new Vector2(h - tf, w),
            new Vector2(-h + tf, w), new Vector2(-h + tf, f), new Vector2(-h + c, f), new Vector2(-h, f - c)
        };
    }

    // Flat-bottom rail: x = lateral, y = up (foot at y = 0).
    public static Vector2[] RailProfile()
    {
        return new[]
        {
            new Vector2(-0.055f, 0f), new Vector2(0.055f, 0f), new Vector2(0.055f, 0.008f), new Vector2(0.014f, 0.016f),
            new Vector2(0.012f, 0.062f), new Vector2(0.03f, 0.068f), new Vector2(0.03f, 0.094f), new Vector2(0.022f, 0.1f),
            new Vector2(-0.022f, 0.1f), new Vector2(-0.03f, 0.094f), new Vector2(-0.03f, 0.068f), new Vector2(-0.012f, 0.062f),
            new Vector2(-0.014f, 0.016f), new Vector2(-0.055f, 0.008f)
        };
    }

    // Steel arch centre-line: vertical legs + elliptical crown, in the local XY plane (Z = tunnel axis).
    public static List<Vector3> ArchPath(float halfSpan, float legH, float crownRise, int crownSegs)
    {
        List<Vector3> p = new List<Vector3>();
        for (int i = 0; i <= 3; i++) p.Add(new Vector3(-halfSpan, legH * i / 3f, 0f));
        for (int i = 1; i < crownSegs; i++)
        {
            float a = Mathf.PI * (1f - (float)i / crownSegs);
            p.Add(new Vector3(Mathf.Cos(a) * halfSpan, legH + Mathf.Sin(a) * crownRise, 0f));
        }
        for (int i = 0; i <= 3; i++) p.Add(new Vector3(halfSpan, legH * (3 - i) / 3f, 0f));
        return p;
    }

    public static Mesh IBeamArch(List<UnityEngine.Object> track, float halfSpan, float legH, float crownRise)
    {
        MeshBuilder b = new MeshBuilder(1);
        Sweep(b, 0, IBeamProfile(0.14f, 0.12f, 0.018f, 0.012f, 0.006f), true, ArchPath(halfSpan, legH, crownRise, 16), Vector3.forward, false, false, Color.white);
        return b.ToMesh(track, "IBeamArch");
    }

    // Weld-mesh roof lagging sheet laid over the arch extrados between two sets.
    public static Mesh MeshLagging(List<UnityEngine.Object> track, float halfSpan, float legH, float crownRise, float outward, float latLimit, float length)
    {
        MeshBuilder b = new MeshBuilder(1);
        const int cols = 14, rows = 6;
        int[,] id = new int[cols + 1, rows + 1];
        float aMin = Mathf.Acos(Mathf.Clamp(latLimit / halfSpan, -1f, 1f));
        for (int c = 0; c <= cols; c++)
        {
            float a = Mathf.Lerp(aMin, Mathf.PI - aMin, (float)c / cols);
            Vector2 n = new Vector2(crownRise * Mathf.Cos(a), halfSpan * Mathf.Sin(a)).normalized;
            Vector2 p = new Vector2(Mathf.Cos(a) * halfSpan, legH + Mathf.Sin(a) * crownRise) + n * outward;
            for (int r = 0; r <= rows; r++)
            {
                float z = length * r / rows;
                float sag = Mathf.Sin(Mathf.PI * r / rows) * 0.035f;
                Vector3 v = new Vector3(p.x - n.x * sag, p.y - n.y * sag, z);
                id[c, r] = b.Vert(v, new Vector2(c * (Mathf.PI - 2f * aMin) * halfSpan / cols, z) * 2.5f, Color.white);
            }
        }
        for (int c = 0; c < cols; c++)
            for (int r = 0; r < rows; r++)
                b.QuadFacing(0, id[c, r], id[c + 1, r], id[c + 1, r + 1], id[c, r + 1], Vector3.down);
        return b.ToMesh(track, "MeshLagging");
    }

    // Rough-hewn octagonal timber along local +Y with a reduced tenon at the top.
    public static Mesh HewnTimber(List<UnityEngine.Object> track, float length, float radius, int seed, bool tenon)
    {
        MeshBuilder b = new MeshBuilder(1);
        List<Vector3> path = new List<Vector3>();
        const int segs = 6;
        for (int i = 0; i <= segs; i++) path.Add(new Vector3(0f, length * i / segs, 0f));
        if (tenon) path.Add(new Vector3(0f, length + 0.06f, 0f));
        int last = path.Count - 1;
        Sweep(b, 0, Circle(8, radius), true, path, Vector3.forward, false, true, Color.white,
              i => (tenon && i == last) ? new Vector2(0.55f, 1f) : new Vector2(1f - 0.06f * i / segs, 1f), 0.09f, seed);
        Mesh beam = b.ToMesh(track, "HewnTimber_" + seed);
        Vector2[] uv = beam.uv;
        Vector2 offset = new Vector2(Hash01(seed, 1, 114), Hash01(seed, 2, 114));
        for (int i = 0; i < uv.Length; i++) uv[i] += offset;
        beam.uv = uv;
        return beam;
    }

    // Triangular hardwood wedge along local +Z: thick end at z = 0.
    public static Mesh Wedge(List<UnityEngine.Object> track, float width, float height, float length)
    {
        MeshBuilder b = new MeshBuilder(1);
        Vector2[] prof = { new Vector2(-width * 0.5f, 0f), new Vector2(width * 0.5f, 0f), new Vector2(width * 0.5f, height), new Vector2(-width * 0.5f, height) };
        List<Vector3> path = new List<Vector3> { Vector3.zero, new Vector3(0f, 0f, length) };
        Sweep(b, 0, prof, true, path, Vector3.up, false, true, Color.white, i => i == 0 ? Vector2.one : new Vector2(1f, 0.12f));
        return b.ToMesh(track, "Wedge");
    }

    // Displaced rock blob (unit diameter): welded cube-sphere + fBm + flat fracture cuts.
    public static Mesh Rock(List<UnityEngine.Object> track, int seed, int res)
    {
        MeshBuilder b = new MeshBuilder(1);
        Dictionary<Vector3Int, int> weld = new Dictionary<Vector3Int, int>();
        Vector3[] cutN = new Vector3[4];
        float[] cutD = new float[4];
        for (int c = 0; c < 4; c++)
        {
            cutN[c] = new Vector3(Hash(c, 1, 0, seed) - 0.5f, Hash(c, 2, 0, seed) - 0.5f, Hash(c, 3, 0, seed) - 0.5f).normalized;
            cutD[c] = 0.36f + Hash(c, 4, 0, seed) * 0.08f;
        }
        Vector3 off = new Vector3(seed * 1.37f, seed * 0.71f, seed * 2.13f);
        Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        int[,] grid = new int[res + 1, res + 1];
        foreach (Vector3 n in axes)
        {
            Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(n, u);
            for (int y = 0; y <= res; y++)
                for (int x = 0; x <= res; x++)
                {
                    Vector3 dir = (n + u * (2f * x / res - 1f) + w * (2f * y / res - 1f)).normalized;
                    Vector3Int key = new Vector3Int(Mathf.RoundToInt(dir.x * 4096f), Mathf.RoundToInt(dir.y * 4096f), Mathf.RoundToInt(dir.z * 4096f));
                    int id;
                    if (!weld.TryGetValue(key, out id))
                    {
                        float r = 0.5f * (0.8f + 0.32f * Fbm3(dir * 1.6f + off, 3, seed) + 0.08f * Fbm3(dir * 5f + off, 2, seed + 3));
                        Vector3 p = dir * r;
                        for (int c = 0; c < 4; c++)
                        {
                            float dd = Vector3.Dot(p, cutN[c]);
                            if (dd > cutD[c]) p -= cutN[c] * (dd - cutD[c]);
                        }
                        float ao = Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.34f, 0.5f, p.magnitude));
                        id = b.Vert(p, new Vector2(Vector3.Dot(dir, u), Vector3.Dot(dir, w)) * 0.7f + new Vector2(n.x + n.z, n.y), new Color(ao, ao, ao, 1f));
                        weld[key] = id;
                    }
                    grid[x, y] = id;
                }
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    int a = grid[x, y], b1 = grid[x + 1, y], c1 = grid[x + 1, y + 1], d = grid[x, y + 1];
                    Vector3 mid = (b.v[a] + b.v[c1]) * 0.5f;
                    b.QuadFacing(0, a, b1, c1, d, mid);
                }
        }
        return b.ToMesh(track, "Rock_" + seed);
    }

    public static Mesh Quad(List<UnityEngine.Object> track, float size)
    {
        MeshBuilder b = new MeshBuilder(1);
        float h = size * 0.5f;
        int a = b.Vert(new Vector3(-h, -h, 0f), new Vector2(0f, 0f), Color.white);
        int c = b.Vert(new Vector3(h, -h, 0f), new Vector2(1f, 0f), Color.white);
        int d = b.Vert(new Vector3(h, h, 0f), new Vector2(1f, 1f), Color.white);
        int e = b.Vert(new Vector3(-h, h, 0f), new Vector2(0f, 1f), Color.white);
        b.QuadFacing(0, a, c, d, e, Vector3.back);
        return b.ToMesh(track, "HaloQuad");
    }

    // Straight run of a swept circular section (pipes, ducts) along local +Z.
    public static Mesh Tube(List<UnityEngine.Object> track, string name, float radius, float length, int sides, bool caps)
    {
        MeshBuilder b = new MeshBuilder(1);
        List<Vector3> path = new List<Vector3>();
        int segs = Mathf.Max(1, Mathf.CeilToInt(length / 1.5f));
        for (int i = 0; i <= segs; i++) path.Add(new Vector3(0f, 0f, length * i / segs));
        Sweep(b, 0, Circle(sides, radius), false, path, Vector3.up, false, caps, Color.white);
        return b.ToMesh(track, name);
    }

    // Bolted pipe flange (disc + 8 hex bolt heads) facing local +Z.
    public static Mesh Flange(List<UnityEngine.Object> track, float pipeRadius)
    {
        MeshBuilder b = new MeshBuilder(1);
        float fr = pipeRadius * 1.75f;
        Sweep(b, 0, Circle(16, fr), false, new List<Vector3> { new Vector3(0f, 0f, -0.022f), new Vector3(0f, 0f, 0.022f) }, Vector3.up, false, true, Color.white);
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.PI * 2f * (i + 0.5f) / 8f;
            Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (fr * 0.78f);
            Sweep(b, 0, Circle(6, pipeRadius * 0.16f), true, new List<Vector3> { c + new Vector3(0f, 0f, -0.04f), c + new Vector3(0f, 0f, 0.04f) }, Vector3.up, false, true, Color.white);
        }
        return b.ToMesh(track, "PipeFlange");
    }

    // Hand wheel (torus rim + 4 spokes + hub) in the local XY plane.
    public static Mesh HandWheel(List<UnityEngine.Object> track, float radius)
    {
        MeshBuilder b = new MeshBuilder(1);
        List<Vector3> rim = new List<Vector3>();
        for (int i = 0; i < 20; i++)
        {
            float a = Mathf.PI * 2f * i / 20f;
            rim.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius);
        }
        Sweep(b, 0, Circle(6, radius * 0.11f), false, rim, Vector3.forward, true, false, Color.white);
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.PI * 0.5f * i;
            Vector3 e = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
            Sweep(b, 0, Circle(5, radius * 0.06f), false, new List<Vector3> { Vector3.zero, e }, Vector3.forward, false, false, Color.white);
        }
        Sweep(b, 0, Circle(8, radius * 0.18f), false, new List<Vector3> { new Vector3(0f, 0f, -0.03f), new Vector3(0f, 0f, 0.03f) }, Vector3.up, false, true, Color.white);
        return b.ToMesh(track, "HandWheel");
    }

    // Sagging armoured cable through a list of hanger points (parabolic catenary per span).
    public static Mesh SaggingCable(List<UnityEngine.Object> track, IList<Vector3> hangers, float radius, float sag)
    {
        List<Vector3> path = new List<Vector3>();
        for (int h = 0; h < hangers.Count - 1; h++)
        {
            Vector3 a = hangers[h], c = hangers[h + 1];
            const int segs = 8;
            for (int i = (h == 0 ? 0 : 1); i <= segs; i++)
            {
                float t = (float)i / segs;
                path.Add(Vector3.Lerp(a, c, t) + Vector3.down * (4f * sag * t * (1f - t)));
            }
        }
        MeshBuilder b = new MeshBuilder(1);
        Sweep(b, 0, Circle(7, radius), false, path, Vector3.up, false, true, Color.white);
        return b.ToMesh(track, "ArmouredCable");
    }

    // Rough sleeper: chamfered box with per-vertex jitter, along local X.
    public static Mesh Sleeper(List<UnityEngine.Object> track, int seed)
    {
        MeshBuilder b = new MeshBuilder(1);
        Vector2[] prof = { new Vector2(-0.1f, -0.04f), new Vector2(0.1f, -0.04f), new Vector2(0.1f, 0.032f), new Vector2(0.088f, 0.04f), new Vector2(-0.088f, 0.04f), new Vector2(-0.1f, 0.032f) };
        List<Vector3> path = new List<Vector3>();
        for (int i = 0; i <= 4; i++) path.Add(new Vector3(-0.78f + 1.56f * i / 4f, 0f, 0f));
        Sweep(b, 0, prof, true, path, Vector3.up, false, true, Color.white, null, 0.06f, seed);
        return b.ToMesh(track, "Sleeper_" + seed);
    }

    // Ballast bed: trapezoidal crushed-stone strip along local +Z (crest ~0.065 m).
    public static Mesh Ballast(List<UnityEngine.Object> track, float length, float halfWidth, int seed)
    {
        MeshBuilder b = new MeshBuilder(1);
        float[] lat = { -halfWidth, -halfWidth * 0.85f, -halfWidth * 0.5f, 0f, halfWidth * 0.5f, halfWidth * 0.85f, halfWidth };
        float[] hy = { -0.03f, 0.04f, 0.06f, 0.065f, 0.06f, 0.04f, -0.03f };
        int rows = Mathf.Max(2, Mathf.CeilToInt(length / 0.35f));
        int[,] id = new int[rows + 1, lat.Length];
        for (int r = 0; r <= rows; r++)
        {
            float z = length * r / rows;
            for (int j = 0; j < lat.Length; j++)
            {
                float n = Fbm3(new Vector3(lat[j] * 3f, 0f, z * 3f), 2, seed) - 0.5f;
                Vector3 p = new Vector3(lat[j], hy[j] + n * 0.025f, z);
                float ao = (j == 0 || j == lat.Length - 1) ? 0.55f : 1f;
                id[r, j] = b.Vert(p, new Vector2(lat[j], z) * 1.4f, new Color(ao, ao, ao, 1f));
            }
        }
        for (int r = 0; r < rows; r++)
            for (int j = 0; j < lat.Length - 1; j++)
                b.QuadFacing(0, id[r, j], id[r, j + 1], id[r + 1, j + 1], id[r + 1, j], Vector3.up);
        return b.ToMesh(track, "Ballast");
    }

    // ------------------------------------------------------------------ atmosphere
    // Floating coal-dust motes drifting slowly through the cap-lamp beam (child of the camera,
    // simulated in world space so they hang in the air as the trainee walks through them).
    public static ParticleSystem DustMotes(Transform cam, Material mat, int maxParticles)
    {
        GameObject go = new GameObject("CoalDustMotes");
        go.transform.SetParent(cam, false);
        go.transform.localPosition = new Vector3(0f, -0.1f, 2.6f);
        go.transform.localRotation = Quaternion.identity;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.duration = 4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.06f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.017f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.76f, 0.8f, 0.22f), new Color(1f, 0.92f, 0.78f, 0.5f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.002f;
        main.maxParticles = maxParticles;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = maxParticles / 6f;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(3.2f, 2.2f, 4.6f);
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.06f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.08f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortMode = ParticleSystemSortMode.None;
        r.maxParticleSize = 0.02f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // Camera-facing halo sprites around lamps and beacons.
    public sealed class GlowSet
    {
        public sealed class Glow
        {
            public Light light;
            public Transform halo;
            public Material haloMat;
            public Color color;
            public float baseIntensity, haloAlpha, haloSize;
            public bool strobe;
        }
        public readonly List<Glow> items = new List<Glow>();

        public Glow Add(Light l, Transform halo, Material haloMat, Color c, float haloAlpha, float haloSize, bool strobe)
        {
            Glow g = new Glow
            {
                light = l, halo = halo, haloMat = haloMat, color = c,
                baseIntensity = l != null ? Mathf.Max(0.01f, l.intensity) : 1f,
                haloAlpha = haloAlpha, haloSize = haloSize, strobe = strobe
            };
            items.Add(g);
            return g;
        }

        // Halos face the camera; brightness follows each light's live intensity (flicker, blackout, strobe).
        public void Update(Camera cam, float strobeFace)
        {
            if (cam == null) return;
            Vector3 cp = cam.transform.position;
            Quaternion cr = cam.transform.rotation;
            for (int i = 0; i < items.Count; i++)
            {
                Glow g = items[i];
                float k = 1f;
                if (g.light != null) k = g.light.enabled ? Mathf.Clamp01(g.light.intensity / g.baseIntensity) : 0f;
                if (g.strobe) k *= strobeFace;
                if (g.halo != null)
                {
                    bool on = k > 0.01f;
                    if (g.halo.gameObject.activeSelf != on) g.halo.gameObject.SetActive(on);
                    if (on)
                    {
                        g.halo.rotation = cr;
                        float dist = Vector3.Distance(cp, g.halo.position);
                        float s = g.haloSize * (0.85f + 0.15f * Mathf.Clamp01(dist / 8f)) * (0.8f + 0.2f * k);
                        Vector3 ls = g.halo.parent != null ? g.halo.parent.lossyScale : Vector3.one;
                        g.halo.localScale = new Vector3(s / Mathf.Max(0.0001f, ls.x), s / Mathf.Max(0.0001f, ls.y), 1f);
                    }
                }
                if (g.haloMat != null) SetColor(g.haloMat, new Color(g.color.r, g.color.g, g.color.b, g.haloAlpha * k));
            }
        }
    }
    // ------------------------------------------------------------------ prop dresser
    // Spawns the shared underground infrastructure under one static parent (local space).
    public sealed class Dresser
    {
        readonly List<UnityEngine.Object> track;
        readonly Library L;
        readonly Transform root;
        readonly Mesh cube, unitTube, bolt, insulator, flange, wheel, halo;
        readonly Mesh[] sleepers = new Mesh[3];
        readonly Mesh[] posts = new Mesh[3];
        readonly Mesh wedge;
        readonly Mesh endCut;
        readonly Material endGrain;
        readonly Dictionary<int, Mesh> caps = new Dictionary<int, Mesh>();
        readonly Material dialM, needleM;

        public Dresser(List<UnityEngine.Object> track, Library lib, Transform staticRoot)
        {
            this.track = track;
            L = lib;
            root = staticRoot;
            endCut = ResourceMesh("MineHardware/TimberCut");
            endGrain = Track(track, new Material(lib.timberM));
            endGrain.mainTexture = Resources.Load<Texture2D>("MineHardware/WoodEndGrain");
            endGrain.mainTextureScale = Vector2.one;
            endGrain.DisableKeyword("_NORMALMAP");
            MeshBuilder b = new MeshBuilder(1);
            Vector2[] sq = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f) };
            Sweep(b, 0, sq, true, new List<Vector3> { new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, 0.5f) }, Vector3.up, false, true, Color.white);
            cube = b.ToMesh(track, "KitCube");
            unitTube = Tube(track, "KitUnitTube", 1f, 1f, 10, true);

            b = new MeshBuilder(1);
            Sweep(b, 0, new[] { new Vector2(-0.075f, -0.075f), new Vector2(0.075f, -0.075f), new Vector2(0.075f, 0.075f), new Vector2(-0.075f, 0.075f) }, true,
                  new List<Vector3> { new Vector3(0f, 0f, -0.03f), new Vector3(0f, 0f, 0.012f) }, Vector3.up, false, true, Color.white);
            Sweep(b, 0, Circle(10, 0.04f), false, new List<Vector3> { new Vector3(0f, 0f, 0.012f), new Vector3(0f, 0f, 0.026f) }, Vector3.up, false, true, Color.white,
                  i => i == 0 ? Vector2.one : new Vector2(0.62f, 0.62f));
            Sweep(b, 0, Circle(6, 0.024f), true, new List<Vector3> { new Vector3(0f, 0f, 0.026f), new Vector3(0f, 0f, 0.052f) }, Vector3.up, false, true, Color.white);
            Sweep(b, 0, Circle(6, 0.011f), true, new List<Vector3> { new Vector3(0f, 0f, 0.052f), new Vector3(0f, 0f, 0.09f) }, Vector3.up, false, true, Color.white);
            bolt = b.ToMesh(track, "RockBolt");

            b = new MeshBuilder(1);
            Sweep(b, 0, Circle(8, 0.012f), false, new List<Vector3> { new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.13f, 0f) }, Vector3.forward, false, true, Color.white);
            for (int i = 0; i < 3; i++)
            {
                float y = -0.025f - i * 0.035f;
                Sweep(b, 0, Circle(14, 0.042f - i * 0.004f), false, new List<Vector3> { new Vector3(0f, y + 0.008f, 0f), new Vector3(0f, y - 0.008f, 0f) }, Vector3.forward, false, true, Color.white,
                      k => k == 0 ? new Vector2(0.55f, 0.55f) : Vector2.one);
            }
            insulator = b.ToMesh(track, "PorcelainInsulator");

            flange = Flange(track, 0.06f);
            wheel = HandWheel(track, 0.11f);
            halo = Quad(track, 1f);
            wedge = Wedge(track, 0.12f, 0.16f, 0.32f);
            for (int i = 0; i < 3; i++)
            {
                sleepers[i] = Sleeper(track, 400 + i * 7);
                posts[i] = HewnTimber(track, 2.9f, 0.11f, 500 + i * 11, true);
            }
            dialM = Pbr(track, "GaugeDial", null, new Color(0.92f, 0.9f, 0.84f), 1f, 0.85f, 0f, false, 0f);
            if (dialM.HasProperty("_EmissionColor"))
            {
                dialM.EnableKeyword("_EMISSION");
                dialM.SetColor("_EmissionColor", new Color(0.32f, 0.31f, 0.28f));
            }
            needleM = Pbr(track, "GaugeNeedle", null, new Color(0.85f, 0.08f, 0.05f), 1f, 0.5f, 0f, false, 0f);
        }

        public Mesh CubeMesh { get { return cube; } }
        public Mesh HaloMesh { get { return halo; } }

        public GameObject Box(string name, Vector3 pos, Quaternion rot, Vector3 size, Material m)
        {
            return Spawn(name, root, cube, new[] { m }, pos, rot, size);
        }

        public GameObject Rod(string name, Vector3 a, Vector3 b, float radius, Material m)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return null;
            return Spawn(name, root, unitTube, new[] { m }, a, Quaternion.LookRotation(d.normalized, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.forward : Vector3.up),
                         new Vector3(radius, radius, d.magnitude));
        }

        // Plate + domed washer + hex nut + thread tail; +Z points out of the rock.
        public void RockBolt(Vector3 surface, Vector3 inward)
        {
            Spawn("RockBolt", root, bolt, new[] { L.boltM }, surface, Quaternion.LookRotation(inward.normalized, Vector3.up), Vector3.one);
        }

        // Ballast bed, two swept rails on rough sleepers, fishplate joints every 9 m.
        public void Railway(Vector3 start, Vector3 axis, float length, float gauge, int seed)
        {
            Quaternion q = Quaternion.LookRotation(axis.normalized, Vector3.up);
            Vector3 right = q * Vector3.right;
            Spawn("Ballast", root, Ballast(track, length, 1.0f, seed), new[] { L.ballastM }, start, q, Vector3.one);
            MeshBuilder rb = new MeshBuilder(1);
            Sweep(rb, 0, RailProfile(), true, new List<Vector3> { new Vector3(0f, 0.09f, 0f), new Vector3(0f, 0.09f, length) }, Vector3.up, false, true, Color.white);
            Mesh rail = rb.ToMesh(track, "Rail");
            Spawn("RailL", root, rail, new[] { L.railM }, start - right * gauge * 0.5f, q, Vector3.one);
            Spawn("RailR", root, rail, new[] { L.railM }, start + right * gauge * 0.5f, q, Vector3.one);
            int n = 0;
            for (float z = 0.35f; z < length - 0.2f; z += 0.65f, n++)
            {
                float yaw = (Hash01(n, 4, seed) - 0.5f) * 5f;
                Vector3 p = start + q * new Vector3((Hash01(n, 5, seed) - 0.5f) * 0.05f, 0.05f, z);
                Spawn("Sleeper", root, sleepers[n % 3], new[] { L.sleeperM }, p, q * Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            }
            for (float z = 9f; z < length - 1f; z += 9f)
                foreach (float s in new[] { -1f, 1f })
                    foreach (float w in new[] { -1f, 1f })
                    {
                        Vector3 c = start + q * new Vector3(s * gauge * 0.5f + w * 0.02f, 0.125f, z);
                        Box("Fishplate", c, q, new Vector3(0.012f, 0.045f, 0.42f), L.darkM);
                        for (int k = -1; k <= 1; k += 2)
                            Spawn("FishBolt", root, unitTube, new[] { L.boltM }, c + q * new Vector3(w * 0.012f, 0f, k * 0.11f), q * Quaternion.Euler(0f, 90f * w, 0f), new Vector3(0.011f, 0.011f, 0.02f));
                    }
        }

        // Painted pipe with bolted flanges and wall brackets every 'flangeEvery' metres.
        public void PipeRun(string name, Vector3 a, Vector3 b, float radius, Material m, float flangeEvery, Vector3 wallDir)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            Quaternion q = Quaternion.LookRotation(d / len, Vector3.up);
            Spawn(name, root, Tube(track, name + "Mesh", radius, len, 12, true), new[] { m }, a, q, Vector3.one);
            float fs = radius / 0.06f;
            for (float t = flangeEvery * 0.5f; t < len; t += flangeEvery)
            {
                Vector3 p = a + d / len * t;
                Spawn(name + "Flange", root, flange, new[] { m }, p, q, Vector3.one * fs);
                Vector3 w = wallDir.normalized;
                Box(name + "Bracket", p + w * (radius + 0.12f) - Vector3.up * radius * 0.3f, Quaternion.LookRotation(w, Vector3.up), new Vector3(0.05f, 0.02f, 0.26f), L.darkM);
                Box(name + "Saddle", p - Vector3.up * (radius + 0.01f), q, new Vector3(radius * 2.2f, 0.02f, 0.06f), L.darkM);
            }
        }

        // Bourdon pressure gauge on a short stem; dial faces 'face'.
        public Transform Gauge(Vector3 pipeTop, Vector3 face, float needleDeg)
        {
            Quaternion q = Quaternion.LookRotation(-face.normalized, Vector3.up);
            Rod("GaugeStem", pipeTop, pipeTop + Vector3.up * 0.1f, 0.012f, L.brassM);
            Vector3 c = pipeTop + Vector3.up * 0.16f;
            Spawn("GaugeBody", root, unitTube, new[] { L.darkM }, c + face.normalized * 0.015f, q, new Vector3(0.065f, 0.065f, 0.035f));
            Spawn("GaugeDial", root, halo, new[] { dialM }, c - face.normalized * 0.0215f, q, Vector3.one * 0.115f);
            for (int i = 0; i <= 6; i++)
            {
                float a = Mathf.Lerp(-120f, 120f, i / 6f) * Mathf.Deg2Rad;
                Vector3 off = q * new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.047f;
                Box("GaugeTick", c + off - face.normalized * 0.023f, q * Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg), new Vector3(0.004f, 0.012f, 0.002f), L.darkM);
            }
            GameObject n = Box("GaugeNeedle", c - face.normalized * 0.025f + q * (Quaternion.Euler(0f, 0f, -needleDeg) * new Vector3(0f, 0.02f, 0f)),
                               q * Quaternion.Euler(0f, 0f, -needleDeg), new Vector3(0.004f, 0.045f, 0.002f), needleM);
            return n.transform;
        }

        // Inline isolation valve with a red hand wheel on top.
        public void Valve(Vector3 centre, Vector3 pipeAxis, float pipeRadius)
        {
            Quaternion q = Quaternion.LookRotation(pipeAxis.normalized, Vector3.up);
            Box("ValveBody", centre, q, new Vector3(pipeRadius * 2.6f, pipeRadius * 2.4f, pipeRadius * 3f), L.redPaintM);
            Rod("ValveStem", centre, centre + Vector3.up * (pipeRadius + 0.16f), 0.014f, L.brassM);
            Spawn("ValveWheel", root, wheel, new[] { L.redPaintM }, centre + Vector3.up * (pipeRadius + 0.16f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
        }

        // Corrugated flexible vent duct with joint collars and suspension straps.
        public void Duct(Vector3 a, Vector3 b, float radius, float collarEvery, IList<float> strapAt, float strapTopY)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            Vector3 dir = d / len;
            Quaternion q = Quaternion.LookRotation(dir, Vector3.up);
            Spawn("VentDuct", root, Tube(track, "VentDuctMesh", radius, len, 14, true), new[] { L.ductM }, a, q, Vector3.one);
            for (float t = collarEvery; t < len - 0.2f; t += collarEvery)
                Spawn("DuctCollar", root, unitTube, new[] { L.darkM }, a + dir * (t - 0.06f), q, new Vector3(radius * 1.07f, radius * 1.07f, 0.12f));
            if (strapAt == null) return;
            for (int i = 0; i < strapAt.Count; i++)
            {
                float t = strapAt[i];
                if (t < 0f || t > len) continue;
                Vector3 p = a + dir * t;
                float top = p.y + radius;
                if (strapTopY <= top) continue;
                Box("DuctStrap", new Vector3(p.x, (top + strapTopY) * 0.5f, p.z), q, new Vector3(0.035f, strapTopY - top + 0.02f, 0.05f), L.darkM);
                Spawn("DuctBand", root, unitTube, new[] { L.darkM }, p - dir * 0.025f, q, new Vector3(radius * 1.03f, radius * 1.03f, 0.05f));
            }
        }

        // Sagging armoured cable on porcelain insulators, each hung from a steel wall bracket.
        public void Cable(IList<Vector3> hangers, IList<Vector3> wallAnchors, float sag)
        {
            List<Vector3> path = new List<Vector3>(hangers.Count);
            for (int i = 0; i < hangers.Count; i++) path.Add(hangers[i] + Vector3.down * 0.125f);
            Spawn("ArmouredCable", root, SaggingCable(track, path, 0.024f, sag), new[] { L.cableM }, Vector3.zero, Quaternion.identity, Vector3.one);
            for (int i = 0; i < hangers.Count; i++)
            {
                Spawn("Insulator", root, insulator, new[] { L.porcelainM }, hangers[i], Quaternion.identity, Vector3.one);
                if (wallAnchors != null && i < wallAnchors.Count)
                {
                    Rod("CableBracket", wallAnchors[i], hangers[i] + Vector3.up * 0.02f, 0.012f, L.darkM);
                    Box("BracketPlate", wallAnchors[i], Quaternion.LookRotation(hangers[i] - wallAnchors[i], Vector3.up), new Vector3(0.08f, 0.08f, 0.01f), L.darkM);
                }
            }
        }

        // Rough-hewn timber set: two notched props, a cap piece and hardwood crown wedges.
        public void TimberSet(Vector3 centre, Tunnel tunnel, float halfSpan, float postH, float capHalfLen, int seed)
        {
            Vector3 ax = tunnel.axis.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, ax).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                float tilt = (Hash01(seed, s + 3, 61) - 0.5f) * 3f;
                Quaternion lean = Quaternion.AngleAxis(tilt, ax) * Quaternion.AngleAxis(-s * 2.5f, ax);
                Spawn("TimberProp", root, posts[Mathf.Abs(seed + s) % 3], new[] { L.timberM }, centre + right * (s * halfSpan), lean, new Vector3(1f, postH / 2.9f, 1f));
                Box("PropFootBlock", centre + right * (s * halfSpan) + Vector3.up * 0.04f, Quaternion.LookRotation(ax, Vector3.up), new Vector3(0.3f, 0.08f, 0.3f), L.timberM);
            }
            int key = Mathf.RoundToInt(capHalfLen * 100f) * 3 + Mathf.Abs(seed % 3);
            Mesh capMesh;
            if (!caps.TryGetValue(key, out capMesh))
            {
                capMesh = HewnTimber(track, capHalfLen * 2f, 0.12f, 700 + key, false);
                caps[key] = capMesh;
            }
            float capY = postH + 0.1f;
            Spawn("TimberCap", root, capMesh, new[] { L.timberM }, centre - right * capHalfLen + Vector3.up * capY, Quaternion.FromToRotation(Vector3.up, right), Vector3.one);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end = centre + right * (side * (capHalfLen + 0.002f)) + Vector3.up * capY;
                Spawn("SawnCapEnd", root, endCut, new[] { endGrain }, end,
                    Quaternion.LookRotation(side * right, Vector3.up) * Quaternion.Euler(0f, 0f, seed * 23f), Vector3.one);
            }
            float along = Vector3.Dot(centre - tunnel.origin, ax);
            for (int side = -1; side <= 1; side += 2)
            {
                float lateral = side * capHalfLen * 0.58f;
                Vector3 seat = centre + right * lateral + Vector3.up * (capY + 0.10f);
                float gap = Mathf.Max(0.025f, tunnel.RoofPoint(along, lateral).y - seat.y);
                float wedgeHeight = Mathf.Min(0.15f, gap);
                float packing = gap - wedgeHeight;
                if (packing > 0.01f)
                    Box("CrownPacking", seat + Vector3.up * (packing * 0.5f), Quaternion.LookRotation(ax),
                        new Vector3(0.24f, packing, 0.34f), L.timberM);
                Spawn("CrownWedge", root, wedge, new[] { L.timberM }, seat + Vector3.up * packing - ax * 0.16f,
                    Quaternion.LookRotation(ax), new Vector3(1.4f, wedgeHeight / 0.16f, 1f));
            }
        }

        public Mesh PostMesh(int i) { return posts[Mathf.Abs(i) % 3]; }
        public Mesh WedgeMesh { get { return wedge; } }

        // Bulkhead lamp: housing, lens, guard bars, mounting chain
        // and a camera-facing halo (dynamic parent). Brightness follows the light every frame.
        public GlowSet.Glow Lamp(Transform dynParent, Vector3 lens, float mountY, Material lensMat, Light light, Color warm, GlowSet glows, float haloAlpha)
        {
            Box("LampHousing", lens + Vector3.up * 0.065f, Quaternion.identity, new Vector3(0.24f, 0.1f, 0.5f), L.darkM);
            foreach (float end in new[] { -1f, 1f })
            {
                Vector3 gland = lens + new Vector3(0f, 0.065f, end * 0.25f);
                Rod("LampCableGland", gland, gland + Vector3.forward * end * 0.05f, 0.034f, L.brassM);
                Box("GuardEndPlate", lens + new Vector3(0f, 0.005f, end * 0.22f),
                    Quaternion.identity, new Vector3(0.22f, 0.055f, 0.024f), L.steelM);
            }
            Spawn("LampLens", dynParent, cube, new[] { lensMat }, lens, Quaternion.identity, new Vector3(0.18f, 0.025f, 0.42f));
            for (int i = -1; i <= 1; i++)
                Box("LampGuard", lens + new Vector3(0f, -0.02f, i * 0.14f), Quaternion.identity, new Vector3(0.21f, 0.012f, 0.012f), L.darkM);
            Box("LampGuardRail", lens + new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(0.012f, 0.012f, 0.46f), L.darkM);
            if (mountY > lens.y + 0.12f)
            {
                Rod("LampChain", lens + new Vector3(0f, 0.115f, -0.18f), new Vector3(lens.x, mountY, lens.z - 0.18f), 0.006f, L.darkM);
                Rod("LampChain", lens + new Vector3(0f, 0.115f, 0.18f), new Vector3(lens.x, mountY, lens.z + 0.18f), 0.006f, L.darkM);
            }
            Material haloM = Additive(track, "LampHalo", L.soft, new Color(warm.r, warm.g, warm.b, haloAlpha));
            GameObject h = Spawn("LampHalo", dynParent, halo, new[] { haloM }, lens + Vector3.down * 0.05f, Quaternion.identity, Vector3.one * 0.9f);
            return glows.Add(light, h.transform, haloM, warm, haloAlpha, 0.95f, false);
        }

        // Halo only (strobe beacons, station lamps).
        public GlowSet.Glow Halo(Transform dynParent, Vector3 pos, Light light, Color c, GlowSet glows, float alpha, float size, bool strobe)
        {
            Material haloM = Additive(track, "Halo", L.soft, new Color(c.r, c.g, c.b, alpha));
            GameObject h = Spawn("Halo", dynParent, halo, new[] { haloM }, pos, Quaternion.identity, Vector3.one * size);
            return glows.Add(light, h.transform, haloM, c, alpha, size, strobe);
        }
    }
}

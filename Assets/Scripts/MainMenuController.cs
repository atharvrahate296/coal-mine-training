// =====================================================================
//  MainMenuController.cs  -  CoalMineVR home screen (v6)
//  "Obsidian Glass & Precision Telemetry"
//  CoalMineVR industrial safety training platform
//
//  Engine : Unity 6 (6000.5.x) + URP 17.5 | Android 10+ (API 29+), IL2CPP, ARM64
//
//  Drop-in replacement. Put it on the "MenuController" object in the
//  MainMenu scene. The whole UI is built in code (uGUI + TextMeshPro), so
//  no scene wiring and no image assets are needed. Public entry points are
//  kept: OnStartARMode(), OnVRModeClicked(), OnCloseVRPopup(), ShowToast().
//
//  v6 LOOK
//   - Obsidian gradient backdrop (#06090E -> #0B111A) with a soft vignette,
//     faint amber / cyan volumetric glows, slowly drifting radar contour
//     lines and two parallax layers of floating dust motes (RawImage UV
//     drift on procedural, tileable textures; own sub-canvas so the drift
//     never re-batches the interactive UI).
//   - Frosted glass cards (#0E1520 @ ~80 %) with a 1.5 px rim
//     (white @ 14 %), a brighter top-edge specular gradient and layered
//     soft drop-shadow backplates (SDF sprites). No rivets, no hazard
//     stripes.
//   - Palette: amber #F59E0B -> #FBBF24 (AR), cyan #0EA5E9 -> #38BDF8 (VR),
//     emerald #10B981 (live / ready status).
//   - Header COALMINE VR + subtitle + institution, then a telemetry pill
//     bar: start/end training button, live
//     status pill (pulsing emerald LED + HH:mm clock, refreshed once a
//     second) and a compact SERVER button.
//   - Two hero module cards with procedural SDF icon badges, category
//     pill, title, 2-line summary, tag pills and a full-width gradient CTA
//     (0.96x press spring + moving sheen).
//   - Floating telemetry dock: 6 AR MODULES | 5 VR SCENARIOS |
//     DGMS COMPLIANT | v1.0.0.
//   - Glass dialogs with fade + scale spring (each its own coroutine).
//
//  KEPT BEHAVIOUR
//   - Per-dialog ModalState (own coroutine + isOpen), so closing one
//     dialog never cancels another.
//   - Starting training selects a saved trainee or creates a profile on this device.
//     The selected ID remains fixed until the training session ends.
//   - SERVER CONFIG: PlayerPrefs "CMVR_BackendUrl"
//     (default https://coal-mine-training.vercel.app), SAVE / RESET DEFAULT / OPEN DASHBOARD / CLOSE.
//   - Scenario 01 deployment: standard joystick / gyro or AR floor marker,
//     handed over with PlayerPrefs "CMVR_UseMarker".
//   - Scenario 02: controlled blasting scene.
//   - Scenarios 03 to 05: MORE DRILLS dialog. All three run in the ScenarioMode
//     scene; the choice is handed over with ScenarioLaunchRequest.
//   - BackendSync values pushed by reflection (no compile dependency).
//   - Safe area, forced portrait, old canvases hidden, Android back key.
//   - Every runtime Texture2D and Sprite is destroyed in OnDestroy().
//
//  All on-screen text is plain ASCII so it renders in the default TMP font.
// =====================================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using CoalMineVR.Scenarios;
using CoalMineVR.Scenarios.ElectricalFault;
using CoalMineVR.Scenarios.RescueTeam;
using CoalMineVR.Scenarios.VentilationFailure;

public class MainMenuController : MonoBehaviour
{
    [Header("Scenes (must be in Build Profiles)")]
    public string arSceneName = "ARMode";
    public string vrSceneName = "VRMode";
    public string blastingSceneName = "BlastingMode";

    [Header("Console identity (no personal names)")]
    [Tooltip("Display title. Scenes that still carry the old default \"MINE DISPATCH CONSOLE\" show the new title.")]
    public string consoleTitle = "COALMINE VR";
    public string consoleSubtitle = "UNDERGROUND SAFETY & EMERGENCY SIMULATOR";
    public string institution = "VIT PUNE  -  CSE AI&ML";
    [Tooltip("Fallback trainee ID used before a training profile is selected.")]
    public string operatorId = "EMP-1042";
    [Tooltip("Status word in the telemetry pill, shown as '<status> - ATLAS SYNC' while the device has a network.")]
    public string systemStatus = "ONLINE";
    [Tooltip("Station name shown in the SERVER CONFIG dialog.")]
    public string stationName = "SURFACE CONTROL ROOM";

    [Header("Backend")]
    [Tooltip("Default backend API URL. The live value is edited with SERVER CONFIG and stored in PlayerPrefs CMVR_BackendUrl.")]
    public string defaultBackendUrl = BackendSync.ProductionBackendUrl;

    [Header("Look")]
    [Tooltip("Optional background photo (e.g. MainMenuMineBackground). If empty, the script reuses a sprite named *Background* found in the scene.")]
    public Texture2D backgroundTexture;
    [Tooltip("Opacity of the obsidian gradient drawn over the background photo (only used when a photo is present).")]
    [Range(0f, 0.95f)] public float backgroundShade = 0.56f;
    [Tooltip("Strength of the frosted-glass grain on cards and dialogs (formerly the brushed-metal grain).")]
    [Range(0f, 0.35f)] public float metalStrength = 0.15f;
    [Tooltip("Slow-drifting radar contour lines behind the cards (formerly the blueprint grid).")]
    public bool showBlueprintGrid = true;
    public bool hideOtherCanvases = true;
    public bool forcePortrait = true;

    // =================================================================
    //  TYPE SCALE + LAYOUT  (canvas reference 1080 x 1920 portrait)
    // =================================================================
    const float FsDisplay = 66f;   // COALMINE VR
    const float FsH1      = 36f;   // dialog titles
    const float FsTitle   = 40f;   // hero card titles
    const float FsH2      = 27f;   // option rows, dock values
    const float FsButton  = 28f;   // CTA labels
    const float FsBody    = 23f;   // summaries, URL field
    const float FsSub     = 22f;   // header subtitle
    const float FsLabel   = 20f;   // descriptions, toast
    const float FsMicro   = 17f;   // category pills, section head
    const float FsNano    = 15f;   // tags, captions

    const float TouchMin      = 110f;   // 48 dp minimum touch target
    const float CtaHeight     = 116f;
    const float Margin        = 36f;
    const float HeaderTop     = 30f;
    const float BarTop        = 196f;
    const float ContentTop    = 336f;
    const float DockBottom    = 22f;
    const float DockHeight    = 100f;
    const float ContentBottom = 148f;
    const float RowHeight     = 372f;
    const float RimWidth      = 1.5f;
    const string AppVersionLabel = "v1.0.0";

    // ---------- palette: Obsidian Glass & Precision Telemetry ----------
    static readonly Color ColObsidian  = new Color(0.024f, 0.035f, 0.055f, 1f);    // #06090E
    static readonly Color ColGlass     = new Color(0.055f, 0.082f, 0.125f, 0.80f); // #0E1520 @ 80 %
    static readonly Color ColGlassHi   = new Color(0.075f, 0.106f, 0.153f, 0.90f); // raised glass rows
    static readonly Color ColGlassDeep = new Color(0.043f, 0.067f, 0.102f, 0.95f); // dialogs (#0B111A)
    static readonly Color ColRim       = new Color(1f, 1f, 1f, 0.14f);
    static readonly Color ColRimInput  = new Color(1f, 1f, 1f, 0.16f);
    static readonly Color ColAmber     = new Color(0.961f, 0.620f, 0.043f, 1f);    // #F59E0B
    static readonly Color ColAmberHi   = new Color(0.984f, 0.749f, 0.141f, 1f);    // #FBBF24
    static readonly Color ColCyan      = new Color(0.055f, 0.647f, 0.914f, 1f);    // #0EA5E9
    static readonly Color ColCyanHi    = new Color(0.220f, 0.741f, 0.973f, 1f);    // #38BDF8
    static readonly Color ColEmerald   = new Color(0.063f, 0.725f, 0.506f, 1f);    // #10B981
    static readonly Color ColEmeraldHi = new Color(0.204f, 0.827f, 0.600f, 1f);    // #34D399
    static readonly Color ColCrimson   = new Color(0.957f, 0.247f, 0.369f, 1f);    // #F43F5E
    static readonly Color ColText      = new Color(0.902f, 0.929f, 0.961f, 1f);    // #E6EDF5
    static readonly Color ColMuted     = new Color(0.580f, 0.639f, 0.722f, 1f);    // #94A3B8
    static readonly Color ColFaint     = new Color(0.392f, 0.455f, 0.545f, 1f);    // #64748B
    static readonly Color ColInk       = new Color(0.024f, 0.035f, 0.055f, 1f);    // CTA text

    // ---------- PlayerPrefs keys (shared with the drill scenes) ----------
    const string UseMarkerPrefKey  = "CMVR_UseMarker";    // 1 = with marker, 0 = without (MineSimulationManager)
    const string TraineeIdPrefKey  = "CMVR_TraineeId";    // AR, Scenario 01, Scenario 02, BackendSync
    const string BackendUrlPrefKey = "CMVR_BackendUrl";   // BackendSync
    const string DefaultTraineeId  = "EMP-1042";

    // Old serialized defaults (scenes saved with v4/v5 still carry them).
    const string LegacyTitle       = "MINE DISPATCH CONSOLE";
    const string LegacySubtitle    = "AR / VR SAFETY TRAINING & ASSESSMENT";

    // ---------- modal state: one coroutine handle + state per dialog ----------
    class ModalState
    {
        public GameObject root;
        public CanvasGroup group;
        public RectTransform panel;
        public Coroutine co;      // this dialog's own animation; never shared
        public bool isOpen;       // logical state (true while opening / open)
    }

    // Press-down spring feedback for buttons.
    class PressFx
    {
        public RectTransform rt;
        public Selectable sel;
        public bool down;
        public float k = 1f, v;
    }

    // One frosted glass surface: container + fill + rim.
    sealed class Glass
    {
        public RectTransform rt;
        public Image fill;
        public Image rim;
    }

    // Linear vertex-colour gradient for any uGUI Graphic (works with sliced
    // sprites because the colour is a linear function of vertex position).
    public sealed class MenuGradient : BaseMeshEffect
    {
        public Color from = Color.white;
        public Color to = Color.white;
        public Vector2 direction = Vector2.right;

        public void Configure(Color a, Color b, Vector2 dir)
        {
            from = a;
            to = b;
            direction = dir;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null) return;
            int count = vh.currentVertCount;
            if (count == 0) return;
            UIVertex vert = UIVertex.simpleVert;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vert, i);
                float p = vert.position.x * direction.x + vert.position.y * direction.y;
                if (p < min) min = p;
                if (p > max) max = p;
            }
            float span = max - min;
            if (span < 0.0001f) span = 1f;
            for (int i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vert, i);
                float p = vert.position.x * direction.x + vert.position.y * direction.y;
                Color g = Color.LerpUnclamped(from, to, (p - min) / span);
                Color vc = vert.color;
                vert.color = vc * g;
                vh.SetUIVertex(vert, i);
            }
        }
    }

    // ---------- runtime refs ----------
    Canvas canvas;
    RectTransform rootRT, safeRT;
    RawImage backgroundPhoto, contourLayer, dustFar, dustNear;
    Vector2 contourTile = Vector2.one, dustFarTile = Vector2.one, dustNearTile = Vector2.one;
    Image statusDot, statusPing, statusHalo, arGlow, vrGlow;
    TextMeshProUGUI clockText, statusText;
    Color statusColor = new Color(0.063f, 0.725f, 0.506f, 1f);
    ModalState infoModal, moreModal, modeModal, configModal;
    CanvasGroup toastGroup, fadeGroup;
    Image toastEdge, toastHalo;
    TextMeshProUGUI toastText, fadeLabel;
    RectTransform loadBar;
    GameObject loadTrack;

    // Session splash card (shown for ~3.5 s before a training scene loads).
    GameObject sessionCard;
    TextMeshProUGUI sessionCardScenario, sessionCardId, sessionCardTrainee, sessionCardStatus, sessionCardCountdown;
    Button s1Button, s2Button;
    TextMeshProUGUI s1Badge, s2Badge;
    Image s1BadgeBg, s2BadgeBg;
    readonly Button[] moreButtons = new Button[3];              // Scenarios 03 to 05
    readonly TextMeshProUGUI[] moreBadges = new TextMeshProUGUI[3];
    readonly Image[] moreBadgeBgs = new Image[3];
    GameObject lastUsedStandard, lastUsedMarker;
    TMP_InputField urlField, traineeSearch, newTraineeName, newTraineeId;
    Image urlRim;
    TextMeshProUGUI urlStatus, trainingButtonLabel, rosterMatch, trainingSummary;
    ModalState traineeModal, addTraineeModal, finishTrainingModal, resumeTrainingModal;
    GameObject trainingModules;
    BackendSync.TraineeProfile selectedTrainee;
    Button selectTraineeButton;
    int rosterIndex;
    readonly List<CanvasGroup> introGroups = new List<CanvasGroup>();
    readonly List<PressFx> pressFx = new List<PressFx>();
    readonly List<RawImage> sheens = new List<RawImage>();

    // ---------- procedural art (all tracked, all destroyed in OnDestroy) ----------
    readonly List<Texture2D> runtimeTextures = new List<Texture2D>();
    readonly List<Sprite> runtimeSprites = new List<Sprite>();
    readonly Dictionary<int, Sprite> fillSprites = new Dictionary<int, Sprite>();
    readonly Dictionary<int, Sprite> rimSprites = new Dictionary<int, Sprite>();
    readonly Dictionary<int, Sprite> specSprites = new Dictionary<int, Sprite>();
    Texture2D bgTex, dustTex, contourTex, frostTex, sheenTex;
    Sprite shadowSprite, glowSprite, circleSprite, ringSprite, squircleSprite, squircleRimSprite;
    Sprite iconAR, iconVR, iconGear, iconArrow, iconCheck, iconBlast, iconJoystick, iconMarker;

    Coroutine toastCo;
    Rect lastSafe;
    int lastW, lastH;
    bool loading;
    float lastBackTime = -10f;
    float lastClockTick = -10f;
    int lastClockMinute = -1;
    int lastNetState = -1;
    string activeTraineeId;

    // =================================================================
    //  LIFECYCLE
    // =================================================================
    void Start()
    {
        Time.timeScale = 1f; // in case we returned from a paused scene
        if (forcePortrait) Screen.orientation = ScreenOrientation.Portrait;

        consoleTitle    = Modernize(consoleTitle, LegacyTitle, "COALMINE VR");
        consoleSubtitle = Modernize(consoleSubtitle, LegacySubtitle, "UNDERGROUND SAFETY & EMERGENCY SIMULATOR");

        string fallbackId = string.IsNullOrEmpty(operatorId) ? DefaultTraineeId : operatorId;
        activeTraineeId = SanitizeId(PlayerPrefs.GetString(TraineeIdPrefKey, fallbackId));
        if (string.IsNullOrEmpty(activeTraineeId)) activeTraineeId = SanitizeId(fallbackId);
        if (string.IsNullOrEmpty(activeTraineeId)) activeTraineeId = DefaultTraineeId;
        operatorId = activeTraineeId;
        PlayerPrefs.SetString(TraineeIdPrefKey, activeTraineeId);
        PlayerPrefs.Save();

        EnsureEventSystem();
        CaptureOldBackground();
        if (hideOtherCanvases) HideOtherCanvases();

        BuildArt();
        BuildConsole();
        BackendSync.EnsureInstance();
        PushBackendString(new[] { "traineeId", "TraineeId", "operatorId", "OperatorId" }, activeTraineeId);
        RefreshTrainingHome();
        if (BackendSync.EnsureInstance().NeedsTrainingResume) OpenModalState(resumeTrainingModal);
        RefreshTelemetry();
        StartCoroutine(IntroRoutine());
    }

    void Update()
    {
        if (canvas == null) return;

        if (Screen.safeArea != lastSafe || Screen.width != lastW || Screen.height != lastH)
        {
            ApplySafeArea();
            FitBackground();
        }

        float t = Time.unscaledTime;
        ApplyDrift(t);

        // Live status LED: breathing core + expanding ping ring.
        if (statusDot != null)
            statusDot.color = WithA(statusColor, 0.70f + 0.30f * Mathf.Sin(t * 3.2f));
        if (statusPing != null)
        {
            float ph = Mathf.Repeat(t * 0.8f, 1f);
            float s = 1f + ph * 1.6f;
            statusPing.rectTransform.localScale = new Vector3(s, s, 1f);
            statusPing.color = WithA(statusColor, (1f - ph) * 0.70f);
        }

        // Hero badge halos breathe slowly, out of phase.
        if (arGlow != null) arGlow.color = WithA(ColAmber, 0.24f + 0.10f * Mathf.Sin(t * 1.6f));
        if (vrGlow != null) vrGlow.color = WithA(ColCyan, 0.24f + 0.10f * Mathf.Sin(t * 1.6f + 1.7f));

        // CTA sheen sweeps (uvRect only changes while a sweep is visible).
        for (int i = 0; i < sheens.Count; i++)
        {
            RawImage sh = sheens[i];
            if (sh == null || !sh.isActiveAndEnabled) continue;
            float ph = Mathf.Repeat(t * 0.28f + i * 0.31f, 1f);
            float x = ph < 0.5f ? Mathf.Lerp(1.2f, -1.2f, ph / 0.5f) : -2f;
            sh.uvRect = new Rect(x, 0f, 1f, 1f);
        }

        // Clock + network state: one check per second, text only on change.
        if (t - lastClockTick >= 1f)
        {
            lastClockTick = t;
            RefreshTelemetry();
            RefreshTrainingLabel();
        }

        UpdatePressFx(Time.unscaledDeltaTime);
        HandleBackKey();
    }

    void OnDestroy()
    {
        for (int i = 0; i < runtimeSprites.Count; i++)
            if (runtimeSprites[i] != null) Destroy(runtimeSprites[i]);
        for (int i = 0; i < runtimeTextures.Count; i++)
            if (runtimeTextures[i] != null) Destroy(runtimeTextures[i]);
        runtimeSprites.Clear();
        runtimeTextures.Clear();
        fillSprites.Clear();
        rimSprites.Clear();
        specSprites.Clear();
        sheens.Clear();
        pressFx.Clear();
    }

    static string Modernize(string value, string legacy, string modern)
    {
        if (string.IsNullOrEmpty(value) || value == legacy) return modern;
        return value;
    }

    // =================================================================
    //  SCENE PREP
    // =================================================================
    void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    // Reuse the background photo of the old menu, if any.
    void CaptureOldBackground()
    {
        if (backgroundTexture != null) return;
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Image im in go.GetComponentsInChildren<Image>(true))
            {
                if (im.sprite != null && im.sprite.name.ToLowerInvariant().Contains("background"))
                {
                    backgroundTexture = im.sprite.texture;
                    return;
                }
            }
        }
    }

    // Disable the old menu canvas(es) so they don't sit behind the new UI.
    void HideOtherCanvases()
    {
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true))
            {
                if (!c.isRootCanvas) continue;
                if (transform.IsChildOf(c.transform)) continue;
                c.gameObject.SetActive(false);
            }
        }
    }

    // =================================================================
    //  UI BUILD
    // =================================================================
    void BuildConsole()
    {
        GameObject rootGO = new GameObject("ObsidianTelemetryHUD");
        canvas = rootGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        CanvasScaler scaler = rootGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        rootGO.AddComponent<GraphicRaycaster>();
        rootRT = (RectTransform)rootGO.transform;

        BuildBackground();

        safeRT = NewRect("SafeArea", rootRT);
        ApplySafeArea();

        BuildHeader(safeRT);
        BuildPillBar(safeRT);
        BuildContent(safeRT);
        BuildDock(safeRT);

        // Sibling order = stacking order: scenario < more drills < mode < config < toast < fade.
        BuildScenarioModal(rootRT);
        BuildMoreModal(rootRT);
        BuildModeModal(rootRT);
        BuildConfigModal(rootRT);
        BuildTrainingDialogs(rootRT);
        BuildToast(rootRT);
        BuildFadeOverlay(rootRT);

        foreach (CanvasGroup g in introGroups) g.alpha = 0f;
    }

    // Obsidian gradient + optional photo + volumetric glows + radar contours + dust.
    // Lives in its own nested canvas so the per-frame UV drift only rebuilds this layer.
    void BuildBackground()
    {
        RectTransform back = NewRect("Backdrop", rootRT);
        Fill(back, 0, 0, 0, 0);
        back.gameObject.AddComponent<Canvas>();

        Image solid = Plain("Obsidian", back, ColObsidian);
        Fill(solid.rectTransform, 0, 0, 0, 0);

        if (backgroundTexture != null)
        {
            RectTransform rt = NewRect("BackdropPhoto", back);
            Fill(rt, 0, 0, 0, 0);
            backgroundPhoto = rt.gameObject.AddComponent<RawImage>();
            backgroundPhoto.texture = backgroundTexture;
            backgroundPhoto.raycastTarget = false;
        }

        RawImage grad = Layer("ObsidianGradient", back, bgTex,
                              new Color(1f, 1f, 1f, backgroundTexture != null ? backgroundShade : 1f));
        grad.uvRect = new Rect(0f, 0f, 1f, 1f);

        Image amber = NewImage("AmbientAmber", back, glowSprite, WithA(ColAmber, 0.07f));
        Fixed(amber.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(60f, -240f), new Vector2(1300f, 1300f));
        Image cyan = NewImage("AmbientCyan", back, glowSprite, WithA(ColCyan, backgroundTexture != null ? 0.018f : 0.08f));
        Fixed(cyan.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-40f, 420f), new Vector2(1400f, 1400f));

        if (showBlueprintGrid && contourTex != null)
            contourLayer = Layer("RadarContours", back, contourTex, new Color(0.22f, 0.74f, 0.97f, backgroundTexture != null ? 0.028f : 0.075f));
        dustFar = Layer("DustFar", back, dustTex, new Color(0.88f, 0.79f, 0.68f, 0.16f));
        dustNear = Layer("DustNear", back, dustTex, new Color(1f, 0.91f, 0.75f, 0.21f));

        FitBackground();
    }

    RawImage Layer(string name, Transform parent, Texture tex, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Fill(rt, 0, 0, 0, 0);
        RawImage ri = rt.gameObject.AddComponent<RawImage>();
        ri.texture = tex;
        ri.color = color;
        ri.raycastTarget = false;
        return ri;
    }

    // -----------------------------------------------------------------
    //  HEADER: COALMINE VR + subtitle + institution
    // -----------------------------------------------------------------
    void BuildHeader(Transform parent)
    {
        RectTransform header = NewRect("Header", parent);
        TopStrip(header, Margin, Margin, HeaderTop, 150f);
        introGroups.Add(header.gameObject.AddComponent<CanvasGroup>());

        TextMeshProUGUI title = Txt(header, AccentLastWord(consoleTitle), FsDisplay, ColText,
                                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        title.characterSpacing = 5f;
        TopStrip(title.rectTransform, 0f, 0f, 0f, 80f);

        TextMeshProUGUI sub = Txt(header, consoleSubtitle, FsSub, WithA(ColText, 0.80f),
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        sub.characterSpacing = 3f;
        TopStrip(sub.rectTransform, 2f, 0f, 84f, 32f);

        Image accent = Plain("AccentLine", header, Color.white);
        Fixed(accent.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(2f, -133f), new Vector2(88f, 4f));
        SetGradient(accent, ColAmber, ColCyanHi, Vector2.right);

        TextMeshProUGUI inst = Txt(header, institution, FsMicro, ColMuted,
                                   TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        inst.characterSpacing = 3f;
        TopStrip(inst.rectTransform, 108f, 0f, 120f, 26f);
    }

    static string AccentLastWord(string title)
    {
        if (string.IsNullOrEmpty(title)) return "";
        int sp = title.LastIndexOf(' ');
        if (sp <= 0 || sp >= title.Length - 1) return title;
        return title.Substring(0, sp + 1) + "<color=#38BDF8>" + title.Substring(sp + 1) + "</color>";
    }

    // -----------------------------------------------------------------
    //  TELEMETRY PILL BAR: Trainee ID | live status | SERVER
    // -----------------------------------------------------------------
    void BuildPillBar(Transform parent)
    {
        RectTransform bar = NewRect("TelemetryBar", parent);
        TopStrip(bar, Margin, Margin, BarTop, TouchMin);
        introGroups.Add(bar.gameObject.AddComponent<CanvasGroup>());

        HorizontalLayoutGroup hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        BuildTraineePill(bar);
        BuildStatusPill(bar);
        BuildServerButton(bar);
    }

    void BuildTraineePill(Transform parent)
    {
        Button button = GhostButton(parent, "TrainingSession", "START TRAINING", ColAmberHi, OpenTrainingAction, 24f);
        trainingButtonLabel = button.GetComponentInChildren<TextMeshProUGUI>();
        LayoutElement layout = button.GetComponent<LayoutElement>();
        layout.minWidth = 290f;
        layout.preferredWidth = 360f;
        layout.flexibleWidth = 1.25f;
    }

    void OpenTrainingAction()
    {
        if (loading) return;
        BackendSync sync = BackendSync.EnsureInstance();
        if (sync.HasTraining)
        {
            trainingSummary.text = sync.TrainingTrainee + "\n" + sync.TrainingId + "\n" +
                sync.CompletedRuns + " completed · " + sync.AbandonedRuns + " ended early";
            finishTrainingModal.root.transform.SetAsLastSibling();
            OpenModalState(finishTrainingModal);
            return;
        }
        traineeSearch.SetTextWithoutNotify("");
        rosterIndex = 0;
        RefreshTraineeMatch();
        OpenModalState(traineeModal);
    }

    void RefreshTrainingHome()
    {
        BackendSync sync = BackendSync.EnsureInstance();
        trainingModules.SetActive(sync.HasTraining && !sync.NeedsTrainingResume);
        trainingButtonLabel.text = sync.HasTraining ? "END SESSION" : "START TRAINING";
        trainingSummary.text = sync.HasTraining ? sync.TrainingTrainee + "\n" + sync.TrainingId : "";
        RefreshTrainingLabel();
    }

    void RefreshTrainingLabel()
    {
        BackendSync sync = BackendSync.EnsureInstance();
        if (!sync.HasTraining) return;
        System.TimeSpan elapsed = sync.TrainingElapsed;
        trainingHomeLabel.text = sync.TrainingTrainee + "   /   " + sync.CompletedRuns + " completed   /   " +
            (int)elapsed.TotalMinutes + "m " + elapsed.Seconds.ToString("D2") + "s\n" + sync.TrainingId;
    }

    TextMeshProUGUI trainingHomeLabel;

    void BuildTrainingDialogs(Transform parent)
    {
        traineeModal = NewModal("SelectTrainee", parent, 430f, () => CloseModalState(traineeModal),
            ColCyan, ColCyanHi, iconCheck, "START TRAINING", "SELECT TRAINEE", "Search saved trainees by name or employee ID.");
        RectTransform panel = traineeModal.panel;
        traineeSearch = TrainingInput(panel, "TraineeSearch", "Name or employee ID", 230f);
        traineeSearch.onValueChanged.AddListener(_ => { rosterIndex = 0; RefreshTraineeMatch(); });
        rosterMatch = Txt(panel, "", FsBody, ColText, TextAlignmentOptions.Center, FontStyles.Normal, false, false);
        rosterMatch.richText = false;
        TopStrip(rosterMatch.rectTransform, 36f, 36f, 360f, 60f);
        TrainingButton(panel, "NextTrainee", "NEXT MATCH", 424f, () => { rosterIndex++; RefreshTraineeMatch(); });
        selectTraineeButton = TrainingButton(panel, "UseTrainee", "START SESSION", 548f, () => ConfirmTrainee(selectedTrainee));
        TrainingButton(panel, "AddTrainee", "ADD TRAINEE", 672f, () =>
        {
            newTraineeName.SetTextWithoutNotify("");
            newTraineeId.SetTextWithoutNotify("");
            CloseModalState(traineeModal);
            OpenModalState(addTraineeModal);
        });
        traineeModal.root.SetActive(false);

        addTraineeModal = NewModal("AddTrainee", parent, 425f, BackToRoster,
            ColCyan, ColCyanHi, iconCheck, "START TRAINING", "ADD TRAINEE", "Saved profiles can be reused on this device.");
        panel = addTraineeModal.panel;
        newTraineeName = TrainingInput(panel, "FullName", "Full name", 230f);
        newTraineeId = TrainingInput(panel, "EmployeeId", "Employee ID", 360f);
        newTraineeId.characterLimit = 16;
        newTraineeId.onValidateInput = ValidateIdChar;
        TrainingButton(panel, "SaveTrainee", "SAVE & START SESSION", 500f, SaveNewTrainee);
        TrainingButton(panel, "BackToRoster", "BACK", 624f, BackToRoster);
        addTraineeModal.root.SetActive(false);

        finishTrainingModal = NewModal("EndTraining", parent, 380f, () => CloseModalState(finishTrainingModal),
            ColAmber, ColAmberHi, iconCheck, "TRAINING SESSION", "END SESSION", "Review the runs before closing this session.");
        panel = finishTrainingModal.panel;
        trainingSummary = Txt(panel, "", FsBody, ColText, TextAlignmentOptions.Center, FontStyles.Normal, false, false);
        trainingSummary.richText = false;
        TopStrip(trainingSummary.rectTransform, 36f, 36f, 222f, 162f);
        TrainingButton(panel, "ConfirmEndTraining", "CONFIRM END SESSION", 418f, () =>
        {
            BackendSync.EnsureInstance().FinishTraining();
            CloseModalState(finishTrainingModal);
            CloseModalState(resumeTrainingModal);
            RefreshTrainingHome();
            ShowToast("TRAINING SESSION SAVED", 2.5f, ColEmerald);
        });
        TrainingButton(panel, "KeepTraining", "CONTINUE TRAINING", 542f, () => CloseModalState(finishTrainingModal));
        finishTrainingModal.root.SetActive(false);

        resumeTrainingModal = NewModal("ResumeTraining", parent, 365f, null,
            ColCyan, ColCyanHi, iconCheck, "TRAINING SESSION", "RESUME TRAINING",
            "An unfinished session is saved on this device.");
        panel = resumeTrainingModal.panel;
        TrainingButton(panel, "ResumeTraining", "RESUME SESSION", 300f, () =>
        {
            BackendSync.EnsureInstance().ResumeTraining();
            CloseModalState(resumeTrainingModal);
            RefreshTrainingHome();
        });
        TrainingButton(panel, "ReviewPreviousSession", "END PREVIOUS SESSION", 424f, OpenTrainingAction);
        resumeTrainingModal.root.SetActive(false);
    }

    TMP_InputField TrainingInput(RectTransform panel, string name, string placeholder, float top)
    {
        TMP_InputField input = MakeInputField(panel, name, "", placeholder, FsBody, 28,
            new Vector4(30f, 8f, 30f, 8f), out _);
        input.characterLimit = 60;
        input.lineType = TMP_InputField.LineType.SingleLine;
        TopStrip((RectTransform)input.transform, 36f, 36f, top, TouchMin);
        return input;
    }

    Button TrainingButton(RectTransform panel, string name, string label, float top, UnityEngine.Events.UnityAction action)
    {
        Button button = GhostButton(panel, name, label, ColCyanHi, action, FsButton);
        TopStrip((RectTransform)button.transform, 36f, 36f, top, TouchMin);
        return button;
    }

    void BackToRoster()
    {
        CloseModalState(addTraineeModal);
        RefreshTraineeMatch();
        OpenModalState(traineeModal);
    }

    void RefreshTraineeMatch()
    {
        string query = traineeSearch.text.Trim();
        var matches = BackendSync.GetTrainees().FindAll(profile =>
            profile.id.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            profile.name.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0);
        selectedTrainee = matches.Count == 0 ? null : matches[rosterIndex % matches.Count];
        selectTraineeButton.interactable = selectedTrainee != null;
        rosterMatch.text = selectedTrainee == null ? "No matching trainees" :
            selectedTrainee.name + " · " + selectedTrainee.id + "  (" +
            (rosterIndex % matches.Count + 1) + "/" + matches.Count + ")";
    }

    void SaveNewTrainee()
    {
        string id = SanitizeId(newTraineeId.text);
        string name = newTraineeName.text.Trim();
        if (id.Length == 0 || name.Length == 0)
        {
            ShowToast("ENTER NAME AND EMPLOYEE ID", 2.5f, ColAmber);
            return;
        }
        if (BackendSync.GetTrainees().Exists(profile => profile.id == id))
        {
            ShowToast("THIS EMPLOYEE ID IS ALREADY SAVED", 2.5f, ColAmber);
            return;
        }
        ConfirmTrainee(new BackendSync.TraineeProfile { id = id, name = name });
    }

    void ConfirmTrainee(BackendSync.TraineeProfile profile)
    {
        if (profile == null) return;
        BackendSync.EnsureInstance().StartTraining(profile);
        activeTraineeId = profile.id;
        CloseModalState(traineeModal);
        CloseModalState(addTraineeModal);
        RefreshTrainingHome();
    }

    void BuildStatusPill(Transform parent)
    {
        Glass g = MakeGlass("StatusPill", parent, 55, ColGlass, ColRim, 0.28f, 1, false, false);
        LayoutElement le = g.rt.gameObject.AddComponent<LayoutElement>();
        le.minWidth = 250f;
        le.preferredWidth = 320f;
        le.flexibleWidth = 1f;
        le.layoutPriority = 2;

        statusHalo = NewImage("StatusHalo", g.rt, glowSprite, WithA(ColEmerald, 0.35f));
        Fixed(statusHalo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(66f, 66f));
        statusPing = NewImage("StatusPing", g.rt, ringSprite, ColEmerald);
        Fixed(statusPing.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(24f, 24f));
        statusDot = NewImage("StatusDot", g.rt, circleSprite, ColEmerald);
        Fixed(statusDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(16f, 16f));

        statusText = Txt(g.rt, "", FsNano, ColEmeraldHi, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        statusText.characterSpacing = 2f;
        TopStrip(statusText.rectTransform, 78f, 24f, 20f, 24f);

        clockText = Txt(g.rt, "--:--", 34f, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        clockText.characterSpacing = 3f;
        TopStrip(clockText.rectTransform, 78f, 24f, 46f, 46f);

        TextMeshProUGUI local = Txt(g.rt, "LOCAL", FsNano, ColFaint, TextAlignmentOptions.MidlineRight, FontStyles.Bold, false, true);
        local.characterSpacing = 3f;
        TopStrip(local.rectTransform, 78f, 30f, 56f, 30f);
    }

    void BuildServerButton(Transform parent)
    {
        Glass g = MakeGlass("BtnServer", parent, 34, ColGlass, ColRim, 0.28f, 1, false, true);

        Image gear = NewImage("GearIcon", g.rt, iconGear, ColCyanHi);
        gear.preserveAspect = true;
        Fixed(gear.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(42f, 42f));

        TextMeshProUGUI l = Txt(g.rt, "SERVER", FsNano, ColText, TextAlignmentOptions.Center, FontStyles.Bold, false, true);
        l.characterSpacing = 3f;
        BottomStrip(l.rectTransform, 6f, 6f, 16f, 24f);

        Button b = FinishButton(g, OpenConfigModal);
        LayoutElement le = b.GetComponent<LayoutElement>();
        le.minWidth = 140f;
        le.preferredWidth = 150f;
        le.flexibleWidth = 0f;
        le.layoutPriority = 2;
    }

    // Clock (HH:mm, text only when the minute changes) + network state.
    void RefreshTelemetry()
    {
        System.DateTime now = System.DateTime.Now;
        int minute = now.Hour * 60 + now.Minute;
        if (clockText != null && minute != lastClockMinute)
        {
            lastClockMinute = minute;
            clockText.text = now.ToString("HH:mm");
        }

        int net = Application.internetReachability == NetworkReachability.NotReachable ? 0 : 1;
        if (net != lastNetState)
        {
            lastNetState = net;
            string word = string.IsNullOrEmpty(systemStatus) ? "ONLINE" : systemStatus;
            statusColor = net == 1 ? ColEmerald : ColAmber;
            if (statusText != null)
            {
                statusText.text = net == 1 ? word + " - ATLAS SYNC" : "OFFLINE - LOCAL QUEUE";
                statusText.color = net == 1 ? ColEmeraldHi : ColAmberHi;
            }
            if (statusHalo != null) statusHalo.color = WithA(statusColor, 0.35f);
        }
    }

    // -----------------------------------------------------------------
    //  CONTENT: section head + two hero module cards
    // -----------------------------------------------------------------
    void BuildContent(Transform parent)
    {
        RectTransform content = NewRect("Modules", parent);
        Fill(content, Margin, ContentBottom, Margin, ContentTop);
        trainingModules = content.gameObject;

        VerticalLayoutGroup vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 22f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        BuildSectionHead(content);
        trainingHomeLabel = Txt(content, "", FsLabel, ColText, TextAlignmentOptions.Center, FontStyles.Normal, false, false);
        trainingHomeLabel.richText = false;
        trainingHomeLabel.gameObject.AddComponent<LayoutElement>().preferredHeight = 74f;

        CanvasGroup arCard = BuildHeroCard(content, "Card_AR", ColAmber, ColAmberHi, iconAR,
            "MODULE 01  -  FIELD AR", "AR EQUIPMENT INSPECTION",
            "Scan mine safety gear through a live 3D reticle, lock all six PPE targets and prove it in a scored quiz.",
            new[] { "6 PPE TARGETS", "3D HOLOGRAM", "LIVE QUIZ" },
            "LAUNCH AR INSPECTION", OnStartARMode, out arGlow);

        CanvasGroup vrCard = BuildHeroCard(content, "Card_VR", ColCyan, ColCyanHi, iconVR,
            "MODULE 02  -  VR DRILLS", "VR DISASTER DRILLS",
            "Survive a roof fall, toxic gas and a blackout smoke maze, then run a controlled blast and misfire protocol.",
            new[] { "ROOF FALL", "SMOKE MAZE", "BLASTING" },
            "ENTER VR EMERGENCY DRILLS", OnVRModeClicked, out vrGlow);

        // Soaks up part of the spare height on tall phones so the cards do not over-stretch.
        RectTransform spacer = NewRect("Spacer", content);
        LayoutElement sp = spacer.gameObject.AddComponent<LayoutElement>();
        sp.minHeight = 0f;
        sp.preferredHeight = 0f;
        sp.flexibleHeight = 0.5f;

        introGroups.Add(arCard);
        introGroups.Add(vrCard);
    }

    void BuildSectionHead(Transform parent)
    {
        RectTransform head = NewRect("SectionHead", parent);
        LayoutElement le = head.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 40f;
        le.preferredHeight = 40f;
        le.flexibleHeight = 0f;
        introGroups.Add(head.gameObject.AddComponent<CanvasGroup>());

        TextMeshProUGUI l = Txt(head, "SELECT TRAINING MODULE", FsMicro, ColMuted,
                                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        l.characterSpacing = 4f;
        Fill(l.rectTransform, 4f, 0f, 0f, 0f);
        float lw = l.GetPreferredValues(l.text).x;

        TextMeshProUGUI r = Txt(head, "2 MODULES READY", FsNano, ColEmeraldHi,
                                TextAlignmentOptions.MidlineRight, FontStyles.Bold, false, true);
        r.characterSpacing = 3f;
        Fill(r.rectTransform, 0f, 0f, 4f, 0f);
        float rw = r.GetPreferredValues(r.text).x;

        Image dot = NewImage("ReadyDot", head, circleSprite, ColEmerald);
        Fixed(dot.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-rw - 20f, 0f), new Vector2(10f, 10f));

        Image rule = Plain("Rule", head, new Color(1f, 1f, 1f, 0.08f));
        RectTransform rrt = rule.rectTransform;
        rrt.anchorMin = new Vector2(0f, 0.5f);
        rrt.anchorMax = new Vector2(1f, 0.5f);
        rrt.offsetMin = new Vector2(lw + 24f, -0.75f);
        rrt.offsetMax = new Vector2(-(rw + 42f), 0.75f);
    }

    CanvasGroup BuildHeroCard(Transform parent, string name, Color acc, Color accHi, Sprite icon,
                              string category, string title, string summary, string[] tags,
                              string cta, UnityEngine.Events.UnityAction onClick, out Image glow)
    {
        Glass g = MakeGlass(name, parent, 40, Color.white, ColRim, 0.32f, 2, true, false);
        RectTransform card = g.rt;
        // Glass tinted by the module accent in the top-left corner, fading to neutral.
        Color tinted = Color.Lerp(ColGlass, acc, 0.10f);
        tinted.a = 0.82f;
        SetGradient(g.fill, tinted, ColGlass, new Vector2(1f, -1f));

        LayoutElement le = card.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 478f;
        le.preferredHeight = 500f;
        le.flexibleHeight = 1f;
        CanvasGroup cg = card.gameObject.AddComponent<CanvasGroup>();

        // Precision accent hairline along the top edge.
        Image hair = Plain("AccentHairline", card, Color.white);
        Fixed(hair.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -1f), new Vector2(300f, 2f));
        SetGradient(hair, WithA(accHi, 0.95f), WithA(accHi, 0f), Vector2.right);

        // Large faint watermark of the module emblem.
        Image wm = NewImage("Watermark", card, icon, WithA(accHi, 0.05f));
        wm.preserveAspect = true;
        Fixed(wm.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 30f), new Vector2(250f, 250f));

        glow = BuildBadge(card, new Vector2(36f, -34f), 124f, acc, accHi, icon, 0.26f);

        RectTransform cat = AccentPill(card, "Category", category, acc, accHi, 40f, FsMicro);
        Fixed(cat, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(186f, -40f), cat.sizeDelta);

        TextMeshProUGUI t = Txt(card, title, FsTitle, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        t.characterSpacing = 1f;
        TopStrip(t.rectTransform, 186f, 30f, 92f, 58f);

        TextMeshProUGUI s = Txt(card, summary, FsBody, WithA(ColMuted, 0.95f), TextAlignmentOptions.TopLeft, FontStyles.Normal, false, false);
        s.lineSpacing = 6f;
        TopStrip(s.rectTransform, 38f, 38f, 180f, 76f);

        RectTransform row = NewRect("Tags", card);
        BottomStrip(row, 36f, 36f, 30f + CtaHeight + 22f, 44f);
        float x = 0f;
        for (int i = 0; i < tags.Length; i++)
        {
            RectTransform tp = MicroPill(row, "Tag", tags[i], new Color(1f, 1f, 1f, 0.045f), new Color(1f, 1f, 1f, 0.12f),
                                         accHi, WithA(ColText, 0.86f), 44f, FsNano);
            Fixed(tp, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), tp.sizeDelta);
            x += tp.sizeDelta.x + 12f;
        }

        Button btn = PrimaryButton(card, "CTA_" + name, cta, acc, accHi, onClick, FsButton);
        BottomStrip((RectTransform)btn.transform, 30f, 30f, 30f, CtaHeight);
        return cg;
    }

    // Glowing tinted squircle badge with a procedural SDF emblem. Returns the halo image.
    Image BuildBadge(Transform parent, Vector2 topLeft, float size, Color acc, Color accHi, Sprite icon, float glowAlpha)
    {
        Vector2 center = new Vector2(topLeft.x + size * 0.5f, topLeft.y - size * 0.5f);
        Vector2 anchor = new Vector2(0f, 1f);
        Vector2 mid = new Vector2(0.5f, 0.5f);

        Image glow = NewImage("BadgeGlow", parent, glowSprite, WithA(acc, glowAlpha));
        Fixed(glow.rectTransform, anchor, mid, center, Vector2.one * size * 1.6f);
        Image fill = NewImage("Badge", parent, squircleSprite, WithA(acc, 0.16f));
        Fixed(fill.rectTransform, anchor, mid, center, Vector2.one * size);
        Image rim = NewImage("BadgeRim", parent, squircleRimSprite, WithA(accHi, 0.70f));
        Fixed(rim.rectTransform, anchor, mid, center, Vector2.one * size);
        Image ic = NewImage("BadgeIcon", parent, icon, accHi);
        ic.preserveAspect = true;
        Fixed(ic.rectTransform, anchor, mid, center, Vector2.one * size * 0.66f);
        return glow;
    }

    // -----------------------------------------------------------------
    //  FLOATING TELEMETRY DOCK
    // -----------------------------------------------------------------
    void BuildDock(Transform parent)
    {
        Glass g = MakeGlass("TelemetryDock", parent, 50, WithA(ColGlass, 0.88f), ColRim, 0.30f, 2, true, false);
        BottomStrip(g.rt, Margin, Margin, DockBottom, DockHeight);
        introGroups.Add(g.rt.gameObject.AddComponent<CanvasGroup>());

        BuildDockCell(g.rt, 0, "6", "AR MODULES", ColAmberHi, null);
        BuildDockCell(g.rt, 1, "5", "VR SCENARIOS", ColCyanHi, null);
        BuildDockCell(g.rt, 2, "DGMS", "COMPLIANT", ColEmeraldHi, iconCheck);
        BuildDockCell(g.rt, 3, AppVersionLabel, "BUILD", ColText, null);
    }

    void BuildDockCell(RectTransform dock, int index, string value, string label, Color accent, Sprite icon)
    {
        RectTransform cell = NewRect("Cell_" + index, dock);
        cell.anchorMin = new Vector2(index * 0.25f, 0f);
        cell.anchorMax = new Vector2((index + 1) * 0.25f, 1f);
        cell.offsetMin = Vector2.zero;
        cell.offsetMax = Vector2.zero;

        if (index > 0)
        {
            Image div = Plain("Divider", cell, new Color(1f, 1f, 1f, 0.10f));
            Fixed(div.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 44f));
        }

        TextMeshProUGUI v = Txt(cell, value, FsH2, accent, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        v.characterSpacing = 1f;
        TopStrip(v.rectTransform, 8f, 8f, 16f, 36f);

        if (icon != null)
        {
            float half = v.GetPreferredValues(value).x * 0.5f;
            Image ic = NewImage("Icon", cell, icon, accent);
            ic.preserveAspect = true;
            Fixed(ic.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(-half - 8f, -34f), new Vector2(22f, 22f));
        }

        TextMeshProUGUI l = Txt(cell, label, FsNano - 1f, ColMuted, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        l.characterSpacing = 2f;
        TopStrip(l.rectTransform, 6f, 6f, 56f, 24f);
    }

    // =================================================================
    //  DIALOG SHELL (dim + glass panel + badge header)
    // =================================================================
    ModalState NewModal(string name, Transform parent, float halfHeight, UnityEngine.Events.UnityAction onDimTap,
                        Color acc, Color accHi, Sprite icon, string eyebrow, string title, string subtitle)
    {
        RectTransform root = NewRect(name, parent);
        Fill(root, 0, 0, 0, 0);
        ModalState m = new ModalState { root = root.gameObject };
        m.group = root.gameObject.AddComponent<CanvasGroup>();

        // Dim layer, tap to close.
        Image dim = Plain("Dim", root, new Color(0.012f, 0.020f, 0.031f, 0.84f));
        Fill(dim.rectTransform, 0, 0, 0, 0);
        dim.raycastTarget = true;
        Button dimBtn = dim.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.targetGraphic = dim;
        Navigation nav = dimBtn.navigation;
        nav.mode = Navigation.Mode.None;
        dimBtn.navigation = nav;
        if (onDimTap != null) dimBtn.onClick.AddListener(onDimTap);

        Glass g = MakeGlass("Panel", root, 44, ColGlassDeep, ColRim, 0.34f, 2, true, true);
        RectTransform panel = g.rt;
        panel.anchorMin = new Vector2(0f, 0.5f);
        panel.anchorMax = new Vector2(1f, 0.5f);
        panel.offsetMin = new Vector2(30f, -halfHeight);
        panel.offsetMax = new Vector2(-30f, halfHeight);
        m.panel = panel;

        Image hair = Plain("AccentHairline", panel, Color.white);
        Fixed(hair.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -1f), new Vector2(260f, 2f));
        SetGradient(hair, WithA(accHi, 0.95f), WithA(accHi, 0f), Vector2.right);

        BuildBadge(panel, new Vector2(36f, -36f), 92f, acc, accHi, icon, 0.24f);

        RectTransform eb = AccentPill(panel, "Eyebrow", eyebrow, acc, accHi, 36f, FsNano);
        Fixed(eb, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(148f, -38f), eb.sizeDelta);

        TextMeshProUGUI tt = Txt(panel, title, FsH1, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        tt.characterSpacing = 2f;
        TopStrip(tt.rectTransform, 148f, 36f, 80f, 50f);

        TextMeshProUGUI st = Txt(panel, subtitle, FsLabel, ColMuted, TextAlignmentOptions.TopLeft, FontStyles.Normal, false, false);
        st.lineSpacing = 4f;
        TopStrip(st.rectTransform, 40f, 40f, 146f, 62f);
        return m;
    }

    // Glass option row shared by the scenario picker and the deployment selector.
    RectTransform BuildOptionRow(Transform parent, float top, string code, string title, string desc, Color acc, Color accHi,
                                 Sprite icon, string btnLabel, UnityEngine.Events.UnityAction onClick, out Button btn)
    {
        Glass g = MakeGlass("Option_" + code, parent, 30, ColGlassHi, new Color(1f, 1f, 1f, 0.10f), 0.22f, 0, false, false);
        RectTransform row = g.rt;
        TopStrip(row, 28f, 28f, top, RowHeight);

        Image hair = Plain("AccentHairline", row, Color.white);
        Fixed(hair.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -1f), new Vector2(200f, 2f));
        SetGradient(hair, WithA(accHi, 0.9f), WithA(accHi, 0f), Vector2.right);

        BuildBadge(row, new Vector2(26f, -26f), 92f, acc, accHi, icon, 0.20f);

        RectTransform pill = AccentPill(row, "Code", code, acc, accHi, 36f, FsNano);
        Fixed(pill, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(136f, -30f), pill.sizeDelta);

        TextMeshProUGUI t = Txt(row, title, FsH2, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        t.characterSpacing = 1f;
        TopStrip(t.rectTransform, 136f, 24f, 74f, 48f);

        TextMeshProUGUI d = Txt(row, desc, FsLabel, ColMuted, TextAlignmentOptions.TopLeft, FontStyles.Normal, false, false);
        d.lineSpacing = 4f;
        TopStrip(d.rectTransform, 30f, 30f, 140f, 84f);

        btn = PrimaryButton(row, "Btn_" + code, btnLabel, acc, accHi, onClick, FsButton);
        BottomStrip((RectTransform)btn.transform, 24f, 24f, 24f, TouchMin);
        return row;
    }

    // =================================================================
    //  VR SCENARIO MODAL
    // =================================================================
    void BuildScenarioModal(Transform parent)
    {
        infoModal = NewModal("VRScenarioModal", parent, 578f, CloseModal, ColCyan, ColCyanHi, iconVR,
                             "MODULE 02  -  VR DRILLS", "SELECT VR HAZARD SCENARIO",
                             "Choose a live drill. Every decision is timed and scored on this device.");
        RectTransform panel = infoModal.panel;

        BuildScenarioRow(panel, 226f, "SCENARIO 01", "ROOF FALL, TOXIC GAS & SMOKE MAZE",
            "Roof sounding, tremor and cave-in, methane / CO alarm, self-rescuer donning, then a zero-visibility smoke-maze escape to the shaft cage.",
            ColAmber, ColAmberHi, iconVR, "SELECT DEPLOYMENT", OpenModeModal, out s1Button, out s1Badge, out s1BadgeBg);

        BuildScenarioRow(panel, 226f + RowHeight + 16f, "SCENARIO 02", "CONTROLLED BLASTING & MISFIRE PROTOCOL",
            "Galvanometer continuity check, sentry clearance and siren, key ignition, then the misfire short-circuit and statutory waiting-period protocol.",
            ColCyan, ColCyanHi, iconBlast, "START SCENARIO 02", () => LoadScene(blastingSceneName), out s2Button, out s2Badge, out s2BadgeBg);

        RectTransform actions = NewRect("ScenarioActions", panel);
        BottomStrip(actions, 36f, 36f, 32f, TouchMin);
        HorizontalLayoutGroup hlg = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 18f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        GhostButton(actions, "BtnCloseModal", "CANCEL", ColMuted, CloseModal, FsButton);
        GhostButton(actions, "BtnMoreDrills", "MORE DRILLS", ColCyanHi, OpenMoreModal, FsButton);

        infoModal.root.SetActive(false);
    }

    // =================================================================
    //  MORE DRILLS MODAL (Scenarios 03 to 05, all in the ScenarioMode scene)
    // =================================================================
    void BuildMoreModal(Transform parent)
    {
        moreModal = NewModal("VRMoreDrillsModal", parent, 772f, CloseMoreModal, ColCyan, ColCyanHi, iconVR,
                             "MODULE 02  -  VR DRILLS", "MORE VR DRILLS",
                             "Step-by-step decision drills. Every answer is scored and recorded.");

        BuildMoreRow(0, "SCENARIO 03", "VENTILATION FAILURE & FAN STOPPAGE",
            "Notice falling airflow, assess the gas readings, raise the alarm and withdraw, then restore ventilation through an authorised person.",
            ColAmber, ColAmberHi, iconVR, VentilationFailureManager.ScenarioId, VentilationFailureManager.SessionCode);
        BuildMoreRow(1, "SCENARIO 04", "ELECTRICAL FAULT & TRAPPED CABLE",
            "Notice the signs of a cable fault, isolate the supply, secure the area, then leave the repair to an authorised electrician.",
            ColCyan, ColCyanHi, iconGear, ElectricalFaultManager.ScenarioId, ElectricalFaultManager.SessionCode);
        BuildMoreRow(2, "SCENARIO 05", "UNDERGROUND MINE RESCUE TEAM",
            "Check equipment before entry, approach safely, assess the casualty, then evacuate while keeping communication with control.",
            ColEmerald, ColEmeraldHi, iconMarker, RescueTeamManager.ScenarioId, RescueTeamManager.SessionCode);

        Button back = GhostButton(moreModal.panel, "BtnCloseMoreModal", "BACK", ColMuted, CloseMoreModal, FsButton);
        BottomStrip((RectTransform)back.transform, 36f, 36f, 32f, TouchMin);

        moreModal.root.SetActive(false);
    }

    void BuildMoreRow(int index, string code, string title, string desc, Color acc, Color accHi, Sprite icon,
                      string scenarioId, string sessionCode)
    {
        BuildScenarioRow(moreModal.panel, 226f + index * (RowHeight + 16f), code, title, desc, acc, accHi, icon,
                         "START " + code, () => LaunchScenario(scenarioId, sessionCode),
                         out moreButtons[index], out moreBadges[index], out moreBadgeBgs[index]);
    }

    void BuildScenarioRow(Transform parent, float top, string code, string title, string desc, Color acc, Color accHi, Sprite icon,
                          string btnLabel, UnityEngine.Events.UnityAction onClick,
                          out Button btn, out TextMeshProUGUI badge, out Image badgeBg)
    {
        RectTransform row = BuildOptionRow(parent, top, code, title, desc, acc, accHi, icon, btnLabel, onClick, out btn);

        Glass st = MakeGlass("Availability", row, 18, WithA(ColEmerald, 0.14f), new Color(1f, 1f, 1f, 0.10f), 0f, 0, false, false);
        Fixed(st.rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -30f), new Vector2(196f, 36f));
        badgeBg = st.fill;
        badge = Txt(st.rt, "AVAILABLE", FsNano, ColEmeraldHi, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        badge.characterSpacing = 2f;
        Fill(badge.rectTransform, 10f, 0f, 10f, 0f);
    }

    // =================================================================
    //  DEPLOYMENT MODE MODAL (Scenario 01: standard vs AR floor marker)
    // =================================================================
    void BuildModeModal(Transform parent)
    {
        modeModal = NewModal("VRModeModal", parent, 578f, CloseModeModal, ColAmber, ColAmberHi, iconMarker,
                             "SCENARIO 01  -  DEPLOYMENT", "CHOOSE DEPLOYMENT MODE",
                             "Spawn the mine in front of you, or anchor it to a printed floor marker and walk the tunnel for real.");
        RectTransform panel = modeModal.panel;

        // Classic: no camera permission, mine spawns in front of the player.
        lastUsedStandard = BuildModeRow(panel, 226f, "MODE A", "STANDARD JOYSTICK / GYRO",
            "Classic mode. The mine loads in front of you. Use the on-screen joystick or the gyroscope to look and move. No camera access needed.",
            ColCyan, ColCyanHi, iconJoystick, "START STANDARD", StartWithoutMarker);

        // AR: point the phone camera at the printed marker; the trainee physically walks the tunnel.
        lastUsedMarker = BuildModeRow(panel, 226f + RowHeight + 16f, "MODE B", "AR FLOOR MARKER WALK-THROUGH",
            "Point the camera at the printed MineAnchorMarker on the floor. The mine is anchored to it - walk around to explore the tunnel in your room.",
            ColAmber, ColAmberHi, iconMarker, "START WITH MARKER", StartWithMarker);

        Button back = GhostButton(panel, "BtnCloseModeModal", "BACK", ColMuted, CloseModeModal, FsButton);
        BottomStrip((RectTransform)back.transform, 36f, 36f, 32f, TouchMin);

        modeModal.root.SetActive(false);
    }

    GameObject BuildModeRow(Transform parent, float top, string code, string title, string desc, Color acc, Color accHi,
                            Sprite icon, string btnLabel, UnityEngine.Events.UnityAction onClick)
    {
        RectTransform row = BuildOptionRow(parent, top, code, title, desc, acc, accHi, icon, btnLabel, onClick, out _);
        RectTransform last = AccentPill(row, "LastUsed", "LAST USED", ColEmerald, ColEmeraldHi, 36f, FsNano);
        Fixed(last, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -30f), last.sizeDelta);
        last.gameObject.SetActive(false);
        return last.gameObject;
    }

    // =================================================================
    //  SERVER CONFIG MODAL (backend API URL, stored on the device)
    // =================================================================
    void BuildConfigModal(Transform parent)
    {
        configModal = NewModal("ServerConfigModal", parent, 450f, CloseConfigModal, ColCyan, ColCyanHi, iconGear,
                               "BACKEND LINK", "SERVER CONFIG",
                               "Backend API used by BackendSync to upload drill results to the Trainer Dashboard. Stored on this device - no rebuild needed.");
        RectTransform panel = configModal.panel;

        TextMeshProUGUI station = Txt(panel, "STATION  //  " + stationName, FsNano, ColFaint,
                                      TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, true);
        station.characterSpacing = 3f;
        TopStrip(station.rectTransform, 40f, 40f, 214f, 24f);

        TextMeshProUGUI lbl = Txt(panel, "BACKEND API URL", FsNano, ColCyanHi,
                                  TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        lbl.characterSpacing = 3f;
        TopStrip(lbl.rectTransform, 40f, 40f, 248f, 24f);

        urlField = MakeInputField(panel, "BackendUrlField", GetBackendUrl(), defaultBackendUrl, FsBody, 28,
                                  new Vector4(30f, 8f, 30f, 8f), out urlRim);
        TopStrip((RectTransform)urlField.transform, 36f, 36f, 280f, TouchMin);
        urlField.characterLimit = 200;
        urlField.contentType = TMP_InputField.ContentType.Custom;
        urlField.lineType = TMP_InputField.LineType.SingleLine;
        urlField.inputType = TMP_InputField.InputType.Standard;
        urlField.keyboardType = TouchScreenKeyboardType.URL;
        urlField.characterValidation = TMP_InputField.CharacterValidation.None;
        urlField.onValidateInput = (text, index, c) => char.IsWhiteSpace(c) ? '\0' : c;
        urlField.onSelect.AddListener(_ => SetUrlFocus(true));
        urlField.onDeselect.AddListener(_ => SetUrlFocus(false));

        urlStatus = Txt(panel, "", FsLabel, ColMuted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true, false);
        TopStrip(urlStatus.rectTransform, 40f, 40f, 404f, 56f);

        RectTransform row = NewRect("ConfigActions", panel);
        TopStrip(row, 36f, 36f, 470f, TouchMin);
        HorizontalLayoutGroup hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 18f;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        PrimaryButton(row, "BtnSaveUrl", "SAVE", ColEmerald, ColEmeraldHi, SaveBackendUrl, FsButton);
        GhostButton(row, "BtnResetUrl", "RESET DEFAULT", ColText, ResetBackendUrl, FsButton);

        Button dashboard = GhostButton(panel, "BtnOpenDashboard", "OPEN DASHBOARD", ColCyanHi,
                                       () => Application.OpenURL(BackendSync.ProductionBackendUrl + "/"), FsButton);
        TopStrip((RectTransform)dashboard.transform, 36f, 36f, 600f, TouchMin);

        Button close = GhostButton(panel, "BtnCloseConfig", "CLOSE", ColMuted, CloseConfigModal, FsButton);
        BottomStrip((RectTransform)close.transform, 36f, 36f, 32f, TouchMin);

        configModal.root.SetActive(false);
    }

    void SetUrlFocus(bool on)
    {
        if (urlRim != null) urlRim.color = on ? WithA(ColCyanHi, 0.95f) : ColRimInput;
    }

    void RefreshConfigModal()
    {
        if (urlField != null) urlField.SetTextWithoutNotify(GetBackendUrl());
        SetUrlStatus("Saved: " + GetBackendUrl(), ColMuted);
    }

    void SetUrlStatus(string msg, Color c)
    {
        if (urlStatus == null) return;
        urlStatus.text = msg;
        urlStatus.color = c;
    }

    void SaveBackendUrl()
    {
        if (urlField == null) return;
        string url = NormalizeUrl(urlField.text);
        if (url == null)
        {
            SetUrlStatus("Invalid URL. Use http://host:port or https://host (for example " + defaultBackendUrl + ").", ColCrimson);
            ShowToast("INVALID SERVER URL", 2f, ColCrimson);
            return;
        }
        PlayerPrefs.SetString(BackendUrlPrefKey, url);
        PlayerPrefs.Save();
        urlField.SetTextWithoutNotify(url);
        PushBackendString(new[] { "backendUrl", "BackendUrl", "serverUrl", "ServerUrl", "baseUrl", "BaseUrl", "apiUrl", "ApiUrl" }, url);
        BackendSync.EnsureInstance().TriggerManualSync();
        SetUrlStatus("Saved: " + url, ColEmeraldHi);
        ShowToast("SERVER SET: " + HostOf(url), 2.2f, ColEmerald);
    }

    void ResetBackendUrl()
    {
        if (urlField != null) urlField.SetTextWithoutNotify(defaultBackendUrl);
        SaveBackendUrl();
    }

    string GetBackendUrl()
    {
        return BackendSync.GetConfiguredBackendUrl(defaultBackendUrl);
    }

    // Accepts "host:port" (adds http://), trims trailing slashes, rejects anything that is not http(s).
    static string NormalizeUrl(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        string u = raw.Trim();
        if (u.Length == 0) return null;
        if (!u.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase) &&
            !u.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase))
            u = "http://" + u;
        while (u.EndsWith("/")) u = u.Substring(0, u.Length - 1);
        System.Uri parsed;
        if (!System.Uri.TryCreate(u, System.UriKind.Absolute, out parsed)) return null;
        if (parsed.Scheme != "http" && parsed.Scheme != "https") return null;
        if (string.IsNullOrEmpty(parsed.Host)) return null;
        return u;
    }

    static string HostOf(string url)
    {
        System.Uri parsed;
        if (!string.IsNullOrEmpty(url) && System.Uri.TryCreate(url, System.UriKind.Absolute, out parsed))
            return parsed.IsDefaultPort ? parsed.Host : parsed.Host + ":" + parsed.Port;
        return url;
    }

    // =================================================================
    //  TRAINEE ID
    // =================================================================
    static char ValidateIdChar(string text, int index, char c)
    {
        c = char.ToUpperInvariant(c);
        return (char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.') && c < 128 ? c : '\0';
    }

    static string SanitizeId(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (char ch in raw.Trim())
        {
            char c = ValidateIdChar(null, 0, ch);
            if (c != '\0') sb.Append(c);
            if (sb.Length >= 16) break;
        }
        return sb.ToString();
    }

    // BackendSync is optional and may live in another scene (DontDestroyOnLoad). Reflection keeps
    // this menu compiling without it; any matching writable string member receives the value.
    static void PushBackendString(string[] memberNames, string value)
    {
        try
        {
            System.Type t = System.Type.GetType("BackendSync");
            if (t == null) return;
            const System.Reflection.BindingFlags sf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            const System.Reflection.BindingFlags inf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object inst = null;
            System.Reflection.PropertyInfo ip = t.GetProperty("Instance", sf);
            if (ip != null) inst = ip.GetValue(null, null);
            else
            {
                System.Reflection.FieldInfo ifi = t.GetField("Instance", sf);
                if (ifi != null) inst = ifi.GetValue(null);
            }
            if (inst == null) return;
            foreach (string n in memberNames)
            {
                System.Reflection.FieldInfo fi = t.GetField(n, inf);
                if (fi != null && fi.FieldType == typeof(string) && !fi.IsInitOnly) { fi.SetValue(inst, value); continue; }
                System.Reflection.PropertyInfo pi = t.GetProperty(n, inf);
                if (pi != null && pi.PropertyType == typeof(string) && pi.CanWrite) pi.SetValue(inst, value, null);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[MainMenu] BackendSync update skipped: " + e.Message);
        }
    }

    // Re-evaluate which scenes can actually be loaded each time the modal opens.
    void RefreshScenarioButtons()
    {
        bool vrOk = SceneAvailable(vrSceneName);
        bool blastOk = SceneAvailable(blastingSceneName);

        SetButton(s1Button, vrOk ? "SELECT DEPLOYMENT" : "SCENE NOT IN BUILD", vrOk);
        SetAvailability(s1Badge, s1BadgeBg, vrOk);

        SetButton(s2Button, blastOk ? "START SCENARIO 02" : "SCENE NOT IN BUILD", blastOk);
        SetAvailability(s2Badge, s2BadgeBg, blastOk);

        bool moreOk = SceneAvailable(ScenarioLaunchRequest.SceneName);
        for (int i = 0; i < moreButtons.Length; i++)
        {
            SetButton(moreButtons[i], moreOk ? "START SCENARIO 0" + (i + 3) : "SCENE NOT IN BUILD", moreOk);
            SetAvailability(moreBadges[i], moreBadgeBgs[i], moreOk);
        }
    }

    static void SetAvailability(TextMeshProUGUI badge, Image bg, bool ok)
    {
        if (badge != null)
        {
            badge.text = ok ? "AVAILABLE" : "UNAVAILABLE";
            badge.color = ok ? ColEmeraldHi : ColCrimson;
        }
        if (bg != null) bg.color = WithA(ok ? ColEmerald : ColCrimson, 0.14f);
    }

    void SetButton(Button b, string label, bool enabled)
    {
        if (b == null) return;
        b.interactable = enabled;
        TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>();
        if (t != null) t.text = label;
    }

    // =================================================================
    //  TOAST + FADE OVERLAY
    // =================================================================
    void BuildToast(Transform parent)
    {
        Glass g = MakeGlass("Toast", parent, 46, WithA(ColGlassDeep, 0.96f), new Color(1f, 1f, 1f, 0.16f), 0.30f, 1, false, false);
        BottomStrip(g.rt, 70f, 70f, 260f, 92f);
        toastGroup = g.rt.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;

        toastHalo = NewImage("ToastHalo", g.rt, glowSprite, WithA(ColAmber, 0.30f));
        Fixed(toastHalo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(64f, 64f));
        toastEdge = NewImage("ToastDot", g.rt, circleSprite, ColAmber);
        Fixed(toastEdge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(16f, 16f));

        toastText = Txt(g.rt, "", FsLabel + 1f, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true, false);
        Fill(toastText.rectTransform, 76f, 6f, 30f, 6f);
    }

    void BuildFadeOverlay(Transform parent)
    {
        Image fade = Plain("FadeOverlay", parent, ColObsidian);
        Fill(fade.rectTransform, 0, 0, 0, 0);
        fade.raycastTarget = true;
        fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 1f;
        fadeGroup.blocksRaycasts = true;

        fadeLabel = Txt(fade.transform, "", FsH2, ColText, TextAlignmentOptions.Center, FontStyles.Bold, false, true);
        fadeLabel.characterSpacing = 6f;
        Fixed(fadeLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(800f, 50f));

        RectTransform track = NewRect("LoadTrack", fade.transform);
        Fixed(track, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(420f, 6f));
        Image tr = NewImage("Track", track, FillSprite(3), new Color(1f, 1f, 1f, 0.10f));
        tr.type = Image.Type.Sliced;
        Fill(tr.rectTransform, 0, 0, 0, 0);
        Image bar = NewImage("Bar", track, FillSprite(3), Color.white);
        bar.type = Image.Type.Sliced;
        SetGradient(bar, ColAmber, ColCyanHi, Vector2.right);
        loadBar = bar.rectTransform;
        loadBar.anchorMin = Vector2.zero;
        loadBar.anchorMax = new Vector2(0f, 1f);
        loadBar.offsetMin = Vector2.zero;
        loadBar.offsetMax = Vector2.zero;
        loadTrack = track.gameObject;
        loadTrack.SetActive(false);

        // ---- Session splash card: prominently shows the recorded session id for ~3.5 s ----
        Glass sg = MakeGlass("SessionCard", fade.transform, 30, ColGlassDeep, WithA(ColAmber, 0.55f), 0.55f, 2, true, false);
        sessionCard = sg.rt.gameObject;
        Fixed(sg.rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(880f, 460f));

        TextMeshProUGUI sessionTag = Txt(sessionCard.transform, "TRAINING SESSION  //  RECORDING", FsMicro, ColAmberHi,
                                         TextAlignmentOptions.Center, FontStyles.Bold, false, true);
        sessionTag.characterSpacing = 4f;
        Fixed(sessionTag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(800f, 30f));

        sessionCardScenario = Txt(sessionCard.transform, "", 32f, ColText, TextAlignmentOptions.Center,
                                  FontStyles.Bold, true, true);
        Fixed(sessionCardScenario.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(800f, 74f));

        Image sessionRule = NewImage("Rule", sessionCard.transform, FillSprite(3), WithA(ColAmber, 0.40f));
        sessionRule.type = Image.Type.Sliced;
        Fixed(sessionRule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(760f, 3f));

        sessionCardTrainee = Txt(sessionCard.transform, "TRAINEE  -", FsBody, ColMuted, TextAlignmentOptions.Center,
                                 FontStyles.Bold, true, true);
        sessionCardTrainee.characterSpacing = 1.5f;
        Fixed(sessionCardTrainee.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(800f, 36f));

        TextMeshProUGUI sidLabel = Txt(sessionCard.transform, "SESSION ID", FsNano, ColMuted, TextAlignmentOptions.Center,
                                       FontStyles.Bold, false, true);
        sidLabel.characterSpacing = 4f;
        Fixed(sidLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(800f, 24f));

        sessionCardId = Txt(sessionCard.transform, "", 40f, ColCyanHi, TextAlignmentOptions.Center,
                            FontStyles.Bold, true, true);
        sessionCardId.characterSpacing = 2.5f;
        Fixed(sessionCardId.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -264f), new Vector2(820f, 72f));

        sessionCardStatus = Txt(sessionCard.transform, "LIVE TELEMETRY  -  ALL DECISIONS ARE BEING LOGGED",
                                FsMicro, ColEmeraldHi, TextAlignmentOptions.Center, FontStyles.Bold, false, true);
        Fixed(sessionCardStatus.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -346f), new Vector2(820f, 28f));

        sessionCardCountdown = Txt(sessionCard.transform, "", FsLabel, ColText, TextAlignmentOptions.Center,
                                   FontStyles.Bold, false, true);
        Fixed(sessionCardCountdown.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -390f), new Vector2(820f, 34f));

        sessionCard.SetActive(false);
    }

    void ShowSessionCard(string sessionId, string scenarioTitle)
    {
        if (sessionCard == null) return;
        string trainee = PlayerPrefs.GetString(TraineeIdPrefKey, DefaultTraineeId);
        sessionCardScenario.text = string.IsNullOrEmpty(scenarioTitle) ? "TRAINING SESSION" : scenarioTitle;
        sessionCardId.text = string.IsNullOrEmpty(sessionId) ? "LOCAL-SESSION" : sessionId;
        sessionCardTrainee.text = "TRAINEE  " + (string.IsNullOrEmpty(trainee) ? DefaultTraineeId : trainee);
        sessionCardCountdown.text = "TRAINING STARTS IN 4 s";
        sessionCard.SetActive(true);
        if (fadeLabel != null) fadeLabel.gameObject.SetActive(false);
    }

    void HideSessionCard()
    {
        if (sessionCard != null) sessionCard.SetActive(false);
        if (fadeLabel != null) fadeLabel.gameObject.SetActive(true);
    }

    public void ShowToast(string message, float seconds = 2.2f)
    {
        ShowToast(message, seconds, ColAmber);
    }

    void ShowToast(string message, float seconds, Color accent)
    {
        if (toastGroup == null) return;
        if (toastCo != null) StopCoroutine(toastCo);
        if (toastEdge != null) toastEdge.color = accent;
        if (toastHalo != null) toastHalo.color = WithA(accent, 0.30f);
        toastCo = StartCoroutine(ToastRoutine(message, seconds));
    }

    IEnumerator ToastRoutine(string message, float seconds)
    {
        toastText.text = message;
        yield return FadeGroup(toastGroup, 1f, 0.15f);
        float t = 0f;
        while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        yield return FadeGroup(toastGroup, 0f, 0.3f);
        toastCo = null;
    }

    // =================================================================
    //  FLOW
    // =================================================================
    IEnumerator IntroRoutine()
    {
        yield return null; // let layout settle one frame
        StartCoroutine(FadeGroup(fadeGroup, 0f, 0.5f));
        fadeGroup.blocksRaycasts = false;
        for (int i = 0; i < introGroups.Count; i++)
            StartCoroutine(PopIn(introGroups[i], 0.10f + i * 0.08f));
    }

    public void OnStartARMode()
    {
        LoadScene(arSceneName);
    }

    public void OnVRModeClicked()
    {
        if (BackendSync.EnsureInstance().HasTraining) OpenModal();
    }

    // Closes ALL VR dialogs. Each has its own coroutine, so no close cancels another.
    public void OnCloseVRPopup()
    {
        CloseModeModal();
        CloseMoreModal();
        CloseModal();
    }

    void OpenModal()
    {
        if (infoModal == null || loading) return;
        RefreshScenarioButtons();
        OpenModalState(infoModal);
    }

    void CloseModal()
    {
        CloseModalState(infoModal);
    }

    void OpenMoreModal()
    {
        if (moreModal == null || loading) return;
        OpenModalState(moreModal);
    }

    void CloseMoreModal()
    {
        CloseModalState(moreModal);
    }

    void OpenModeModal()
    {
        if (modeModal == null || loading) return;
        int last = PlayerPrefs.GetInt(UseMarkerPrefKey, -1);
        if (lastUsedStandard != null) lastUsedStandard.SetActive(last == 0);
        if (lastUsedMarker != null) lastUsedMarker.SetActive(last == 1);
        OpenModalState(modeModal);
    }

    void CloseModeModal()
    {
        CloseModalState(modeModal);
    }

    void OpenConfigModal()
    {
        if (configModal == null || loading) return;
        RefreshConfigModal();
        OpenModalState(configModal);
    }

    void CloseConfigModal()
    {
        if (urlField != null && urlField.isFocused) urlField.DeactivateInputField();
        CloseModalState(configModal);
    }

    void StartWithoutMarker()
    {
        PlayerPrefs.SetInt(UseMarkerPrefKey, 0);
        PlayerPrefs.Save();
        LoadScene(vrSceneName);
    }

    void StartWithMarker()
    {
        PlayerPrefs.SetInt(UseMarkerPrefKey, 1);
        PlayerPrefs.Save();
        LoadScene(vrSceneName);
    }

    // ---- deterministic modal state machine ----
    void OpenModalState(ModalState m)
    {
        if (m == null || m.root == null) return;
        if (m.isOpen && m.root.activeSelf && m.co == null) return;   // already fully open
        if (m.co != null) { StopCoroutine(m.co); m.co = null; }
        if (!m.root.activeSelf) m.group.alpha = 0f;
        m.isOpen = true;
        m.root.SetActive(true);
        m.group.blocksRaycasts = true;
        m.group.interactable = true;
        m.co = StartCoroutine(ModalAnim(m, true));
    }

    void CloseModalState(ModalState m)
    {
        if (m == null || m.root == null) return;
        if (!m.isOpen) return;                                       // closed or already closing
        m.isOpen = false;
        if (m.co != null) { StopCoroutine(m.co); m.co = null; }
        if (!m.root.activeSelf) return;
        // Stop taps immediately; the fade-out is purely visual.
        m.group.interactable = false;
        m.group.blocksRaycasts = false;
        m.co = StartCoroutine(ModalAnim(m, false));
    }

    // Open: fade in + scale spring with a soft overshoot. Close: quick ease-in.
    IEnumerator ModalAnim(ModalState m, bool open)
    {
        float dur = open ? 0.34f : 0.16f;
        float fromA = m.group.alpha;
        float toA = open ? 1f : 0f;
        float fromS = open && fromA < 0.02f ? 0.90f : m.panel.localScale.x;
        float toS = open ? 1f : 0.94f;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / dur);
            float s;
            if (open)
            {
                m.group.alpha = Mathf.Lerp(fromA, toA, EaseOutCubic(Mathf.Clamp01(k * 1.8f)));
                s = Mathf.LerpUnclamped(fromS, toS, EaseOutBack(k));
            }
            else
            {
                float e = k * k;
                m.group.alpha = Mathf.Lerp(fromA, toA, e);
                s = Mathf.Lerp(fromS, toS, e);
            }
            m.panel.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        m.group.alpha = toA;
        m.panel.localScale = Vector3.one;
        if (!open) m.root.SetActive(false);
        m.co = null;
    }

    static float EaseOutCubic(float k)
    {
        float x = 1f - k;
        return 1f - x * x * x;
    }

    static float EaseOutBack(float k)
    {
        const float c1 = 1.25f;
        const float c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    bool SceneAvailable(string sceneName)
    {
        return !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
    }

    void LoadScene(string sceneName)
    {
        if (loading || !BackendSync.EnsureInstance().HasTraining || BackendSync.Instance.NeedsTrainingResume) return;
        if (!SceneAvailable(sceneName))
        {
            Debug.LogError("[MainMenu] Scene '" + sceneName + "' is not in Build Profiles.");
            ShowToast("Scene '" + sceneName + "' is not in Build Profiles.", 3f, ColCrimson);
            return;
        }
        // Start the recorded session before the scene loads. The id is generated locally so
        // this works even when the trainer backend is unreachable.
        BackendSync sync = BackendSync.EnsureInstance();
        string scenario = ScenarioForScene(sceneName);
        string mode = sceneName == arSceneName ? "AR" : "VR";
        string title = BackendSync.DefaultScenarioTitle(scenario);
        string controlMode = sceneName == vrSceneName
            ? (PlayerPrefs.GetInt(UseMarkerPrefKey, 0) == 1 ? "AR_MARKER" : "STANDARD")
            : string.Empty;
        sync.BeginSession(scenario, mode, title, controlMode, true);

        StartCoroutine(LoadRoutine(sceneName, sync.TrainingId, title));
    }

    // Scenarios 03 to 05 share one scene, so LoadScene (one scene = one scenario) cannot start them.
    // The session code and title must match the scenario manager's, or BackendSync opens a second session.
    void LaunchScenario(string scenarioId, string sessionCode)
    {
        if (loading || !BackendSync.EnsureInstance().HasTraining || BackendSync.Instance.NeedsTrainingResume) return;
        if (!SceneAvailable(ScenarioLaunchRequest.SceneName))
        {
            ShowToast("Scene '" + ScenarioLaunchRequest.SceneName + "' is not in Build Profiles.", 3f, ColCrimson);
            return;
        }
        ScenarioDefinitionLoader.LoadResult result = ScenarioDefinitionLoader.Load(scenarioId);
        if (!result.Success)
        {
            Debug.LogError("[MainMenu] Scenario '" + scenarioId + "' is invalid: " + string.Join(" | ", result.errors.ToArray()));
            ShowToast("This drill could not be loaded.", 3f, ColCrimson);
            return;
        }

        ScenarioLaunchRequest.Set(scenarioId);
        BackendSync sync = BackendSync.Instance;
        sync.BeginSession(sessionCode, "VR", result.definition.title, string.Empty, true);
        StartCoroutine(LoadRoutine(ScenarioLaunchRequest.SceneName, sync.TrainingId, result.definition.title));
    }

    string ScenarioForScene(string sceneName)
    {
        if (sceneName == arSceneName) return "AR_PPE_INSPECTION";
        if (sceneName == blastingSceneName) return "S02_BLASTING";
        if (sceneName == vrSceneName) return "S01_ROOF_GAS_SMOKE";
        return "UNKNOWN";
    }

    IEnumerator LoadRoutine(string sceneName, string sessionId, string scenarioTitle)
    {
        loading = true;
        fadeGroup.blocksRaycasts = true;
        fadeLabel.text = "";
        loadBar.anchorMax = new Vector2(0f, 1f);
        loadTrack.SetActive(true);
        yield return FadeGroup(fadeGroup, 1f, 0.25f);

        ShowSessionCard(sessionId, scenarioTitle);

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            loading = false;
            HideSessionCard();
            fadeLabel.text = "";
            loadTrack.SetActive(false);
            yield return FadeGroup(fadeGroup, 0f, 0.2f);
            fadeGroup.blocksRaycasts = false;
            ShowToast("Could not load '" + sceneName + "'.", 3f, ColCrimson);
            yield break;
        }

        // Hold the scene until the session id has been on screen for 3.5 seconds. This also
        // guarantees the trainee cannot miss the id while the scene is still streaming in.
        op.allowSceneActivation = false;
        const float splashSeconds = 3.5f;
        float splashElapsed = 0f;

        while (splashElapsed < splashSeconds || op.progress < 0.9f)
        {
            splashElapsed += Time.unscaledDeltaTime;
            float remaining = Mathf.Max(0f, splashSeconds - splashElapsed);
            if (sessionCardCountdown != null)
                sessionCardCountdown.text = remaining > 0.05f
                    ? "TRAINING STARTS IN " + Mathf.CeilToInt(remaining) + " s"
                    : "INITIALISING TRAINING ENVIRONMENT...";
            loadBar.anchorMax = new Vector2(Mathf.Clamp01(op.progress / 0.9f), 1f);
            yield return null;
        }

        HideSessionCard();
        fadeLabel.gameObject.SetActive(true);
        fadeLabel.text = "LOADING";
        op.allowSceneActivation = true;
        while (!op.isDone)
        {
            loadBar.anchorMax = new Vector2(Mathf.Clamp01(op.progress / 0.9f), 1f);
            yield return null;
        }
    }

    // =================================================================
    //  INPUT
    // =================================================================
    bool BackPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    void HandleBackKey()
    {
        if (!BackPressed() || loading) return;

        // Top-most dialog first: server config, deployment mode, more drills, scenario picker.
        if (configModal != null && configModal.isOpen) { CloseConfigModal(); return; }
        if (modeModal != null && modeModal.isOpen) { CloseModeModal(); return; }
        if (moreModal != null && moreModal.isOpen) { CloseMoreModal(); return; }
        if (infoModal != null && infoModal.isOpen) { CloseModal(); return; }
        if (finishTrainingModal.isOpen) { CloseModalState(finishTrainingModal); return; }
        if (addTraineeModal.isOpen) { BackToRoster(); return; }
        if (traineeModal.isOpen) { CloseModalState(traineeModal); return; }
        if (resumeTrainingModal.isOpen) return;

        if (Time.unscaledTime - lastBackTime < 2f)
        {
            Application.Quit();
            return;
        }
        lastBackTime = Time.unscaledTime;
        ShowToast("Press back again to exit");
    }

    // =================================================================
    //  PRESS FEEDBACK (0.96x on pointer down, spring back on release)
    // =================================================================
    void AttachPressFx(Selectable sel)
    {
        PressFx fx = new PressFx { rt = (RectTransform)sel.transform, sel = sel };
        pressFx.Add(fx);
        EventTrigger et = sel.gameObject.AddComponent<EventTrigger>();
        AddTrigger(et, EventTriggerType.PointerDown, _ => { if (fx.sel != null && fx.sel.IsInteractable()) fx.down = true; });
        AddTrigger(et, EventTriggerType.PointerUp, _ => fx.down = false);
        AddTrigger(et, EventTriggerType.PointerExit, _ => fx.down = false);
    }

    static void AddTrigger(EventTrigger et, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> cb)
    {
        EventTrigger.Entry e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(cb);
        et.triggers.Add(e);
    }

    void UpdatePressFx(float dt)
    {
        dt = Mathf.Min(dt, 0.05f);
        for (int i = pressFx.Count - 1; i >= 0; i--)
        {
            PressFx fx = pressFx[i];
            if (fx.rt == null) { pressFx.RemoveAt(i); continue; }
            if (!fx.rt.gameObject.activeInHierarchy)
            {
                if (fx.k != 1f || fx.down) { fx.down = false; fx.k = 1f; fx.v = 0f; fx.rt.localScale = Vector3.one; }
                continue;
            }
            if (!fx.down && fx.k == 1f && fx.v == 0f) continue;   // at rest: no transform writes
            float target = fx.down ? 0.96f : 1f;
            // Under-damped spring: crisp press, soft overshoot on release.
            fx.v += (target - fx.k) * 340f * dt;
            fx.v *= Mathf.Exp(-20f * dt);
            fx.k += fx.v * dt;
            if (!fx.down && Mathf.Abs(fx.k - 1f) < 0.0005f && Mathf.Abs(fx.v) < 0.001f) { fx.k = 1f; fx.v = 0f; }
            fx.rt.localScale = new Vector3(fx.k, fx.k, 1f);
        }
    }

    // =================================================================
    //  LAYOUT HELPERS
    // =================================================================
    void ApplySafeArea()
    {
        lastSafe = Screen.safeArea;
        lastW = Screen.width;
        lastH = Screen.height;
        if (safeRT == null || lastW <= 0 || lastH <= 0) return;

        Vector2 min = lastSafe.position;
        Vector2 max = lastSafe.position + lastSafe.size;
        min.x /= lastW; min.y /= lastH;
        max.x /= lastW; max.y /= lastH;
        safeRT.anchorMin = min;
        safeRT.anchorMax = max;
        safeRT.offsetMin = Vector2.zero;
        safeRT.offsetMax = Vector2.zero;
    }

    // Cover-fit the background photo without stretching it, and keep the
    // dust / contour layers at a constant on-screen texel size.
    void FitBackground()
    {
        if (Screen.height <= 0 || Screen.width <= 0) return;

        contourTile  = new Vector2(Screen.width / 900f, Screen.height / 900f);
        dustFarTile  = new Vector2(Screen.width / 256f, Screen.height / 256f);
        dustNearTile = new Vector2(Screen.width / 512f, Screen.height / 512f);
        ApplyDrift(Time.unscaledTime);

        if (backgroundPhoto == null || backgroundTexture == null) return;
        float screenAspect = Screen.width / (float)Screen.height;
        float texAspect = backgroundTexture.width / (float)backgroundTexture.height;
        Rect uv = new Rect(0f, 0f, 1f, 1f);
        if (screenAspect < texAspect)
        {
            uv.width = screenAspect / texAspect;
            uv.x = (1f - uv.width) * 0.5f;
        }
        else
        {
            uv.height = texAspect / screenAspect;
            uv.y = (1f - uv.height) * 0.5f;
        }
        backgroundPhoto.uvRect = uv;
    }

    // Slow UV drift of the tileable backdrop layers (offsets wrap at 1, seamless).
    void ApplyDrift(float t)
    {
        if (contourLayer != null)
            contourLayer.uvRect = new Rect(Mathf.Repeat(t * 0.0030f, 1f), Mathf.Repeat(t * -0.0018f, 1f), contourTile.x, contourTile.y);
        if (dustFar != null)
            dustFar.uvRect = new Rect(Mathf.Repeat(t * 0.0040f, 1f), Mathf.Repeat(t * 0.0070f, 1f), dustFarTile.x, dustFarTile.y);
        if (dustNear != null)
            dustNear.uvRect = new Rect(Mathf.Repeat(0.37f - t * 0.0055f, 1f), Mathf.Repeat(t * 0.0120f, 1f), dustNearTile.x, dustNearTile.y);
    }

    RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // stretch to parent with inward insets
    static void Fill(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    // full width strip hanging from the top
    static void TopStrip(RectTransform rt, float l, float r, float top, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(l, -top - h);
        rt.offsetMax = new Vector2(-r, -top);
    }

    // full width strip standing on the bottom
    static void BottomStrip(RectTransform rt, float l, float r, float bottom, float h)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.offsetMin = new Vector2(l, bottom);
        rt.offsetMax = new Vector2(-r, bottom + h);
    }

    // fixed size element pinned to an anchor point
    static void Fixed(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static Color WithA(Color c, float a)
    {
        c.a = a;
        return c;
    }

    // =================================================================
    //  WIDGET FACTORIES
    // =================================================================
    Image Plain(string name, Transform parent, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image img = Plain(name, parent, color);
        img.sprite = sprite;
        return img;
    }

    void SetGradient(Graphic g, Color from, Color to, Vector2 dir)
    {
        MenuGradient mg = g.gameObject.AddComponent<MenuGradient>();
        mg.Configure(from, to, dir);
    }

    // Frosted glass surface: soft shadow backplates, rounded fill, optional
    // frost grain, top-edge specular gradient and a 1.5 px rim.
    // shadow: 0 none, 1 contact only, 2 contact + ambient.
    Glass MakeGlass(string name, Transform parent, int radius, Color fill, Color rim, float specAlpha,
                    int shadow, bool grain, bool raycast)
    {
        RectTransform rt = NewRect(name, parent);
        if (shadow > 0) AddShadow(rt, shadow);

        Glass g = new Glass { rt = rt };
        g.fill = NewImage("Fill", rt, FillSprite(radius), fill);
        g.fill.type = Image.Type.Sliced;
        g.fill.raycastTarget = raycast;
        Fill(g.fill.rectTransform, 0, 0, 0, 0);

        if (grain && frostTex != null && metalStrength > 0.001f)
        {
            RectTransform gr = NewRect("FrostGrain", rt);
            float ins = radius * 0.3f;
            Fill(gr, ins, ins, ins, ins);
            RawImage ri = gr.gameObject.AddComponent<RawImage>();
            ri.texture = frostTex;
            ri.uvRect = new Rect(0f, 0f, 7f, 4f);
            ri.color = new Color(1f, 1f, 1f, metalStrength * 0.30f);
            ri.raycastTarget = false;
        }

        if (specAlpha > 0f)
        {
            Image spec = NewImage("Specular", rt, SpecSprite(radius), new Color(1f, 1f, 1f, specAlpha));
            spec.type = Image.Type.Sliced;
            Fill(spec.rectTransform, 0, 0, 0, 0);
        }

        g.rim = NewImage("Rim", rt, RimSprite(radius), rim);
        g.rim.type = Image.Type.Sliced;
        Fill(g.rim.rectTransform, 0, 0, 0, 0);
        return g;
    }

    // Layered soft alpha quads from the SDF shadow sprite.
    void AddShadow(RectTransform rt, int level)
    {
        if (level >= 2)
        {
            Image amb = NewImage("ShadowAmbient", rt, shadowSprite, new Color(0f, 0f, 0f, 0.42f));
            amb.type = Image.Type.Sliced;
            amb.pixelsPerUnitMultiplier = 1.1f;
            ShadowRect(amb.rectTransform, 22f, 18f);
        }
        Image contact = NewImage("ShadowContact", rt, shadowSprite, new Color(0f, 0f, 0f, 0.50f));
        contact.type = Image.Type.Sliced;
        contact.pixelsPerUnitMultiplier = 2f;
        ShadowRect(contact.rectTransform, 10f, 6f);
    }

    // Grow the rect by `spread` on every side and drop it by `drop`.
    static void ShadowRect(RectTransform rt, float spread, float drop)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(-spread, -spread - drop);
        rt.offsetMax = new Vector2(spread, spread - drop);
    }

    // Small glass pill sized to its text. dot.a == 0 means no leading dot.
    RectTransform MicroPill(Transform parent, string name, string text, Color fill, Color rim, Color dot,
                            Color textColor, float height, float fontSize)
    {
        int r = Mathf.RoundToInt(height * 0.5f);
        Glass g = MakeGlass(name, parent, r, fill, rim, 0f, 0, false, false);
        bool hasDot = dot.a > 0.01f;
        float padL = hasDot ? height * 0.5f + 12f : height * 0.5f;
        float padR = height * 0.5f;
        if (hasDot)
        {
            Image d = NewImage("Dot", g.rt, circleSprite, dot);
            Fixed(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(height * 0.5f, 0f), new Vector2(8f, 8f));
        }
        TextMeshProUGUI t = Txt(g.rt, text, fontSize, textColor, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        t.characterSpacing = 3f;
        Fill(t.rectTransform, padL, 0f, padR - 6f, 0f);
        float w = Mathf.Ceil(t.GetPreferredValues(text).x) + padL + padR + 4f;
        g.rt.sizeDelta = new Vector2(w, height);
        return g.rt;
    }

    RectTransform AccentPill(Transform parent, string name, string text, Color acc, Color accHi, float height, float fontSize)
    {
        return MicroPill(parent, name, text, WithA(acc, 0.13f), WithA(acc, 0.45f), accHi, accHi, height, fontSize);
    }

    TextMeshProUGUI Txt(Transform parent, string text, float size, Color color,
                        TextAlignmentOptions align, FontStyles style, bool autoFit, bool noWrap = false)
    {
        RectTransform rt = NewRect("Text", parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.richText = true;
        t.textWrappingMode = noWrap ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        if (autoFit)
        {
            // Tight range: shrink to fit a narrow surface, never to unreadable.
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(13f, size * 0.78f);
        }
        return t;
    }

    // Full-width high-contrast CTA: amber / cyan / emerald gradient, ink label,
    // arrow glyph, moving sheen and the 0.96x press spring.
    Button PrimaryButton(Transform parent, string name, string label, Color from, Color to,
                         UnityEngine.Events.UnityAction onClick, float fontSize)
    {
        Glass g = MakeGlass(name, parent, 28, Color.white, new Color(1f, 1f, 1f, 0.30f), 0.60f, 1, false, true);
        SetGradient(g.fill, from, to, Vector2.right);

        RectTransform sr = NewRect("Sheen", g.rt);
        Fill(sr, 10f, 5f, 10f, 5f);
        RawImage sheen = sr.gameObject.AddComponent<RawImage>();
        sheen.texture = sheenTex;
        sheen.color = new Color(1f, 1f, 1f, 0.38f);
        sheen.uvRect = new Rect(-2f, 0f, 1f, 1f);
        sheen.raycastTarget = false;
        sheens.Add(sheen);

        TextMeshProUGUI t = Txt(g.rt, label, fontSize, ColInk, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        t.characterSpacing = 2f;
        Fill(t.rectTransform, 56f, 6f, 56f, 6f);

        Image arrow = NewImage("Arrow", g.rt, iconArrow, WithA(ColInk, 0.85f));
        arrow.preserveAspect = true;
        Fixed(arrow.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(34f, 34f));

        return FinishButton(g, onClick);
    }

    // Secondary glass button (CANCEL / CLOSE / RESET DEFAULT).
    Button GhostButton(Transform parent, string name, string label, Color labelColor,
                       UnityEngine.Events.UnityAction onClick, float fontSize)
    {
        Glass g = MakeGlass(name, parent, 28, ColGlassHi, new Color(1f, 1f, 1f, 0.16f), 0.26f, 0, false, true);
        TextMeshProUGUI t = Txt(g.rt, label, fontSize, labelColor, TextAlignmentOptions.Center, FontStyles.Bold, true, true);
        t.characterSpacing = 3f;
        Fill(t.rectTransform, 20f, 6f, 20f, 6f);
        return FinishButton(g, onClick);
    }

    Button FinishButton(Glass g, UnityEngine.Events.UnityAction onClick)
    {
        Button btn = g.rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = g.fill;
        btn.transition = Selectable.Transition.ColorTint;

        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.pressedColor = new Color(0.80f, 0.80f, 0.80f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.60f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.07f;
        btn.colors = cb;

        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        if (onClick != null) btn.onClick.AddListener(onClick);

        // Minimum touch target: never shorter than 48 dp, whatever the parent layout does.
        LayoutElement le = g.rt.gameObject.AddComponent<LayoutElement>();
        le.minHeight = TouchMin;

        AttachPressFx(btn);
        return btn;
    }

    // Procedural TMP_InputField (no prefab) on a glass pill.
    // pad = (left, bottom, right, top) insets of the text viewport.
    TMP_InputField MakeInputField(Transform parent, string name, string value, string placeholder, float fontSize,
                                  int radius, Vector4 pad, out Image rim)
    {
        Glass g = MakeGlass(name, parent, radius, new Color(0.024f, 0.035f, 0.055f, 0.78f), ColRimInput, 0.22f, 1, false, true);
        rim = g.rim;

        RectTransform area = NewRect("Text Area", g.rt);
        Fill(area, pad.x, pad.y, pad.z, pad.w);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI ph = Txt(area, placeholder, fontSize, ColFaint, TextAlignmentOptions.MidlineLeft, FontStyles.Italic, false, true);
        Fill(ph.rectTransform, 0, 0, 0, 0);
        ph.overflowMode = TextOverflowModes.Overflow;

        TextMeshProUGUI txt = Txt(area, "", fontSize, ColText, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false, true);
        Fill(txt.rectTransform, 0, 0, 0, 0);
        txt.overflowMode = TextOverflowModes.Overflow;
        txt.richText = false;

        TMP_InputField f = g.rt.gameObject.AddComponent<TMP_InputField>();
        f.targetGraphic = g.fill;
        f.textViewport = area;
        f.textComponent = txt;
        f.placeholder = ph;
        if (txt.font != null) f.fontAsset = txt.font;
        f.pointSize = fontSize;
        f.richText = false;
        f.customCaretColor = true;
        f.caretColor = ColAmberHi;
        f.caretWidth = 3;
        f.selectionColor = WithA(ColAmber, 0.35f);
        Navigation nav = f.navigation;
        nav.mode = Navigation.Mode.None;
        f.navigation = nav;
        ColorBlock cb = f.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        f.colors = cb;
        f.SetTextWithoutNotify(value ?? "");
        return f;
    }

    // =================================================================
    //  ANIMATION
    // =================================================================
    IEnumerator FadeGroup(CanvasGroup g, float to, float dur)
    {
        float from = g.alpha;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, t / dur);
            yield return null;
        }
        g.alpha = to;
    }

    IEnumerator PopIn(CanvasGroup g, float delay)
    {
        g.alpha = 0f;
        g.transform.localScale = Vector3.one * 0.95f;
        for (float w = 0f; w < delay; w += Time.unscaledDeltaTime) yield return null;

        const float dur = 0.42f;
        for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / dur);
            g.alpha = EaseOutCubic(Mathf.Clamp01(k * 1.5f));
            float s = Mathf.LerpUnclamped(0.95f, 1f, EaseOutBack(k));
            g.transform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        g.alpha = 1f;
        g.transform.localScale = Vector3.one;
    }

    // =================================================================
    //  PROCEDURAL ART (no image assets; everything tracked for OnDestroy)
    // =================================================================
    void BuildArt()
    {
        bgTex      = MakeBackdropTexture();
        dustTex    = MakeDustTexture();
        contourTex = showBlueprintGrid ? MakeContourTexture() : null;
        frostTex   = MakeFrostTexture();
        sheenTex   = MakeSheenTexture();

        shadowSprite      = MakeShadowSprite();
        glowSprite        = MakeGlowSprite();
        circleSprite      = MakeCircleSprite(false);
        ringSprite        = MakeCircleSprite(true);
        squircleSprite    = MakeSquircleSprite(0f);
        squircleRimSprite = MakeSquircleSprite(3f);

        iconAR       = MakeArIcon();
        iconVR       = MakeVrIcon();
        iconGear     = MakeGearIcon();
        iconArrow    = MakeArrowIcon();
        iconCheck    = MakeCheckIcon();
        iconBlast    = MakeBlastIcon();
        iconJoystick = MakeJoystickIcon();
        iconMarker   = MakeMarkerIcon();
    }

    Texture2D NewTexture(int w, int h, TextureWrapMode wrap, string name, bool mips)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, mips);
        tex.name = name + " (runtime)";
        tex.wrapMode = wrap;
        tex.filterMode = FilterMode.Bilinear;
        runtimeTextures.Add(tex);
        return tex;
    }

    // Upload pixels and drop the CPU copy (textures are never read back).
    static void Upload(Texture2D tex, Color32[] px, bool mips)
    {
        tex.SetPixels32(px);
        tex.Apply(mips, true);
    }

    Sprite NewSprite(Texture2D tex, float border)
    {
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                                 SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        s.name = tex.name;
        runtimeSprites.Add(s);
        return s;
    }

    Sprite IconSprite(IconCanvas ic, string name)
    {
        Texture2D tex = NewTexture(ic.size, ic.size, TextureWrapMode.Clamp, name, true);
        Upload(tex, ic.ToPixels(), true);
        return NewSprite(tex, 0f);
    }

    Sprite FillSprite(int r) { return RoundSprite(r, 0); }
    Sprite RimSprite(int r)  { return RoundSprite(r, 1); }
    Sprite SpecSprite(int r) { return RoundSprite(r, 2); }

    // Pixel-exact rounded rectangle of corner radius r, 9-sliced (border r + 1),
    // drawn 1:1 so rims stay 1.5 px crisp at any card size.
    // mode 0 = fill, 1 = 1.5 px rim, 2 = top-edge specular (rim + inner glow fading down).
    Sprite RoundSprite(int r, int mode)
    {
        r = Mathf.Max(2, r);
        Dictionary<int, Sprite> cache = mode == 0 ? fillSprites : (mode == 1 ? rimSprites : specSprites);
        Sprite cached;
        if (cache.TryGetValue(r, out cached)) return cached;

        int size = 2 * r + 4;
        Texture2D tex = NewTexture(size, size, TextureWrapMode.Clamp, "GlassR" + r + "M" + mode, false);
        Color32[] px = new Color32[size * size];
        float half = size * 0.5f;
        Vector2 c = new Vector2(half, half);
        for (int y = 0; y < size; y++)
        {
            float vy = (y + 0.5f) / size;
            float top = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 1f, vy));
            for (int x = 0; x < size; x++)
            {
                float d = RoundRectDist(new Vector2(x + 0.5f, y + 0.5f), c, c, r);
                float a;
                if (mode == 0)
                {
                    a = Mathf.Clamp01(0.5f - d);
                }
                else if (mode == 1)
                {
                    a = Mathf.Clamp01(Mathf.Min(0.5f - d, d + RimWidth + 0.5f));
                }
                else
                {
                    float edge = Mathf.Clamp01(Mathf.Min(0.5f - d, d + 2.5f));
                    float inner = d < 0f ? Mathf.Clamp01(1f + d / 7f) * 0.35f : 0f;
                    a = Mathf.Max(edge, inner) * top * top;
                }
                px[y * size + x] = new Color32(255, 255, 255, ToByte(a));
            }
        }
        Upload(tex, px, false);
        Sprite s = NewSprite(tex, r + 1);
        cache[r] = s;
        return s;
    }

    // Soft SDF drop shadow: solid core, 44 px smooth falloff, 9-sliced.
    Sprite MakeShadowSprite()
    {
        const int n = 128;
        const float blur = 44f;
        Texture2D tex = NewTexture(n, n, TextureWrapMode.Clamp, "GlassShadow", false);
        Color32[] px = new Color32[n * n];
        Vector2 c = new Vector2(n * 0.5f, n * 0.5f);
        Vector2 core = new Vector2(20f, 20f);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float d = RoundRectDist(new Vector2(x + 0.5f, y + 0.5f), c, core, 16f);
                float a = d <= 0f ? 1f : 1f - Mathf.Clamp01(d / blur);
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color32(255, 255, 255, ToByte(a * a));
            }
        }
        Upload(tex, px, false);
        return NewSprite(tex, 63f);
    }

    // Radial volumetric glow.
    Sprite MakeGlowSprite()
    {
        const int n = 128;
        Texture2D tex = NewTexture(n, n, TextureWrapMode.Clamp, "GlassGlow", true);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / (n * 0.5f - 1f));
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color32(255, 255, 255, ToByte(a * a));
            }
        }
        Upload(tex, px, true);
        return NewSprite(tex, 0f);
    }

    Sprite MakeCircleSprite(bool ring)
    {
        IconCanvas ic = new IconCanvas(64);
        if (ring) ic.Ring(V(32f, 32f), 27f, 4f, 1f);
        else ic.Disc(V(32f, 32f), 30f, 1f);
        return IconSprite(ic, ring ? "GlassRing" : "GlassCircle");
    }

    // Superellipse (squircle) badge, filled or as a rim of the given stroke.
    Sprite MakeSquircleSprite(float stroke)
    {
        const int n = 128;
        const float exponent = 5f;
        Texture2D tex = NewTexture(n, n, TextureWrapMode.Clamp, stroke > 0f ? "SquircleRim" : "Squircle", true);
        Color32[] px = new Color32[n * n];
        float half = n * 0.5f;
        float ext = half - 3f;
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = Mathf.Abs(x + 0.5f - half) / ext;
                float v = Mathf.Abs(y + 0.5f - half) / ext;
                float f = Mathf.Pow(Mathf.Pow(u, exponent) + Mathf.Pow(v, exponent), 1f / exponent);
                float d = (f - 1f) * ext;
                float a = stroke <= 0f ? Mathf.Clamp01(0.5f - d) : Mathf.Clamp01(Mathf.Min(0.5f - d, d + stroke + 0.5f));
                px[y * n + x] = new Color32(255, 255, 255, ToByte(a));
            }
        }
        Upload(tex, px, true);
        return NewSprite(tex, 0f);
    }

    // Obsidian gradient #06090E (bottom) -> #0B111A (top) with a soft vignette and dither.
    Texture2D MakeBackdropTexture()
    {
        const int w = 64, h = 128;
        Texture2D tex = NewTexture(w, h, TextureWrapMode.Clamp, "MenuObsidian", false);
        Color top = new Color(0.043f, 0.067f, 0.102f, 1f);
        Color bottom = new Color(0.024f, 0.035f, 0.055f, 1f);
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1);
            Color baseC = Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, t));
            for (int x = 0; x < w; x++)
            {
                float dx = (x / (float)(w - 1) - 0.5f) * 1.25f;
                float dy = t - 0.62f;
                float vig = Mathf.Clamp01(1f - (dx * dx + dy * dy) * 1.35f);
                float k = Mathf.Lerp(0.70f, 1.08f, vig);
                float dither = (Hash(x, y, 5) - 0.5f) / 255f;
                px[y * w + x] = new Color32(ToByte(baseC.r * k + dither), ToByte(baseC.g * k + dither),
                                            ToByte(baseC.b * k + dither), 255);
            }
        }
        Upload(tex, px, false);
        return tex;
    }

    // Tileable floating dust motes (+ a few soft bokeh blobs).
    Texture2D MakeDustTexture()
    {
        const int n = 256;
        float[] acc = new float[n * n];
        for (int i = 0; i < 110; i++)
        {
            float cx = Hash(i, 1, 71) * n, cy = Hash(i, 2, 71) * n;
            bool bokeh = i < 8;
            float r = bokeh ? 5f + 5f * Hash(i, 3, 71) : 0.6f + 1.9f * Hash(i, 3, 71) * Hash(i, 4, 71);
            float inten = bokeh ? 0.10f + 0.08f * Hash(i, 5, 71) : 0.25f + 0.75f * Hash(i, 5, 71);
            int ext = Mathf.CeilToInt(r + 2f);
            int ix = Mathf.FloorToInt(cx), iy = Mathf.FloorToInt(cy);
            for (int oy = -ext; oy <= ext; oy++)
            {
                for (int ox = -ext; ox <= ext; ox++)
                {
                    int sx = ix + ox, sy = iy + oy;
                    float dx = sx + 0.5f - cx, dy = sy + 0.5f - cy;
                    float val = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / (r + 1f));
                    val = val * val * inten;
                    int wx = ((sx % n) + n) % n, wy = ((sy % n) + n) % n;
                    int idx = wy * n + wx;
                    if (val > acc[idx]) acc[idx] = val;
                }
            }
        }
        Texture2D tex = NewTexture(n, n, TextureWrapMode.Repeat, "MenuDust", false);
        Color32[] px = new Color32[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, ToByte(acc[i]));
        Upload(tex, px, false);
        return tex;
    }

    // Tileable radar / topographic contour lines from a periodic height field.
    Texture2D MakeContourTexture()
    {
        const int n = 256;
        const float levels = 7f;
        const float tau = 6.2831853f;
        float[] f = new float[n * n];
        for (int y = 0; y < n; y++)
        {
            float v = y / (float)n;
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)n;
                f[y * n + x] = 0.50f * Mathf.Sin(tau * u + 1.3f)
                             + 0.45f * Mathf.Sin(tau * v + 0.4f)
                             + 0.35f * Mathf.Sin(tau * (u + v) + 2.1f)
                             + 0.25f * Mathf.Sin(tau * (2f * u - v) + 0.7f)
                             + 0.20f * Mathf.Sin(tau * (u + 2f * v) + 4.0f)
                             + 0.12f * Mathf.Sin(tau * (3f * u + v) + 1.9f);
            }
        }
        Texture2D tex = NewTexture(n, n, TextureWrapMode.Repeat, "MenuContours", false);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            int yd = (y + n - 1) % n, yu = (y + 1) % n;
            for (int x = 0; x < n; x++)
            {
                int xl = (x + n - 1) % n, xr = (x + 1) % n;
                float gx = (f[y * n + xr] - f[y * n + xl]) * 0.5f;
                float gy = (f[yu * n + x] - f[yd * n + x]) * 0.5f;
                float g = Mathf.Sqrt(gx * gx + gy * gy) * levels;
                float lv = f[y * n + x] * levels;
                float nearest = Mathf.Round(lv);
                float dist = Mathf.Abs(lv - nearest) / Mathf.Max(g, 0.0001f);
                float a = Mathf.Clamp01(1.1f - dist);
                int li = Mathf.RoundToInt(nearest);
                bool major = ((li % 4) + 4) % 4 == 0;
                px[y * n + x] = new Color32(255, 255, 255, ToByte(a * (major ? 1f : 0.42f)));
            }
        }
        Upload(tex, px, false);
        return tex;
    }

    // Fine frosted-glass grain (tileable).
    Texture2D MakeFrostTexture()
    {
        const int n = 64;
        Texture2D tex = NewTexture(n, n, TextureWrapMode.Repeat, "GlassFrost", false);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float h = Hash(x, y, 23);
                px[y * n + x] = new Color32(255, 255, 255, ToByte(h * h * 0.9f));
            }
        }
        Upload(tex, px, false);
        return tex;
    }

    // Diagonal soft light band for the CTA sheen (transparent edges, clamp-sampled).
    Texture2D MakeSheenTexture()
    {
        const int w = 128, h = 32;
        Texture2D tex = NewTexture(w, h, TextureWrapMode.Clamp, "CtaSheen", false);
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float vert = Mathf.Pow(Mathf.Sin(Mathf.PI * v), 0.6f);
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float s = (u + (v - 0.5f) * 0.25f - 0.5f) / 0.07f;
                float band = Mathf.Exp(-s * s);
                px[y * w + x] = new Color32(255, 255, 255, ToByte(band * vert));
            }
        }
        Upload(tex, px, false);
        return tex;
    }

    // ---------- SDF emblem icons (128 x 128, white, tinted by Image.color) ----------

    // AR: isometric cube (shaded faces) inside scanner reticle corners.
    Sprite MakeArIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        Vector2 c = V(64f, 62f);
        const float R = 34f;
        Vector2 top = c + Dir(90f, R), ur = c + Dir(30f, R), lr = c + Dir(-30f, R);
        Vector2 bot = c + Dir(-90f, R), ll = c + Dir(210f, R), ul = c + Dir(150f, R);
        ic.Convex(new[] { top, ul, c, ur }, 0.55f);
        ic.Convex(new[] { ul, ll, bot, c }, 0.28f);
        ic.Convex(new[] { c, bot, lr, ur }, 0.12f);
        ic.Path(new[] { top, ur, lr, bot, ll, ul }, true, 5f, 1f);
        ic.Line(c, ul, 4.5f, 1f);
        ic.Line(c, ur, 4.5f, 1f);
        ic.Line(c, bot, 4.5f, 1f);

        const float m = 10f, L = 24f, w = 5f, e = 118f;
        ic.Line(V(m, e), V(m + L, e), w, 1f); ic.Line(V(m, e), V(m, e - L), w, 1f);
        ic.Line(V(e, e), V(e - L, e), w, 1f); ic.Line(V(e, e), V(e, e - L), w, 1f);
        ic.Line(V(m, m), V(m + L, m), w, 1f); ic.Line(V(m, m), V(m, m + L), w, 1f);
        ic.Line(V(e, m), V(e - L, m), w, 1f); ic.Line(V(e, m), V(e, m + L), w, 1f);
        return IconSprite(ic, "IconAR");
    }

    // VR: headset visor with a mountain ridge inside, geological strata below.
    Sprite MakeVrIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        ic.RoundRect(V(64f, 76f), V(46f, 25f), 15f, 5.5f, 1f);
        ic.Line(V(8f, 76f), V(18f, 76f), 6f, 1f);
        ic.Line(V(110f, 76f), V(120f, 76f), 6f, 1f);
        ic.Path(new[] { V(30f, 62f), V(46f, 82f), V(56f, 73f), V(70f, 91f), V(86f, 72f), V(98f, 62f) }, false, 4f, 0.9f);
        ic.Line(V(22f, 38f), V(106f, 38f), 5f, 1f);
        ic.Line(V(32f, 26f), V(96f, 26f), 5f, 0.75f);
        ic.Line(V(44f, 14f), V(84f, 14f), 5f, 0.5f);
        return IconSprite(ic, "IconVR");
    }

    // Pencil / edit glyph.

    Sprite MakeGearIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        ic.Polar(V(64f, 64f), th =>
        {
            float k = Mathf.Clamp01((Mathf.Cos(th * 8f) - 0.05f) * 2.6f);
            return 41f + 13f * k;
        }, 18f, 56f, 1f);
        return IconSprite(ic, "IconGear");
    }

    Sprite MakeArrowIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        ic.Line(V(20f, 64f), V(100f, 64f), 11f, 1f);
        ic.Line(V(102f, 64f), V(70f, 96f), 11f, 1f);
        ic.Line(V(102f, 64f), V(70f, 32f), 11f, 1f);
        return IconSprite(ic, "IconArrow");
    }

    Sprite MakeCheckIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        ic.Line(V(24f, 66f), V(52f, 38f), 13f, 1f);
        ic.Line(V(52f, 38f), V(104f, 92f), 13f, 1f);
        return IconSprite(ic, "IconCheck");
    }

    // Blast starburst with flying debris.
    Sprite MakeBlastIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        ic.Polar(V(64f, 64f), th => 22f + 36f * Mathf.Pow(Mathf.Abs(Mathf.Cos(th * 4f)), 9f), 0f, 60f, 1f);
        ic.Disc(V(20f, 106f), 5f, 0.8f);
        ic.Disc(V(110f, 98f), 4f, 0.7f);
        ic.Disc(V(104f, 18f), 5f, 0.8f);
        ic.Disc(V(16f, 26f), 4f, 0.7f);
        return IconSprite(ic, "IconBlast");
    }

    // Joystick / gyro: ring, thumb pad and four direction chevrons.
    Sprite MakeJoystickIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        Vector2 c = V(64f, 64f);
        ic.Ring(c, 52f, 5f, 1f);
        ic.Disc(c, 17f, 1f);
        for (int k = 0; k < 4; k++)
        {
            Vector2 dir = Dir(90f * k, 1f);
            Vector2 perp = V(-dir.y, dir.x);
            ic.Convex(new[] { c + dir * 42f, c + dir * 31f + perp * 8f, c + dir * 31f - perp * 8f }, 0.9f);
        }
        return IconSprite(ic, "IconJoystick");
    }

    // Printed floor marker (fiducial).
    Sprite MakeMarkerIcon()
    {
        IconCanvas ic = new IconCanvas(128);
        ic.RoundRect(V(64f, 64f), V(52f, 52f), 10f, 7f, 1f);
        ic.RoundRect(V(42f, 86f), V(11f, 11f), 3f, 0f, 1f);
        ic.RoundRect(V(86f, 86f), V(11f, 11f), 3f, 0f, 1f);
        ic.RoundRect(V(42f, 42f), V(11f, 11f), 3f, 0f, 1f);
        ic.RoundRect(V(80f, 48f), V(6f, 6f), 2f, 0f, 1f);
        return IconSprite(ic, "IconMarker");
    }

    // Tiny SDF rasteriser for emblems: max-combined anti-aliased primitives.
    sealed class IconCanvas
    {
        public readonly int size;
        readonly float[] alpha;

        public IconCanvas(int n)
        {
            size = n;
            alpha = new float[n * n];
        }

        void Put(int x, int y, float a)
        {
            if (a <= 0f) return;
            if (a > 1f) a = 1f;
            int i = y * size + x;
            if (a > alpha[i]) alpha[i] = a;
        }

        void Bounds(float minX, float minY, float maxX, float maxY, out int x0, out int y0, out int x1, out int y1)
        {
            x0 = Mathf.Clamp(Mathf.FloorToInt(minX), 0, size - 1);
            y0 = Mathf.Clamp(Mathf.FloorToInt(minY), 0, size - 1);
            x1 = Mathf.Clamp(Mathf.CeilToInt(maxX), 0, size - 1);
            y1 = Mathf.Clamp(Mathf.CeilToInt(maxY), 0, size - 1);
        }

        public void Line(Vector2 a, Vector2 b, float width, float opacity)
        {
            float h = width * 0.5f;
            int x0, y0, x1, y1;
            Bounds(Mathf.Min(a.x, b.x) - h - 2f, Mathf.Min(a.y, b.y) - h - 2f,
                   Mathf.Max(a.x, b.x) + h + 2f, Mathf.Max(a.y, b.y) + h + 2f, out x0, out y0, out x1, out y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = SegDist(new Vector2(x + 0.5f, y + 0.5f), a, b);
                    Put(x, y, Mathf.Clamp01(h + 0.5f - d) * opacity);
                }
        }

        public void Path(Vector2[] pts, bool closed, float width, float opacity)
        {
            for (int i = 0; i < pts.Length - 1; i++) Line(pts[i], pts[i + 1], width, opacity);
            if (closed && pts.Length > 2) Line(pts[pts.Length - 1], pts[0], width, opacity);
        }

        public void Disc(Vector2 c, float r, float opacity)
        {
            int x0, y0, x1, y1;
            Bounds(c.x - r - 2f, c.y - r - 2f, c.x + r + 2f, c.y + r + 2f, out x0, out y0, out x1, out y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) - r;
                    Put(x, y, Mathf.Clamp01(0.5f - d) * opacity);
                }
        }

        public void Ring(Vector2 c, float r, float width, float opacity)
        {
            float h = width * 0.5f;
            int x0, y0, x1, y1;
            Bounds(c.x - r - h - 2f, c.y - r - h - 2f, c.x + r + h + 2f, c.y + r + h + 2f, out x0, out y0, out x1, out y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Abs(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) - r);
                    Put(x, y, Mathf.Clamp01(h + 0.5f - d) * opacity);
                }
        }

        // width <= 0 draws a filled rounded rectangle, otherwise an inside stroke.
        public void RoundRect(Vector2 c, Vector2 half, float r, float width, float opacity)
        {
            int x0, y0, x1, y1;
            Bounds(c.x - half.x - 2f, c.y - half.y - 2f, c.x + half.x + 2f, c.y + half.y + 2f, out x0, out y0, out x1, out y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = RoundRectDist(new Vector2(x + 0.5f, y + 0.5f), c, half, r);
                    float a = width <= 0f
                        ? Mathf.Clamp01(0.5f - d)
                        : Mathf.Clamp01(width * 0.5f + 0.5f - Mathf.Abs(d + width * 0.5f));
                    Put(x, y, a * opacity);
                }
        }

        // Anti-aliased convex polygon fill (either winding).
        public void Convex(Vector2[] pts, float opacity)
        {
            float area = 0f;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 p = pts[i], q = pts[(i + 1) % pts.Length];
                area += p.x * q.y - q.x * p.y;
                minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y);
                maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y);
            }
            float sign = area >= 0f ? 1f : -1f;
            int x0, y0, x1, y1;
            Bounds(minX - 2f, minY - 2f, maxX + 2f, maxY + 2f, out x0, out y0, out x1, out y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 s = new Vector2(x + 0.5f, y + 0.5f);
                    float minD = float.MaxValue;
                    for (int i = 0; i < pts.Length; i++)
                    {
                        Vector2 a = pts[i], b = pts[(i + 1) % pts.Length];
                        Vector2 e = b - a;
                        float len = Mathf.Max(e.magnitude, 0.0001f);
                        float d = sign * (e.x * (s.y - a.y) - e.y * (s.x - a.x)) / len;
                        if (d < minD) minD = d;
                    }
                    Put(x, y, Mathf.Clamp01(minD + 0.5f) * opacity);
                }
        }

        // Star-shaped region r < radiusAt(theta), with an optional centre hole.
        public void Polar(Vector2 c, System.Func<float, float> radiusAt, float hole, float maxR, float opacity)
        {
            int x0, y0, x1, y1;
            Bounds(c.x - maxR - 2f, c.y - maxR - 2f, c.x + maxR + 2f, c.y + maxR + 2f, out x0, out y0, out x1, out y1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - c.x, y + 0.5f - c.y);
                    float r = p.magnitude;
                    float a = Mathf.Clamp01(radiusAt(Mathf.Atan2(p.y, p.x)) - r + 0.5f);
                    if (hole > 0f) a *= Mathf.Clamp01(r - hole + 0.5f);
                    Put(x, y, a * opacity);
                }
        }

        public Color32[] ToPixels()
        {
            Color32[] px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, ToByte(alpha[i]));
            return px;
        }
    }

    // ---------- math helpers ----------
    static Vector2 V(float x, float y)
    {
        return new Vector2(x, y);
    }

    static Vector2 Dir(float degrees, float length)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a) * length, Mathf.Sin(a) * length);
    }

    static byte ToByte(float v)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.000001f));
        return (p - (a + ab * t)).magnitude;
    }

    // Signed distance to a rounded rectangle (centre c, half extents half, corner radius r).
    static float RoundRectDist(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        float qx = Mathf.Abs(p.x - c.x) - (half.x - r);
        float qy = Mathf.Abs(p.y - c.y) - (half.y - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    // Deterministic 2D hash, 0..1.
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
}

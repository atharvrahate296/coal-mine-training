# CoalMineVR - VR Polish Design (M0)

Study and design for milestones M1 to M5 of `docs/VR_POLISH_PLAN.md`. No code was written in M0.

Everything here comes from reading the source, scene, JSON and settings files, plus the shader names inside the existing test APK. Unity was not run. Items marked **Proposal** are design choices for you to accept or change. Items marked **Not verified** need the Editor or the phone.

File short names used in references such as (S01:558), where the number is the line:

| Short | File |
|---|---|
| S01 | Assets/Scripts/MineSimulationManager.cs |
| SMC | Assets/Scripts/SmokeMazeController.cs |
| S02 | Assets/Scripts/BlastingSimulationManager.cs |
| MM | Assets/Scripts/MainMenuController.cs |
| BS | Assets/Scripts/BackendSync.cs |

## 0. Decisions needed before M1 to M3

Details are in section 9.

1. **Belt extent (M3).** A full-length belt does not fit on the right side. Proposed: z 8.0 to 24.5 only.
2. **Walking limit beside the belt (M3).** The trainee can currently walk where the belt will stand. Proposed: narrow the right limit to x 0.85 along the belt.
3. **Missing shaders on Android (M2 onward).** The last test APK lacks three shaders that Scenario 1 asks for. Proposed: an Editor menu that creates reference materials. This may also change how Scenarios 1 and 2 look on the phone.
4. **Score sent to the dashboard (M1).** Proposed: earned points out of total points, for example 5 / 7.
5. **Movement in the new scenarios (M2, M4).** Proposed: fixed viewpoints per phase, like Scenario 2, not free walking.
6. **Menu layout (M1).** Three more rows do not fit in the current dialog. Proposed: a second dialog.

## 1. Camera, movement and selection today

### 1.1 Display mode

- Android's XR loader list contains only the ARCore loader (`Assets/XR/XRGeneralSettingsPerBuildTarget.asset`). An OpenXR loader asset exists but is not in that list.
- Neither scenario builds a stereo rig. Both render one ordinary camera to the phone screen, so the M5 "both eyes" case does not apply today.
- Neither scenario reads an XR controller. There is no gaze-dwell selection. The nearest thing is Scenario 1's centre reticle, which focuses an item but still needs a tap or key to confirm.

### 1.2 Scenario 1

| Topic | How it works | Where |
|---|---|---|
| Camera setup | Uses `Camera.main` or creates one. FOV 68, near 0.05, start (0, 1.68, -8), dark fog, trilight ambient, cap lamp as a child spot light | `SetupCamera` (S01:558) |
| Camera pose | Yaw and pitch (pitch limited to +-45), head bob, shake, hypoxia roll. Skipped in AR marker mode | `ApplyCamera` (S01:3503) |
| Input entry | Keyboard WASD, arrows, Q/E. F, Space or Enter uses the focused item | `HandleInput` (S01:3230) |
| Touch | Lower-left area is a floating joystick. Any other touch drags to look. A touch under 0.4 s without drag is a tap | `HandleTouches` (S01:3300) |
| Mouse | Drag to look. A click under 0.5 s is a tap | `HandlePointer` (S01:3379) |
| Gyroscope | Adds device rotation to yaw and pitch, remapped per screen orientation | `ApplyGyro` (S01:3412) |
| UI blocking | Touches that start on uGUI are ignored by the world | `IsOverUI` (S01:3439) |
| Tap selection | Sphere cast radius 0.12, 7 m, ignores layer 2 | `TryInteractAt` (S01:3572) |
| Reticle focus | Sphere cast radius 0.15, 6 m from screen centre, then a 2.8 m proximity assist. Shows an ACTION button | `UpdateFocus` (S01:3523) |
| Use | Plays latch and tick sounds and a haptic, then runs the action | `UseInteractable` (S01:3583) |
| Registration | Dictionary from collider to interactable | `RegisterInteractable` (S01:2135) |
| Walking limits | Clamps z to a per-phase gate and x to +-1.85 | `ClampToWalkable` (S01:3467) |
| Back | Escape or Android BACK twice within 2 s abandons the session and returns to the menu | `HandleBackButton` (S01:3449) |

Walk speed is 2.6 in code but the VRMode scene overrides it to 3.2. Scene values win for every serialized field.

### 1.3 Scenario 2

| Topic | How it works | Where |
|---|---|---|
| Camera | FOV 68. The camera glides to a goal position set by each phase. No free walking | `SetupCamera` (S02:243) |
| Look and tap | Drag to look (yaw +-110, pitch +-40). Release without a drag of 20 px or more is a tap | `HandleInput` (S02:1112) |
| Gyroscope | Same idea as Scenario 1 | `ApplyGyro` (S02:1140) |
| Selection | Ray cast, 40 m, against a dictionary of hot spots | `Tap` (S02:1160), `AddHot` (S02:347) |
| Hint | The hot spot under the screen centre shows a hint text | `UpdateHint` (S02:1067) |
| Back | MENU button or BACK twice within 2 s abandons and returns to the menu | `RequestExit` (S02:1166) |

Scenario 2 and the main menu force portrait. Scenario 1 does not set an orientation, and the project allows auto-rotation.

### 1.4 Input for the new UI

**Proposal.** Use the same model, in one small input component:

- Tap or click a 3D button: ray from the screen point against the button's collider.
- Screen-centre focus gives the hover state. Mouse position also gives hover in the Editor.
- F, Space or Enter confirms the focused button.
- Drag and gyroscope look around. BACK twice abandons and exits, with a toast on the first press.
- Buttons use colliders, not a `GraphicRaycaster`, so that they behave like Scenario 1 and 2 objects. A small overlay canvas holds only the MENU, recenter and toast elements, and blocks world taps like `IsOverUI`.
- All input goes through the new Input System (`Pointer`, `Touchscreen`, `Keyboard`, `Gyroscope`).

## 2. Visual style today

### 2.1 Colors

| Use | Scenario 1 | Scenario 2, smoke maze and menu |
|---|---|---|
| Panel | #0D0F12 at 92% | #0E1520 at 80 to 84% |
| Edge line | #2A313D | White at 14% |
| Amber accent | #FCC721 | #F59E0B, #FBBF24 |
| Correct | #2ED573 | #10B981 |
| Critical | #EB4D4B | #EF4444 (menu #F43F5E) |
| Information | #38BDF8 | #0EA5E9, #38BDF8 |
| Text | (0.90, 0.93, 0.96) | #E6EDF5 |
| Muted text | (0.58, 0.63, 0.70) | #94A3B8 |

**Proposal.** The new UI uses the Scenario 2 and menu set, because it is shared by more screens: graphite #0B111A to #0E1520, amber #F59E0B and #FBBF24, green #10B981, red #EF4444, text #E6EDF5. Every state also gets a word or icon.

### 2.2 Fonts

- All UI uses the TextMeshPro default font, LiberationSans SDF. No script assigns another font.
- Text is kept to plain ASCII so that it renders in that font.
- Scenario 2 uses about 22 to 46 units on a 1080 x 1920 canvas, with auto-sizing down to 60%.

### 2.3 Panels

- Both scenarios build uGUI in code on a `ScreenSpaceOverlay` canvas, sorting order 100, 1080 x 1920 reference.
- Sprites are generated in code: `GenerateSprites` (S01:1336), `MakeSprite` (S01:1312).
- Scenario 1 helpers: `UIPanel` (S01:2648), `UIText` (S01:2658), `UIButton` (S01:2675), `BuildHUD` (S01:2722), `BuildDecisionCard` (S01:3079), `BuildDebrief` (S01:3141).
- Scenario 2 helpers: `Pnl` (S02:1828), `Txt` (S02:1848), `Btn` (S02:1858), `BuildHud` (S02:1403), `BuildCard` (S02:1500).
- Buttons are at least 110 units high and shrink slightly when pressed: `AttachPressFx` (S01:2990).
- Panels open with a 0.18 s eased scale: `PopIn` (S01:3634).
- World signs are a board plus 3D TextMeshPro: `Sign` (S01:1478).
- These helpers are private, so M2 needs its own. Neither scenario has world-space 3D panels; the smoke maze's escape boards are the only world-space canvases.

### 2.4 Materials and shaders

- Materials are created in code. There are no `.mat` files in `Assets` outside TextMesh Pro.
- Lit surfaces: `Lit` (S01:1378), `Pbr` (S01:5168), `Mat` (S02:304). First choice is URP/Lit.
- Self-lit surfaces: `Glow` (S01:1418). First choice is URP/Unlit, last choice Sprites/Default.
- Additive glows and dust motes: `Additive` (S01:5217). First choice is URP/Particles/Unlit, then Sprites/Default.
- Ordinary particles use Sprites/Default first: `GetParticleMaterial` (S01:2538).
- Each manager adds its runtime assets to a list and destroys them in `OnDestroy` (S01:507).

**Shader finding.** Scenario 1's header (S01:93) asks for the URP shaders to be in Always Included Shaders. `ProjectSettings/GraphicsSettings.asset` lists only Unity built-in shaders. I decompressed `Builds/CoalMineVR-Test.apk` (22 December) in memory and searched for shader names:

| Shader | In the test APK | Why |
|---|---|---|
| Universal Render Pipeline/Lit | Yes | `Cube.prefab`, used by ARMode, references URP's Lit material |
| Sprites/Default, UI/Default | Yes | Built-in |
| TextMeshPro/Mobile/Distance Field | Yes | Default font |
| Universal Render Pipeline/Simple Lit | **No** | No reference found |
| Universal Render Pipeline/Unlit | **No** | No reference found |
| Universal Render Pipeline/Particles/Lit | **No** | No reference found |
| Universal Render Pipeline/Particles/Unlit | **No** | No reference found |

What this means:

- In that build, Scenario 1's signs and lamp lenses fall back past URP/Unlit, the cave shell loses its baked vertex shading, and halos are alpha blended instead of additive. The code is written to survive this.
- URP/Lit depends on one prefab in ARMode. If that reference is removed, lit objects lose their shader.
- URP/Lit being present does not prove that its normal map, emission or transparent variants were compiled. **Not verified.**
- Sprites/Default is a transparent shader. It is fine for glows but wrong for solid 3D frames, which need URP/Lit.

**Proposal.** An Editor menu creates a few small reference materials in `Assets/Resources/Scenarios/Materials/`: Lit with normal and mask maps, Lit with emission, Lit transparent, Unlit, Particles/Lit and Particles/Unlit. Runtime code copies them, which gives the shaders and variants a real reference in the build. Because `Shader.Find` would then also succeed for Scenarios 1 and 2, their look and frame cost on the phone may change, so check both after the first build.

## 3. Scenario 1 tunnel geometry

All numbers are metres in the local space of `envRoot`.

### 3.1 Frame

| Item | Value |
|---|---|
| Main drift axis | Straight along +Z, z -10 to 34.5. No bend |
| Nominal width | 5.0 (half width 2.5). The rock shell uses 2.38 with relief going outward |
| Height | 3.4 nominal, shell crown 3.52, shoulder 2.6 |
| Floor | y about 0. Slightly uneven, higher at the ribs |
| Eye height | 1.68 |
| Walkable x | -1.85 to 1.85 |
| Rails | Gauge 1.1, so x +-0.55. Sleepers reach x +-0.78 |
| Junction | Cross-cut along X, centre z 37, half depth 2.5, x -18 to 17.5 |
| Shaft and cage | x 15.2, z 37 |

**Exit direction.** The trainee starts at z -8 looking along +Z. The evacuation route is +Z to the junction, then right (+X) to the shaft cage. Behind the start is the intake side, which the roof fall seals.

**Trainee's right when facing the exit is +X.** The belt therefore runs on the +X side with coal moving toward +Z.

### 3.2 Everything on the right (+X) side of the drift

| Object | Position | Matters to the belt |
|---|---|---|
| Steel arches every 3 m from z -8.5 | Legs at x 2.2, foot plates x 2.04 to 2.36 | Belt outer edge must stay inside x 2.0 |
| Armoured cable and hangers | x 2.08, y 2.6 | Clear above |
| Roof lamps every 6 m from z -7 | x 0.9, y 3.04 | Clear above |
| Rock bolts and rib rubble | On and beside the rib | Visual overlap only |
| Coal face and shed plates | x 1.89 to 2.36, z -4 | Blocks a belt there |
| DGMS board | x 2.12, y 1.75, z -3 | Must stay readable |
| Distance markers | x 2.16, y 2.0, z 0, 10, 20, 30 | Belt must stay below y 1.85 |
| Barrier tape and right post | Full width at y 1.15, post x 2.2, z 4.65 | Blocks a belt until check 1 is done |
| Loose roof slab (check 1 target) | x 0.25, y 3.24, z 6.4 | On a wrong answer it falls to x 0.85, z 6.6 and reaches about x 1.75 |
| Temporary props and header | Props x -0.2 and 0.8, header to x 1.1, z 6.4 to 6.55 | Close to the belt line |
| Leaning timber prop | Foot x 1.16, head x 1.48, z 7.05 to 7.12 | Stands in the belt line |
| Beacons | x 2.05, y 2.75, z 9.5 and 24 | Clear above |
| Roof fall rubble | Full width, z about 10 to 14.4 | Buries the belt there after the fall |
| 12 loose physics rocks | x +-1.6, z 13.6 to 16.8 | They fall through a belt without colliders |
| Self-rescuer direction sign | x 2.12, y 2.1, z 18 | Belt must stay below y 1.9 |
| Short-circuit sparks | x 0.9, y 3.15, z 20 | Clear above |
| Self-rescuer cabinet (check 3 target) | x 1.8 to 2.2, y 0.7 to 1.8, z 26.55 to 27.45 | Must stay visible and reachable |
| Right pillar at the junction | x 2.75, z 34.55 | Trainee turns right here |

The left side holds the air and water mains, the vent duct, the brattice and the mandatory PPE sign. It is not affected.

### 3.3 Triggers and gates along the drift

| z | What happens |
|---|---|
| 4.3 | First gate: `maxZ` until the roof is sounded |
| 5.6 | AR mode only: sounding starts automatically |
| 15.5 | Roof fall starts, after check 1 |
| 14.3 | `minZ` after the fall, so the trainee cannot go back |
| 27 | Self-rescuer station. `maxZ` is 31 until the mask is on |
| 35.15 | Cross-cut opens for turning left or right |
| x 3.4 and x -3.4 | Correct and wrong escapeway decisions |
| x 14.2 | Cage sequence starts |

### 3.4 Belt placement (Proposal)

- **Along z:** 8.0 to 24.5. The start clears the leaning prop and the fallen slab. The end leaves about 2 m before the cabinet, so the cabinet stays visible as the trainee approaches.
- **Across x:** 1.15 to 2.0, overall 0.85 wide including frame and rollers, centre about x 1.575.
- **Height:** top of the coal below about y 1.3, so every sign on the right rib stays readable.
- **Discharge:** a hooded chute at z 24.5, kept lower than the cabinet's sight line. Pieces go back to the pool only once hidden inside it.
- **Loading:** a hopper or chute at z 8.0. `TubLoad.obj` can be the coal heap.
- **Walking limit:** x at most 0.85 for z 7.7 to 24.8, leaving a walkway 2.7 m wide. This is one small added condition in `ClampToWalkable`. In AR marker mode physical walking is not clamped, so the trainee could still step through the belt.
- **Colliders:** none, or layer 2, so that tap and focus rays reach the slab and the cabinet.
- **Parent:** a new object under `envRoot`, never `staticRoot`, because `BuildMine` (S01:1823) merges everything under `staticRoot` into static batches.
- **Local space:** all motion in local coordinates, so AR marker mode (which moves and scales `envRoot`) still works.
- **Smoke maze:** its escape boards are drawn over the scene and tapped through `HandleTaps` (SMC:1010), so the belt should not hide them. Not verified.
- **After the fall:** rubble covers z about 10 to 14.4. The trainee sees the stopped belt coming out of the rubble, from z 14.3 to 24.5.

## 4. Scenario 1 emergency states and the belt stop

Phase order: ShiftWalkIn, StrataFailure, ToxicGas, Wayfinding, Evacuation, Debrief. `SetPhase` (S01:2916) changes the phase.

| Step | Method | What happens |
|---|---|---|
| 1 | `UpdateTriggers` (S01:3857) | At z 15.5, after check 1, starts the fall |
| 2 | `CaveInSequence` (S01:3906) | Sets StrataFailure. Creaking for about 2.5 s, then the main fall (S01:3931) |
| 3 | `CaveInOutcome` (S01:3968) | Opens the way to the station, then starts the gas phase |
| 4 | `GasSequence` (S01:4038) | Sets ToxicGas. Sparks, power blackout, red beacons, alarm |
| 5 | `DonRespirator` (S01:4122) | Mask on, then Wayfinding |
| 6 | `StartSmokeMaze` (S01:4181) | Smoke maze runs, then `UnlockEscapeway` (S01:4228) |
| 7 | `CageSequence` (S01:4244) | Evacuation, then `ShowDebrief` (S01:4694) |
| - | `Fatal` (S01:4320) | Failure path |

**Belt stop (Proposal).**

- Call `EmergencyStop()` in `CaveInSequence` at the main fall (S01:3931). That is the first moment of real danger and matches the camera shake and sound.
- Call it again at the start of `GasSequence`. The Editor developer panel can jump straight to the gas phase, and the power fails there. The method must be safe to call twice.
- Mark both calls with a comment for the guide to confirm. The guide should decide whether the belt stops at the first creak (pull-cord), at the fall, or at the power loss.

**Sound.** All Scenario 1 loops are 2D, made by `MakeLoopSource` (S01:1695). The belt needs its own 3D source. No clip fits a conveyor: the winch loop is the closest but has ratchet ticks, so M3 should generate one. No existing mute or volume setting was found in `Assets/Scripts`, so there is nothing to respect yet.

## 5. Main menu launch and CMVR_LastScenario

### 5.1 Launch flow today

1. A trainee must be selected. `OnVRModeClicked` (MM:1543) opens the scenario dialog.
2. `BuildScenarioModal` (MM:1103) has two rows. Scenario 1 opens a second dialog, `BuildModeModal` (MM:1141), which saves `CMVR_UseMarker`. Scenario 2 calls `LoadScene` (MM:1686) directly.
3. `LoadScene` checks the scene is in the build, maps the scene name to a session code with `ScenarioForScene` (MM:1709), and calls `BeginSession` (BS:361).
4. `LoadRoutine` (MM:1717) shows the session card for 3.5 s and loads the scene.
5. The scene's manager calls `EnsureActiveSession` (BS:417), which reuses the session if the code matches.

Each existing scenario is one scene with its manager already in it.

### 5.2 CMVR_LastScenario

It stores the session code of the last VR drill **whose result was saved**: `S01_ROOF_GAS_SMOKE` or `S02_BLASTING`. Scenario 1 writes it in `SyncResults` (S01:4767) and Scenario 2 in `SyncResult` (S02:1360). Nothing in `Assets` reads it. It is written at the end, not at launch, so it must not be used as a launch request.

### 5.3 Launch for the new scenarios (Proposal)

- Use the plan's design: one `ScenarioMode` scene, a static `ScenarioLaunchRequest`, and a bootstrap that adds the right manager. The existing one-scene-per-scenario pattern would need three identical scenes, because everything is built in code.
- The menu gets a new method that takes a scenario id. It cannot reuse `LoadScene`, because one scene name now means three scenarios. It repeats the same guards, then reuses `LoadRoutine`.
- It must pass the exact session codes `S03_VENT_FAILURE`, `S04_ELECTRICAL` and `S05_RESCUE`. If the code differs from the manager's, `BackendSync` abandons the first session and opens another.
- It must pass the title itself. `DefaultScenarioTitle` (BS:908) knows only S01, S02 and AR, and `BackendSync.cs` may not be edited. For the same reason the new session ids will start with `CMVR-GEN-`.
- If the scene is opened directly in the Editor with no request, the bootstrap uses a serialized default scenario.
- Dialog size: each row is 372 units and the dialog is 1156 high, so five rows do not fit. Proposed: a third dialog with the three new rows, opened by a "MORE DRILLS" button added to the scenario dialog. `HandleBackKey` (MM:1785) must close it first.

## 6. Shared scenario layer: what M1 must fix

### 6.1 Three managers

`VentilationFailureManager`, `ElectricalFaultManager` and `RescueTeamManager` are 254 lines each. After replacing names and ids, they differ only in comments, abandon messages and the placeholder title. One base class is safe. Class names and file names stay.

The base class also needs:

- **A feedback pause.** `AnswerCheck` advances the phase immediately, so there is no moment to show feedback.
- **A phase guard.** It accepts any known check id, even one from another phase.
- **Shuffled answers.** In `electrical_fault.json` and `rescue_team.json` the correct option is `a` in every check. Without shuffling, "always first" scores 100%. Scenarios 1 and 2 already shuffle. This changes display order only, not wording or answers.
- **Severity names.** The managers send "warn". The PDF report colors "critical", "warning" and "success", so "warn" appears as plain information.

### 6.2 Reporting

`ScenarioBackendReporter.ReportComplete` sends weighted points as the score, but the number of checks as the total. `EndSession` (BS:458) computes percentage as score / total, limited to 100.

| Result | Real weighted score | Sent now | Dashboard shows |
|---|---|---|---|
| All correct | 7 / 7 = 100% | 7 / 5 | 100% |
| One critical wrong | 5 / 7 = 71.4%, fail | 5 / 5 | **100%, failed** |
| One normal wrong | 6 / 7 = 85.7%, pass | 6 / 5 | 100% |

**Proposal.** Send earned points and total points (5 / 7). The dashboard percentage then equals the one used for pass or fail. The dashboard's combined session score adds scores and totals, so it stays consistent. Sending the count of correct answers (4 / 5 = 80%) would not agree with the pass rule.

Also send the definition's pass mark (0.75, now 0), a summary per scenario, and one competency entry per check, which is empty today and which Scenarios 1 and 2 already fill.

The web dashboard has display names only for S01, S02 and AR. The new codes need entries in `TrainerDashboard/frontend/src/sessions.js` and `SessionDetailModal.jsx`. That is outside the plan's milestones, so it is listed as a question.

### 6.3 Self-test gap

All three scenarios total 7 points, and one wrong critical answer (2 points) gives 71.4%, already below 75%. The new shared test needs its own definition, for example a critical check worth 1 point out of 10, which gives 90% and must still fail.

## 7. Existing models and where to reuse them

All models are readable meshes without imported materials. Sizes are from the OBJ files.

| Model | Triangles | Size x, y, z (m) | Used today | Reuse |
|---|---|---|---|---|
| MineHardware/Brattice.obj | 1024 | 0.16, 2.63, 2.10 | S01 gas zone | Ventilation: hanging cloth that moves with airflow |
| MineHardware/DeckTreads.obj | 1152 | 2.08, 0.01, 2.50 | S01 cage floor | Rescue: fresh-air base floor plate |
| MineHardware/DetectorHousing.obj | 220 | 0.06, 0.14, 0.04 | Not used | Gas detector pedestal model, Rescue detector |
| MineHardware/DetectorKey.obj | 8 | 0.02, 0.01, 0.01 | Not used | Detector buttons |
| MineHardware/FlexibleProbe.obj | 3868 | 0.09, 0.09, 0.01 | Not used | Detector probe, close-up only |
| MineHardware/DrawbarEye.obj | 768 | 0.20, 0.04, 0.32 | S01 mine car | Electrical: machine coupling |
| MineHardware/TimberCut.obj | 16 | 0.20, 0.20, flat | Timber cap ends | Comes with the shared timber sets |
| Geology/FallenCoalPlates.obj | 832 | 0.92, 0.27, 2.31 | S01, S02 | Electrical: rock on the cable. Rescue: damaged road |
| Geology/FracturedCoalRib.obj | 708 | 0.73, 1.33, 3.08 | S01, S02 | Walls in all three environments |
| Geology/ThinCoalSeam.obj | 272 | 0.69, 0.49, 3.08 | S01, S02 | Walls in all three environments |
| Geology/TubLoad.obj | 756 | 1.16, 0.38, 2.04 | S01 mine car | Conveyor loading heap |

Textures: `WoodEndGrain.png`, and Color, Mask and Normal maps for `BandedCoal` and `RoofShale`.

No model exists for a fan, trailing cable, isolator, breathing apparatus, stretcher, person or conveyor. These need code-built meshes. Scenario 1's self-rescuer canisters are a useful pattern for breathing sets.

**Reusable code.** `CmvrCaveKit` (S01:4933) already serves both existing scenarios: `Tunnel` (S01:5563), `Dresser` (S01:6377), `BuildLibrary` (S01:5309), `Rock` (S01:6107), `Sweep` (S01:5903), `Tube` (S01:6170), `HandWheel` (S01:6196), `SaggingCable` (S01:6217), `DustMotes` (S01:6274) and `GlowSet` (S01:6321). M2 to M4 can call it without copying or editing it.

`CmvrCaveKit` is `internal`. Runtime scripts can use it because the project has no assembly definition files. Editor scripts are in a different assembly and cannot, so Editor menus must go through a public runtime class.

## 8. Design outline for M2 and M4

### 8.1 Panel size (calculated, Not verified)

- In portrait with FOV 68, at 2.2 m the view is about 1.67 m wide and 2.97 m high.
- **Proposal:** panel about 1.35 m wide and up to 1.5 m high, 2.2 m away, centred slightly below eye level. Text about 0.045 m high.
- In portrait there is no room beside the panel, so the pedestal model goes below the panel. In landscape it goes to the side. The layout picks one from the aspect ratio.

Longest texts the panel must hold without overflow:

| Text | Characters | Scenario |
|---|---|---|
| Phase title | 19 | Rescue |
| Instruction | 250 | Rescue |
| Question | 102 | Electrical |
| Answer | 148 | Electrical |
| Feedback | 151 | Electrical |

Each question has 4 answers. At 148 characters an answer needs about 3 lines, so buttons need variable height.

### 8.2 World reactions

| Scenario | Phases in the JSON | Main triggers |
|---|---|---|
| Ventilation | detect, assess, respond, restore, debrief | Fan stops in detect. Airflow returns after a correct `chk_restore_restart` |
| Electrical | detect, isolate, secure, repair, debrief | Sparks stop after a correct `chk_isolate_approach`. Lock and tag appear after a correct `chk_secure_loto` |
| Rescue | mobilise, approach, locate, evacuate, debrief | Team moves along the guide line at each phase. Critical checks are `chk_approach_entry` and `chk_evacuate_comms` |

The environment listens to the same base-class events as the UI, so the two stay independent.

### 8.3 Performance facts

- The Android quality level uses the Mobile URP asset: forward rendering, render scale 0.8, MSAA off, HDR on, SRP batcher on, at most 4 additional lights per object, no additional-light shadows.
- Scenario 1 already has about 21 real-time lights without shadows. The conveyor should add none.
- **Proposal:** at most 5 real-time lights in each new environment.

## 9. File list, risks and questions

### 9.1 Files

Paths under `Assets/Scripts` unless stated. Unity creates every `.meta` file.

| Milestone | New files | Changed files |
|---|---|---|
| M1 | `Scenarios/Shared/ScenarioManagerBase.cs`, `Scenarios/Launch/ScenarioLaunchRequest.cs`, `Scenarios/Launch/ScenarioModeBootstrap.cs`, `Assets/Editor/Scenarios/ScenarioModeSceneCreator.cs` | The three scenario managers, `ScenarioBackendReporter.cs`, `ScenarioReport.cs` if totals are stored there, `ScenarioSharedSelfTest.cs`, `MainMenuController.cs` |
| M1, made by the Unity menu | `Assets/Scenes/ScenarioMode.unity` | `ProjectSettings/EditorBuildSettings.asset` |
| M2 | In `Scenarios/UI/`: `ScenarioView.cs`, `ScenarioPanel3D.cs`, `ScenarioButton3D.cs`, `ScenarioLampRow.cs`, `ScenarioPedestal.cs`, `ScenarioInput.cs`, `ScenarioUiKit.cs`. In `Assets/Editor/Scenarios/`: `ScenarioViewPreview.cs`, `ScenarioMaterialCreator.cs` | `ScenarioManagerBase.cs` (remove OnGUI), `ScenarioModeBootstrap.cs` |
| M2, made by the Unity menu | Reference materials in `Assets/Resources/Scenarios/Materials/` | None |
| M3 | `Conveyor/CoalConveyor.cs`, `Assets/Editor/Conveyor/ConveyorSelfTest.cs` | `MineSimulationManager.cs` |
| M4 | In `Scenarios/Environments/`: `ScenarioEnvironmentBase.cs`, `MineTunnelBuilder.cs`, `VentilationEnvironment.cs`, `ElectricalEnvironment.cs`, `RescueEnvironment.cs` | `ScenarioModeBootstrap.cs` |
| M5 | `Scenarios/ScenarioQuality.cs`, `docs/VR_POLISH_REPORT.md` | New files from M2 to M4 |

A High or Low quality control in the main menu would need `MainMenuController.cs`, which may be edited in M1 only. M5 should put it in the ScenarioMode intro screen, or M1 should add it early.

### 9.2 Risks

| Risk | Effect | Plan |
|---|---|---|
| URP shaders missing from Android builds | Wrong or flat materials on the phone | Reference materials (section 2.4), then check on the phone |
| Reference materials change Scenarios 1 and 2 | Different look or frame rate | Compare both before and after |
| Belt space is tight | Clipping or a blocked route | Extent in section 3.4, tunable fields |
| Edits to a 6661-line manager | Breaks Scenario 1 | Only create, start, stop and the walking limit |
| New lights on top of 21 | Frame drops | No real-time lights on the belt |
| Moving parts batched as static | Belt does not move | Never parent under `staticRoot` |
| Android closes the app during a drill | Session looks unfinished | `BackendSync` already abandons it at next start |
| Draft safety content | Wrong training message | Keep `reviewed` false and show the draft label |

### 9.3 Open questions

1. **Exit direction.** Is the junction and shaft (+Z) the exit you mean? If you meant the intake behind the start, the belt changes side and direction.
2. **Belt extent.** Is z 8.0 to 24.5 acceptable, or should a full-length belt be tried by moving existing objects, which the plan forbids today?
3. **Walking limit.** May the right limit be narrowed to x 0.85 beside the belt?
4. **Belt stop moment.** First creak, main fall or power loss? This is for the guide.
5. **Reference materials.** May M2 add them, knowing that Scenarios 1 and 2 may look different on the phone?
6. **Score format.** Is earned / total points (5 / 7) right for the dashboard?
7. **Movement.** Fixed viewpoints per phase, or free walking, in the new scenarios?
8. **Orientation.** Lock ScenarioMode to portrait like the menu and Scenario 2? Proposed: yes.
9. **Menu.** Is a second dialog with a "MORE DRILLS" button acceptable?
10. **Dashboard names.** Should S03 to S05 be added to the web dashboard as a separate task?

### 9.4 Not verified

- Nothing was compiled or run in Unity for this document.
- The APK check covers one build from 22 December. A newer build could differ.
- Positions come from constants and code, not from measuring the running scene. Rock relief and random rubble can shift edges slightly.

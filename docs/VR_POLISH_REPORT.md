# VR polish: final report (M0 to M5)

Written on 29 December 2026, for branch `feature/vr-ui-polish`.

**What is proven and what is not.** Claude could not run Unity or a phone. The code was compiled with Unity's own compiler for the Editor and for Android. The self-tests for the environments and for the conveyor logic were also run outside Unity, with stand-in classes. Frame rate, memory on the phone, sound and the final look are **not measured**. Sections 4 and 8 say what you must measure.

## 1. What was built

| Milestone | Result | Commits |
|---|---|---|
| M0 | Design document `docs/VR_POLISH_DESIGN.md` | `fd1b76b` |
| M1 | One shared flow for Scenarios 03 to 05, weighted scores sent to the backend, "MORE DRILLS" in the main menu, scene `ScenarioMode`, URP shaders always included in builds | `816e1e3`, `0c39fb3`, `005707b`, `37fb451`, `729b152` |
| M2 | 3D panel with answer buttons, phase lamps, pedestal with a model, look and tap input, shuffled answers, screen preview menu | `42b96b2`, `7cdc912`, `4f11ed6`, `82b4b29`, `4e9e063` |
| M3 | Coal conveyor in Scenario 1 with pooled coal, sound, dust and emergency stop | `2d41244`, `a425aad`, `77b0dcd` |
| M4 | Mine environments for ventilation, electrical and rescue that react to phases and answers | `1f0ee18`, `09b6493`, `9a17f7b`, `ebfb4b3`, `b52a228` |
| M5 | Fewer draw calls, High and Low quality, 60 fps request, leak checks, this report | see `git log` for "(M5)" |

### M5 in detail

- **Frame rate.** ScenarioMode never asked for 60 fps, and Android gives 30 by default. It now asks for 60 and keeps the screen on, as Scenarios 1 and 2 already did.
- **Rescue.** Each worker was 9 separate parts. Now each worker is one skinned mesh, so the team of four and the casualty need 5 draw calls instead of 45.
- **Panel.** The four frame bolts are one mesh. The glow of a dark phase lamp is not drawn.
- **Waste removed.** A floor texture that was never shown is no longer built, glows share one texture, and hanging tapes are not recalculated in still air.
- **Already in place from M4.** Static parts are joined to one mesh per material and tunnel stretch. No light in the new drills casts shadows, and post-processing is off.

## 2. Quality: High or Low

| | High | Low |
|---|---|---|
| Dust in the drills | 110 particles | 55 |
| Sparks per burst | 22 | 11 |
| Coal lumps on the conveyor | 90, with 80 faces each | 45, with 20 faces each |
| Conveyor dust | full | half |
| Tunnel walls, loose rocks, round parts | full detail | coarser, half the loose rocks |

Text, lamps, signs, questions and scoring are the same in both.

**Default:** Low on a phone, High in the Editor and on a PC. The S24 FE may manage High. Measure both, then choose.

**How to switch:**

- **On the phone:** open any of Scenarios 03 to 05 and tap **QUALITY** on the first screen, before START. The mine is rebuilt at once and the choice is saved on the phone.
- **In the Editor:** menu `CoalMineVR > VR > Quality > Low` or `High`.
- **Scenario 1** has no button of its own. It uses the saved choice the next time it is opened.
- **To change the default or the amounts:** `Assets/Scripts/Scenarios/ScenarioQuality.cs` (`DefaultLevel`, `Amount`, `Sides`).

## 3. Performance targets and estimates

Targets from the plan: stable 60 fps on the S24 FE (16.7 ms per frame), about 150 draw calls and 300,000 triangles or fewer in view, few real-time lights, no per-frame garbage from new code.

Highest estimate over all viewpoints and 12 looking directions, with the panel open, in portrait:

| Drill | Draw calls High | Draw calls Low | Triangles High | Triangles Low | Lights |
|---|---|---|---|---|---|
| Ventilation | 121 | 121 | 63,585 | 45,078 | 6 |
| Electrical | 124 | 123 | 76,461 | 52,897 | 8 |
| Rescue | 129 | 128 | 102,533 | 70,536 | 7 |

Before M5, Rescue needed up to 176 looking straight ahead. These are counts from the built objects, not from a graphics card. Unity adds a few draws of its own.

- **Low saves triangles, coal and dust, not draw calls in the drills.** If a drill is slow because of draw calls, Low will not help much.
- **Lights.** Counts include the panel lights. URP uses at most 4 extra lights per object on Android.
- **Stereo.** The app does not render stereo. Android loads only ARCore, and each scenario draws one camera. For a two-eye headset, draw calls and triangles would double unless single-pass instanced rendering is used.
- **Scenario 1** was not estimated. It has about 21 real-time lights that existed before this work. The conveyor adds no light and up to 90 lumps, each its own draw call (45 in Low).

## 4. What to measure in the Editor

1. **Quality of the numbers.** Use the Game view at 1080 x 2340. The PC is much faster than the phone, so only draw calls, triangles, garbage and leaks matter here, not fps.
2. **Draw calls and triangles.** Open `Window > Analysis > Frame Debugger` in each phase of Rescue. Good: about 150 or fewer events. The Statistics button in the Game view shows triangles. Good: under 300,000.
3. **Garbage.** Open `Window > Analysis > Profiler`, module CPU Usage, view Hierarchy. Sort by `GC Alloc` while a question is open and you do nothing. Good: `ScenarioView.Update`, `ScenarioView.LateUpdate` and `CoalConveyor.Update` show 0 B. Opening a new screen may allocate for a moment.
4. **Leaks.**
   1. Turn on `CoalMineVR > VR > Watch for Leaks in Play`.
   2. Open the `MainMenu` scene and press Play. Wait 3 seconds for the first line in the Console.
   3. Open Scenario 05, tap START, answer one question, then leave to the main menu. Wait 3 seconds. Do this three times.
   4. Do the same with Scenarios 03 and 04, and with Scenario 01 while the conveyor runs.
   5. Good: from the third menu visit on, each line ends with "Nothing more than last time". A yellow line with "MORE than last time" names what stayed. When you change to another scenario, one yellow line can be a one-time item. A leak grows on **every** visit.

   These visits record real training sessions, as any drill does. Use a test trainee.

## 5. Cleanup review

- Every drill was built and removed three times, in both quality levels, outside Unity. No mesh, material, texture, sound or object was left.
- The conveyor destroys its own meshes, materials, textures and sound when it is removed and when its size changes. This was read in the code and not run. The leak watcher covers it.
- **Not fixed:** Scenario 1 joins its static tunnel with Unity's `StaticBatchingUtility`. Unity owns those joined meshes and frees them when the next scene loads. The code is in `MineSimulationManager.cs`, which M5 may not change.

## 6. Tuning fields

| What | Where |
|---|---|
| Belt speed, spawn rate, maximum pieces, belt width, height, side offset, piece size, run at start, start and stop ramp, sound volume | Scene `VRMode`, object with `MineSimulationManager`, heading **Coal Conveyor**. Changes work during Play |
| Look sensitivity, gyro, scenario used when the scene is opened directly | Scene `ScenarioMode`, object `ScenarioMode`, component `ScenarioModeBootstrap` |
| High and Low amounts, default level | `Scenarios/ScenarioQuality.cs` |
| Haze, fog, alarm volume, time to watch the mine after an answer | Constants at the top of `Scenarios/Environments/ScenarioEnvironment.cs` |
| What the mine shows in each phase and after each answer | `Scenarios/Environments/ScenarioStory.cs` |
| Rescue team places | `Scenarios/Environments/RescueFormation.cs` |
| Panel and camera timing | Constants at the top of `Scenarios/UI/ScenarioView.cs` |
| How far you can look, gyro strength while reading | Constants at the top of `Scenarios/UI/ScenarioInput.cs` |
| Colors | `Scenarios/UI/ScenarioUiKit.cs` |
| Questions, answers, points, pass mark | `Assets/Resources/Scenarios/*.json`. Change only with the guide |

Paths without `Assets` start at `Assets/Scripts`.

## 7. Menus

All are under `CoalMineVR > VR`. Stop Play before running a test. The last Console line of each test must say that all checks passed.

| Menu | Purpose |
|---|---|
| `Run Conveyor Self-Test` | Coal spacing, pool, belt speed and ramps, extreme settings, Low quality. 17 checks |
| `Scenarios > Run Environment Self-Test` | Story rules, draw calls and triangles in view, garbage, closed panel, panel space, rescue walk, cleanup, three visits, both quality levels. 50 checks. Unity may not respond for a while |
| `Scenarios > Run Shared Self-Test` | Shared flow, scores and storage |
| `Scenarios > Run Ventilation / Electrical / Rescue Self-Test` | Content rules of each drill |
| `Scenarios > Preview UI Screens` | All panel screens. "Check all text" finds text that does not fit |
| `Scenarios > Preview Environments` | The mine at each viewpoint and after each answer, now with a Quality choice |
| `Scenarios > Create ScenarioMode Scene` | Makes the scene again if it is missing |
| `Quality > Low / High` | Quality level in the Editor |
| `Watch for Leaks in Play` | See section 4 |
| `Ensure Shaders Included` | Run once if materials look wrong in a build |

The garbage check allows a few allocations, because the Editor makes some of its own. It fails only when there is one or more per frame. If it fails, confirm it with the Profiler in Play.

## 8. Phone test on the S24 FE

### Build

1. Commit your work, then open `File > Build Profiles` and choose Android.
2. Check that `MainMenu`, `ARMode`, `VRMode`, `BlastingMode` and `ScenarioMode` are ticked.
3. For measuring, tick **Development Build** and **Autoconnect Profiler**. Connect the phone by USB with USB debugging on, then use **Build And Run**.
4. For judging how smooth it feels, make a second build without those two options. A development build is slower.
5. Charge the phone above 50 %, let it cool down, and turn off power saving.

### Test

Tick each line. "Good" is what you should see.

| # | What to do | Good |
|---|---|---|
| 1 | Main menu, open the VR drills, tap **MORE DRILLS** | Scenarios 03, 04 and 05 are listed |
| 2 | Start **Scenario 05** | The mine appears with correct colors, nothing pink, black or white. The panel says "Draft content - pending safety review" |
| 3 | Look at the first screen | **QUALITY: LOW** stands beside START, and both texts fit |
| 4 | Turn the phone, then drag a finger | The view follows without jumps and does not make you dizzy |
| 5 | Tap **START**, play all five phases with correct answers | Four team members walk, and a fifth person rests as the casualty. All bodies are whole: no torn, stretched or missing arms, legs or helmets. The leader holds the gas detector |
| 6 | Look at the Profiler during the walk | Frames stay at or under 16.7 ms. Note the highest value |
| 7 | Play Scenario 05 again and choose a wrong answer to a critical question (Safe Approach or Rescue and Evacuate) | Alarm lamps, thicker haze, closed route, then the correct action is explained. Nothing graphic, no fast flashing |
| 8 | Leave, start Scenario 05 again, tap **QUALITY** | The panel closes, the mine is rebuilt after a short pause, and the button says **HIGH** |
| 9 | Repeat step 5 and 6 in High | If it stays at 60 fps, keep High. If not, go back to Low |
| 10 | Close the app fully and open Scenario 05 | Your quality choice is still there |
| 11 | Play **Scenario 03** | The fan slows and stops, haze builds, the panel stays readable. After the correct restore answer the fan and the air return |
| 12 | Play **Scenario 04** | Sparks stop after isolation. The lock and tag appear after the lock-out answer. The electrician works only after that |
| 13 | Play **Scenario 01**, Standard mode | The conveyor runs on the right with coal lying on the belt. It stops at the roof fall. You can still walk the whole route |
| 14 | Scenario 01 with the floor marker, if you use it | The conveyor moves together with the mine |
| 15 | Enter and leave each scenario three times | No crash, no slower loading, no sound that keeps playing |
| 16 | Play Scenario 05 for 10 minutes without a break | Still smooth, and the phone is warm but not hot |
| 17 | Finish one drill online | The result appears on the dashboard with the right score |

### Numbers to write down

For Scenario 05 in the busiest phase, in Low and in High, and for Scenario 01 beside the conveyor:

- **CPU:** main thread and render thread time per frame. `WaitForTargetFPS` is idle time, so leave it out.
- **GPU:** time per frame, if the Profiler shows it on this phone.
- **Rendering module:** draw calls, SetPass calls and triangles.
- **Memory module:** total memory after the first and after the third visit. Good: about the same.

### If it is slow

1. Rescue slow, CPU time high: write down draw calls and SetPass calls first. Low will help only a little.
2. Any drill slow, GPU time high: lower the render scale of `Mobile_RPAsset` in the Inspector from 0.8 to 0.7. This also changes Scenarios 1 and 2.
3. Only Scenario 01 slow: choose Low, then reduce **Maximum Pieces**.

## 9. Known limitations

- Nothing was profiled. All performance numbers in section 3 are estimates.
- People and machines are simple shapes. The people have no faces, on purpose.
- Scenarios 03 to 05 use fixed viewpoints. You cannot walk freely.
- Quality can be changed only on the first screen of Scenarios 03 to 05, and not in the main menu. The menu file could be edited in M1 only.
- Changing quality rebuilds the mine, so the screen can stand still for a moment.
- The web dashboard may show Scenarios 03 to 05 by code. New names there are a separate task.
- The three drills show no gas values, voltages, times or distances, because none are confirmed.

## 10. Needs sign-off by the guide

All content is still a draft. `reviewed` is `false` in all scenario files and the draft label is visible. **Do not use the drills for real training before sign-off.**

1. **All texts with "[confirm with guide]"**: the instruction of each phase and the "incorrect" feedback of each question, 10 in each of `vent_failure.json`, `electrical_fault.json` and `rescue_team.json`. The questions, correct answers, critical flags and the pass mark of 75 % need the same check.
2. **Conveyor stop.** It stops at the main roof fall, not at the first warning. Is that right?
3. **Rescue team.** Number of members, their order, places and equipment, and the use of the guide line.
4. **Rescue casualty.** How the casualty rests, and when the stretcher is used.
5. **Electrical.** Where the electrician stands and when they go to the cable.
6. **Electrical.** The board with LIVE, FAULT and ISOLATED, and the lock and tag on the isolator.
7. **Ventilation.** When haze builds up, and when air returns after the restart.
8. **Consequences.** Alarm, thicker haze and closed route after a wrong critical answer.

When the guide has approved a file, correct the texts, remove the "[confirm with guide]" notes, and only then set `reviewed` to `true`.

# CoalMineVR - VR Polish Master Plan

This file is the instruction set for Claude Code. Work on ONE milestone per session, the one the user names. Finish it, report, and stop.

## 1. Project facts

- Unity 6000.5.10f1, URP 17.5, C# 9, IL2CPP, Android ARM64, new Input System only, TextMeshPro. Test phone: Samsung Galaxy S24 FE.
- Scenes: MainMenu 0, ARMode 1, VRMode 2, BlastingMode 3.
- Existing VR scenarios: MineSimulationManager.cs (Scenario 1, with SmokeMazeController.cs) and BlastingSimulationManager.cs (Scenario 2).
- New scenarios, logic only so far: vent_failure (S03_VENT_FAILURE), electrical_fault (S04_ELECTRICAL), rescue_team (S05_RESCUE). Their managers show placeholder OnGUI and are not attached to any scene or menu.
- Shared logic: Assets/Scripts/Scenarios/Shared/.

## 2. Goal

1. One advanced, professional 3D interface that drives all three new scenarios.
2. A playable 3D mine environment for each new scenario, reachable from the main menu.
3. A realistic moving coal conveyor on the right side of the tunnel in Scenario 1, running toward the exit.

The result should look like a finished training product, and it must hold a stable frame rate on the test phone.

## 3. Rules for every milestone

Git
- Branch: feature/vr-ui-polish. Commit with explicit paths only. Never use git add . or git add -A. Never push.
- Never stage .vscode/, OpenXR Package Settings.asset, Changes_After_Dec12_2026.md or DIPEX_2027_Project_Dossier.md.
- Never write .meta files, .unity scenes, .prefab files or .asset files by hand. Unity creates .meta files. If a scene is needed, write an Editor menu script that creates it.

Files
- Do not touch: ImageTargetHandler.cs, Assets/Scripts/ArInspection/, BackendSync.cs, BlastingSimulationManager.cs, Assets/Resources/Geology, Assets/Resources/MineHardware (loading models from these two folders is allowed; changing them is not).
- MineSimulationManager.cs may be edited in M3 only. MainMenuController.cs may be edited in M1 only. Keep both edits small and additive.
- Read a file before editing it. Use only APIs and signatures you have actually read.

Code
- No UnityEngine.Input. No FindObjectOfType or FindFirstObjectByType (use FindAnyObjectByType if a lookup is unavoidable). No UnityEditor in runtime code.
- No new packages and no asset downloads. Use existing project assets, or meshes, textures and sounds generated in code.
- Shaders used only from code can be stripped from Android builds, which shows as pink or invisible objects. Follow whatever approach the existing managers use for materials. If a shader has no guaranteed reference in the build, say so in the report.
- Destroy every runtime-created Mesh, Material, Texture and AudioClip in OnDestroy. No per-frame allocations in Update.

Safety content
- Do not invent regulation numbers, gas limits, voltages, times or distances. Keep "[confirm with guide]" in the data, keep reviewed false, and show a small "Draft content - pending safety review" label in the UI while reviewed is false.
- Do not change question wording, correct answers or critical flags without asking.

Honesty
- You cannot run Unity. Never say something works or looks good. Say what you checked statically and list exactly what the user must check in the Editor and on the phone.

## 4. Milestones

### M0 - Study and design (no code)

Read: MineSimulationManager.cs (in sections if long), SmokeMazeController.cs, the camera, input and UI parts of BlastingSimulationManager.cs, MainMenuController.cs, the three scenario managers, and Assets/Scripts/Scenarios/Shared/. List the models in MineHardware and Geology by file name.

Write docs/VR_POLISH_DESIGN.md containing:
- How the existing VR scenarios handle camera, movement and selection (tap, gaze, controller), with method names. The new UI must use the same input.
- Existing visual style: colors, fonts, panel construction, material and shader creation.
- Tunnel geometry in Scenario 1: axis, width, height, floor level, which direction is the exit, which side is the trainee's right when facing the exit, and every object, waypoint, trigger or walking route on that side.
- How Scenario 1 changes state in an emergency, and where a belt stop could be called.
- How MainMenu launches scenarios, and what CMVR_LastScenario stores.
- Which existing models can be reused, and where.
- A file list for M1 to M5, plus risks and open questions.

Commit the design doc. Stop for review.

### M1 - Make the scenarios playable and fix reporting

- Launch flow: a static ScenarioLaunchRequest holds the chosen scenario id. One new scene, ScenarioMode, hosts all three scenarios. A bootstrap component reads the request and adds the right manager. Follow the existing launch pattern if it is better suited, and say why.
- Editor menu "CoalMineVR/VR/Scenarios/Create ScenarioMode Scene": creates and saves the scene and appends it to Build Settings without changing the order of the existing scenes. Safe to run twice.
- Main menu: three new scenario entries in the existing style.
- Back or exit returns to the main menu and calls the abandon path if unfinished.
- Reporting fix in ScenarioBackendReporter: it currently sends passMark 0 and a generic summary. Send the definition's real passMark and a scenario-specific summary. Read how the dashboard payload uses score and total before changing them, and make sure the score sent agrees with the weighted percentage used for pass or fail.
- Self-test gap: in the scenario self-tests, one wrong critical answer also drops the score below 75 percent, so the test does not prove the critical rule by itself. Add a shared self-test case where the percentage is above passMark and one critical answer is wrong, and assert that it fails.
- Separate presentation from logic: managers expose events and methods (phase started, check shown, answer submitted, feedback, finished) so a view can drive them. Move the duplicated flow of the three managers into one shared base class if they are near-identical. Keep the public class names.

### M2 - Shared 3D interface

Create Assets/Scripts/Scenarios/UI/. One view drives all three scenarios from ScenarioDefinition data.

Look
- Industrial control-room style: dark graphite panels, safety amber as the main accent, green for correct, red for critical, off-white text. Match existing scenario fonts.
- Do not rely on color alone: pair every state with an icon or word.

3D presentation
- World-space panels built as real objects: a beveled metal frame mesh with thickness, corner bolts, an inset screen, and a soft shadow or glow behind it.
- Depth layers: frame, background, text and buttons sit at different depths so that parallax is visible when the head or camera moves.
- Answer buttons are 3D: they rise on hover, press in on selection, then turn to a correct or incorrect state.
- A rotating 3D model on a small lit pedestal beside the panel, chosen per phase, for example a fan, a cable and isolator, a gas detector, a breathing apparatus or a stretcher. Use existing models first, otherwise detailed code-built meshes.
- Phase progress shown as a row of 3D lamps that light up in order.

Screens
- Intro (title, objective, start), phase instruction, question with 3 to 4 answers, feedback, critical-error warning, results.
- Results: pass or fail, score, time, each check with correct or incorrect, critical mistakes listed first with the correct action, then Retry and Main Menu.

Motion and comfort
- Short eased transitions (about 0.2 to 0.4 seconds). Panels fade and slide in depth. No camera shake, no rapid flashing.
- Panels stay fixed in the world at a comfortable reading distance and never sit inside walls. Include a recenter action if the camera can turn away.
- Large targets, readable text, automatic wrapping, no text overflow with the longest string in the three JSON files.

Remove the placeholder OnGUI once the view replaces it. Add an Editor menu that previews every screen with sample data.

### M3 - Conveyor belt in Scenario 1

Position
- Right side of the tunnel when facing the exit, running along the tunnel axis, with coal moving toward the exit. Follow the tunnel if it bends.
- It must not block the walking route, evacuation route, waypoints, hazards, interactables or signs. If space is tight, narrow the belt; do not move existing objects.

Structure
- Put the belt in one helper component, Assets/Scripts/Conveyor/CoalConveyor.cs. MineSimulationManager.cs only creates it, passes the tunnel dimensions, and starts or stops it. Expose the settings as serialized fields on the manager so they can be tuned there.

Belt
- Troughed belt surface, return belt below, head and tail drums, sets of three angled idler rollers, return rollers, side frames, legs at regular spacing, a pull-cord along the walkway side, and guards at the drums.
- Belt texture scroll must equal belt speed in meters per second. Rollers and drums turn at angular speed = belt speed / radius, in the correct direction.
- Belt texture generated in code, with wear, dust and splice marks so that motion is visible. The scroll must wrap without a jump.

Coal
- 6 to 10 irregular lump meshes generated once and shared, with random rotation, scale and shade. Dark, slightly glossy material. Also a thin bed of fine coal that scrolls with the belt, so it looks loaded.
- Object pool. Pieces are kinematic: position comes from distance travelled along the belt. No Rigidbody and no per-piece Update; one loop moves everything.
- Seat each piece on the trough surface using its own bounds, so it neither floats nor clips.
- Assign lanes and minimum spacing from piece size, so pieces never overlap. If the spawn rate is too high for the speed, delay the spawn and never overlap.
- At the exit end, pieces drop into a chute or pass out of sight, then return to the pool. They must not vanish in view. The object count stays constant. Pre-fill the belt at start.

Inspector fields with ranges and tooltips: belt speed, spawn rate, maximum pieces, belt width, height, side offset, piece size range, run at start, start and stop ramp time, sound volume. Changes during Play must take effect.

Behavior
- StartBelt(), StopBelt() and EmergencyStop(), with smooth ramps applied to belt, rollers, coal and sound together.
- Stop the belt when the scenario enters its emergency state, using the hook found in M0. Mark this with a comment for the guide to confirm.

Atmosphere
- Looping 3D motor and roller sound generated in code unless a suitable clip exists. Pitch follows speed. Respect any existing mute setting.
- Light coal dust at the loading and discharge ends. Lamps consistent with the tunnel lighting; use emissive fittings with very few real-time lights.

Add Editor menu "CoalMineVR/VR/Run Conveyor Self-Test": minimum spacing holds over a long simulated run, pool count is constant, every piece is recycled, roller speed matches belt speed, and extreme speed and spawn settings are safe.

### M4 - Environments for the three scenarios

Shared base: a tunnel builder reusing the Scenario 1 look (rock walls, supports, rails or floor, cables, lamps, fog). Do not copy large blocks of code from MineSimulationManager; write a small reusable builder.

The world must react to phases and answers:
- Ventilation: large fan with spinning blades and duct. The fan slows and stops, its sound fades, hanging cloth and dust go still, haze builds, warning lamps start. After the correct restore answer, airflow returns.
- Electrical: trailing cable trapped under a machine or fallen rock, occasional sparks, tripped panel lamp, isolator switch with lock and tag. After the correct isolate and lock-out answers, sparks stop, lamps change and the lock and tag appear.
- Rescue: fresh-air base, team members with breathing apparatus, gas detector, damaged roadway, casualty and stretcher. The team moves along a guide line as phases advance. No blood or graphic injury.

A wrong critical answer shows a clear, non-graphic consequence such as alarm lamps, thicker haze or a locked route, then explains the correct action.

### M5 - Performance and final check

- Targets: stable 60 fps on the S24 FE; about 150 draw calls and 300k triangles or fewer in view; few real-time lights; no per-frame garbage from new code. If the app renders stereo, account for both eyes.
- Share materials, combine static meshes, and avoid heavy transparent overdraw and post-processing.
- Quality setting (High or Low) that reduces dust, coal count and model detail.
- Check object cleanup when leaving and re-entering each scenario three times.
- Write docs/VR_POLISH_REPORT.md: features, tuning fields, tests, known limits, and a phone test checklist.

## 5. Report at the end of each milestone

1. Files created or changed, with commit hashes.
2. What was checked statically.
3. Exact Unity steps for the user: menus to run, what to look at, what a good result looks like.
4. .meta or scene files the user must commit after Unity creates them, with the exact git add command.
5. Anything uncertain or skipped.

Then stop.

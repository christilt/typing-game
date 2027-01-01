# AGENTS.md — Typing Game

Unity 6 project. This file is read by coding agents. Keep it short and factual; when you learn something the hard way, add one line here.

## Layout

- This repo root is the git root. The **Unity project root is `TypingGame/`**.
- Game code is in `TypingGame/Assets/`. Gameplay code has no namespace; only PlayMode tests use `TypingGame.Tests.PlayMode`.
- Levels: scenes in `TypingGame/Assets/Scenes/_Levels/` (`Early1`, `Mid1`, `Later1`) with their `*Settings.asset` (`LevelSettingsSO`) files alongside.
- Entry flow: `Assets/_Start.unity` → `Startup.cs` → `MainMenu` → level scenes. Build scenes are listed in `ProjectSettings/EditorBuildSettings.asset`.
- Edit only `TypingGame/Assets`, `TypingGame/Packages`, `TypingGame/ProjectSettings`. Never edit `Library/`, `Temp/`, `Logs/`, `obj/`, `*.csproj`, `*.slnx` (generated or git-ignored).
- Always keep `.meta` files with their assets: adding, moving or deleting a file under `Assets/` means doing the same for its `.meta` in the same change.
- Third-party code is vendored in `Assets/_Libraries` (DOTween, TextMesh Pro) and `Assets/AstarPathfindingProject`. Do not modify it unless the task is about it.
- `docs/gameplay.md` — gameplay primer (what the game is, controls, rules, menus, state machines, data locations). Read it before playing the game or judging whether observed behaviour is a bug.
- `docs/playtesting.md` — how to drive and observe the game in Play Mode with `unity`/`script eval` (probes, input limits, save data, known traps). Read it before playtesting.

## Architecture notes

- Managers in `Assets/_Managers` derive from `Singleton<T>` (`GameplayManager`, `GoalManager`, `StatsManager`, `SaveDataManager`, `SoundManager`, `UnitManager`, ...); `PersistentSingleton<T>` for cross-scene ones.
- Balance data lives in ScriptableObjects in `Assets/Settings` (`DifficultySO`, `LevelSettingsSO` including its difficulty overrides, `CharacterSetSO`). Prefer editing SO values/assets over hardcoding constants.
- Units, enemies and collectables are in `Assets/Units`; collectable effects are `CollectableEffect` subclasses under `Assets/Units/Collectable/Effects`.
- UI is in `Assets/UI` (TextMeshPro, DOTween transitions, `TextInterpolator` subclasses).
- Menu pages (`Assets/UI/MenuPage.cs`) own EventSystem selection: `Disable()` clears selection and marks the page `IsDisabling` so outgoing controls can’t be submitted or restored during transitions; transition completion only selects if the page is active and has no valid selection inside it. Keep this ownership when adding/changing menu pages.
- Gameplay typing input is the legacy `UnityEngine.UI.InputField` on the Player prefab, driven by `PlayerTypingMovement` (UI/menu text uses `TMP_InputField`). All EventSystems in build scenes use `InputSystemUIInputModule`. Attack/pause use Input Actions from `Assets/Player/PlayerInput.inputactions`; its generated wrapper `PlayerInput.cs` must not be hand-edited. A few legacy `UnityEngine.Input` calls remain in `GameTextInput.cs` for sound gating only.
- Project Settings → Active Input Handling is **Both**. Gameplay input must use the Input System: Unity Pipeline's simulated input cannot drive legacy `UnityEngine.Input`.

## Verify (do this before saying you are done)

The `unity` CLI (`com.unity.pipeline` 1.2.0) drives a running Unity Editor. **Run it from `TypingGame/`** (or pass `--project-path TypingGame`). Before the first call, read `TypingGame/.github/skills/unity-pipeline/SKILL.md` for commands and exit codes; do not guess flags.

1. The Unity Editor for `TypingGame/` must be open. `unity pipeline editors --json` → check `projectPath` and `safeMode`; if `safeMode.detected` is true, stop and tell the user.
2. `unity command editor set_auto_tick --enabled true` keeps the Editor updating while unfocused. Put it back to its previous value when finished.
3. Compile: `unity command script recompile --wait`. Fix compile errors before anything else.
4. Tests: `unity command test run --mode playmode --async-tests true --wait` (tests live in `Assets/Tests/PlayMode`, assembly `TypingGame.Tests.PlayMode`). Use `--filter <name>` for a quick loop.
5. Console: `unity command console status` must report zero errors; `unity command console get --level error` to read any.
6. Play Mode: `unity command editor.playmode start`, then drive/inspect with `unity command console get`, `unity command capture game_view --output-path Screenshots/<name>.png`, and `unity command editor.playmode stop` when done. `script eval` code belongs in files outside `Assets/` (e.g. `AgentScripts/`).
7. Leave nothing ad hoc in `Assets/`. Agent scratch files and screenshots go in `AgentScripts/` and `Screenshots/` outside `Assets/`.

## Gotchas

- **Tilemap serialization:** `Assets/Tests/PlayMode/LevelTilemapTests.cs` loads every level at runtime and asserts per-tilemap count, bounds and hash. If a level layout is changed on purpose, re-save the scene/prefab in the current Unity version and update the expected values deliberately; report old → new values.
- `[MethodReload]` can hot-swap a method body in Play Mode for quick balance tweaks; the method must be tagged and recompiled *before* entering Play Mode (see the `unity-pipeline` skill).
- A `dotnet build` or Visual Studio build is not authoritative — Unity's compile (step 3) is.
- Do not commit unless asked.
- Commit messages start with the related Jira key when there is one, e.g. `TG-36: Make menu selection deterministic across page transitions`; omit the prefix only when no ticket applies.

## Definition of done

- Report files changed, commands run and their results (compile, tests, console), and any side effects (auto-tick state, Play Mode left running, files written outside `Assets/`).
- If gameplay balance or level data changed, say which SO, scene or prefab was touched.

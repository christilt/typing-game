# Playtesting playbook (driving the game from an agent)

How to start the game, drive it, and observe what is happening, using the `unity` CLI (Unity Pipeline).
Read [AGENTS.md](../AGENTS.md), [gameplay.md](gameplay.md) and
`TypingGame/.github/skills/unity-pipeline/SKILL.md` first. All `unity` commands run with workdir
`TypingGame/` of the repo; scratch probes, screenshots and logs go **outside the git repo**
(`%TEMP%\opencode\...` or a workspace folder), never in `Assets/`.

Verified 2026-12-30 on Unity 6000.7.1f1, `com.unity.pipeline` 1.2.0, Input System 1.19.x.

## Quick start

```powershell
# 0. Editor must be open on TypingGame/, status: ready, safeMode off. Open scene: _Start.
unity command editor status
unity command editor set_auto_tick --enabled true      # keep ticking while unfocused
unity command console status                          # note cursor + session

# 1. Enter Play Mode from _Start -> Startup loads MainMenu
unity command editor.playmode start
Start-Sleep -Seconds 6
unity command script eval --file "$env:TEMP\opencode\probe.cs" --timeout 120

# 2. Drive / observe, then clean up
unity command editor.playmode stop
unity command editor set_auto_tick --enabled false     # restore previous value (false)
unity command console status                          # expect 0 errors
git status --short                                    # no scratch files / no unintended changes
```

- Play Mode starts from the currently open scene. Leave `_Start` open (it bootstraps to `MainMenu`) or open
  a level scene; don't assume Play Mode starts in a gameplay scene.
- `unity command script eval` runs C# in the Editor / Play Mode. Use `--file <absolute path>` with a
  temp `.cs` file (top-level statements allowed, `await Task.Delay(ms)` works, return a string to print it).
  In PowerShell avoid quoting hell: write the file, pass `--file`.
- Play Mode probes must be written for the running state: wait for scenes/states with polling loops, and
  bound every wait with a timeout.

## Reaching gameplay (`Early1`)

From `_Start`, wait for `MainMenu`, then: NEW GAME -> NORMAL -> WORLD 1 -> LEVEL 1 -> wait for `Early1` and
`GameState.LevelIntroducing` -> `Hud.StartLevel()` -> wait for `LevelPlaying`.

Helper snippet (top of a probe file):

```csharp
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System.Threading.Tasks;

Button FindButton(string label)
{
    foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude))
    {
        var t = b.GetComponentInChildren<TMPro.TMP_Text>(true);
        if (t != null && t.text.Trim().ToLower() == label) return b;
    }
    return null;
}
async Task<bool> WaitFor(System.Func<bool> cond, int ms)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    while (!cond() && sw.ElapsedMilliseconds < ms) await Task.Delay(100);
    return cond();
}
```

```csharp
await WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu", 15000);
foreach (var lbl in new[] { "new game", "normal", "world 1" })
{
    await WaitFor(() => FindButton(lbl) != null, 8000);
    FindButton(lbl)?.onClick.Invoke();
    await Task.Delay(1300);                      // page transition
}
var lvl = FindButton("level 1");
ExecuteEvents.Execute(lvl.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
await WaitFor(() => SceneManager.GetActiveScene().name == "Early1", 15000);
await WaitFor(() => GameplayManager.Instance != null && GameplayManager.Instance.State == GameState.LevelIntroducing, 8000);
Object.FindAnyObjectByType<Hud>().StartLevel();
await WaitFor(() => GameplayManager.Instance.State == GameState.LevelPlaying, 8000);
```

Notes:
- Menu button labels are lowercase (`new game`, `normal`, `world 1`, `level 1`, `start`, `try again`,
  `resume`, `restart`, `main menu`, `next level`, `replay level`, `back`, `ok`, `quit`). The same label
  (`level 1`, `back`, ...) exists on several inactive pages; with `FindObjectsInactive.Exclude` only the
  active page's button is found. `level 1` is also the label on all three world pages.
- `Button.onClick.Invoke()` bypasses `interactable` - use it only to navigate enabled buttons. To test
  actual behaviour (including locked buttons) use `ExecuteEvents` (`pointerClickHandler` / `submitHandler`)
  or `runtime simulate_pointer` / `runtime simulate_key`.
- Enabling a page's first button happens in `MenuPage.OnEnable` after its transition; wait ~1.3 s between
  menu clicks (longer on first load).

## Driving input

### Mouse and keyboard via Unity Pipeline (`runtime`)

`unity command runtime simulate_pointer --x <px> --y <px> --action move|click` and
`unity command runtime simulate_key --key <InputSystemKey> --action down|up|press` generate **Input System**
events only (they cannot drive legacy `UnityEngine.Input`).

- Pointer coordinates are Game view pixels (1920x1080 in this project; origin bottom-left). For a uGUI
  button on a Screen Space - Camera canvas, get its centre with
  `RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, (RectTransform)button.transform.position)`.
- `simulate_key --key` requires Input System key names: use `DownArrow`/`UpArrow`, not `Down`/`Up`
  (unrecognised names error out). `simulate_pointer` on empty background prints
  `Nothing at (x,y) receives the click; only the Input System's mouse got it`; this is expected and still
  exercises `EventSystemMouseFocusLossPreventer` (a focus-restore log should follow).
- Verified working end-to-end: clicking menu buttons (`new game`, `normal`, `world 1`, `level 1`), the intro
  `START` button, and the lost page `TRY AGAIN`; `simulate_key --key Enter` on the intro (submits the
  selected START); `simulate_key --key Space` during `LevelPlaying` triggers a player attack when the bar is
  full (readiness drops to 0); `simulate_key --key Pause` toggles `LevelPlaying` <-> `LevelPausing`.
- When the Editor is unfocused, `Mouse.current` is null until a simulated pointer event arrives (and the
  Editor pauses on errors - see "Error Pause" below).
- The Game view window may be narrow; `unity command capture game_view --output-path <outside repo>.png`
  saves a screenshot (returns the real path).

### Gameplay typing (legacy `InputField`)

Typing is read from a legacy `UnityEngine.UI.InputField` on the Player (`PlayerTypingMovement`).
`runtime simulate_key` does **not** type into it (Input System only), and there is no Pipeline command for
legacy OS text input. Options in probes:

- Exercise one keystroke programmatically by setting the field text (fires `onValueChanged` exactly like
  typed text; `PlayerTypingMovement` reads the first char and clears the field):
  ```csharp
  var field = Player.Instance.GetComponentInChildren<UnityEngine.UI.InputField>(true);
  field.text = "a";          // use a key on an adjacent tile, see below
  ```
- Find which keys are valid from the player's current tile:
  ```csharp
  foreach (var n in KeyTiles.Instance.GetNeighboursOf(Player.Instance.transform.position))
      Debug.Log($"neighbour key='{n.Key}' at {n.Position}");
  ```
  (Key tiles are the walkable maze tiles; typing a key that isn't adjacent does nothing and logs a miss.)
- **Real hardware-keyboard typing must be checked by a human** with the Editor focused. Static reasoning:
  Active Input Handling = Both, so legacy `Input.GetKey`/IMGUI events still feed `InputField`. Do not
  "verify" typing by claiming simulated keys work.
- `runtime simulate_key` also does not edit `TMP_InputField` text (e.g. High Scores initials
  `GameTextInput`). For menu-flow probes, set `input.text = "xyz"` and call
  `HighScoresMenuPage.OnMenuHighScoreSubmit(input)`, or verify real typing manually.

### Direct state control (for targeted checks)

- Start gameplay: `Object.FindAnyObjectByType<Hud>().StartLevel()` (equivalent to clicking START).
- Kill the player: during `LevelPlaying` call `Player.Instance.HitEnemy(Object.FindAnyObjectByType<Enemy>())`.
  Death sequence takes ~2.5 s unscaled (time scale is 0.25 during it) -> `LevelLost`. Wait up to 25 s.
- Win the level: collect goals in a probe is impractical; for UI/flow checks you can call
  `GameplayManager.Instance.LevelWinning()` during `LevelPlaying` (brings up the win flow; **this writes
  `progress.bin`/`highscores.bin`** - back them up first).
- Unpause: `GameplayManager.Instance.LevelUnpausing()` or `Hud.Unpause()`; pause:
  `GameplayManager.Instance.LevelPausing()`.
- Navigate directly: `LoadSceneManager.Instance.StartLoad("Early1")` / `ReloadLevel()` /
  `StartLoad(SceneNames.MainMenu)`; wait for `GameplayManager.Instance.State == LevelIntroducing` (or the
  scene name) rather than a fixed sleep.

## Observing state

Log-based: the console shows `Game state changing to: <state>`, `Pausing`/`Unpausing`/`Slowing`,
`Loaded scene <name>; Unloaded Loading scene`, `Goal collected`, `Player attack`, etc.

Probe-based (recommended; see `dump_state.cs`-style helper):

```csharp
var sb = new System.Text.StringBuilder();
sb.AppendLine("scene=" + SceneManager.GetActiveScene().name);
sb.AppendLine("state=" + (GameplayManager.Instance != null ? GameplayManager.Instance.State.ToString() : "no GM"));
sb.AppendLine("playerState=" + (Player.Instance != null ? Player.Instance.State.ToString() : "null") +
              " playerActive=" + (Player.Instance != null && Player.Instance.gameObject.activeInHierarchy));
sb.AppendLine("timeScale=" + Time.timeScale.ToString("0.00"));
var es = EventSystem.current;
sb.AppendLine("module=" + (es != null && es.currentInputModule != null ? es.currentInputModule.GetType().FullName : "null") +
              " selected=" + (es != null && es.currentSelectedGameObject != null ? es.currentSelectedGameObject.name : "<none>"));
foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Exclude))
    if (!string.IsNullOrEmpty(t.text)) sb.AppendLine($"text '{t.name}' = \"{t.text.Replace("\n", "\\n")}\"");
foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude))
    sb.AppendLine($"button '{b.name}' interactable={b.interactable} text='{b.GetComponentInChildren<TMPro.TMP_Text>(true)?.text}'");
return sb.ToString();
```

Timing expectations (approximate, on this machine): `_Start` -> MainMenu ~3-5 s; each menu page transition
~1.3 s; clicking a level button -> level scene `LevelIntroducing` ~1.5-5 s (Loading scene + fade); intro
`START` -> `LevelPlaying` ~1-1.5 s; HitEnemy -> `LevelLost` ~2.5-3 s unscaled (death animation at
timeScale 0.25, then a 2.5 s unscaled sequence).

## Console

- `unity command console status` gives current `cursor`, `session`, counts and groundTruth; it must end
  with `consoleErrors: 0`.
- `unity command console get --since <cursor> --since-session <session> --tail 300 --level log` returns
  entries after a point; parse the `entries: [...]` JSON (PowerShell: slice between `entries: ` and
  `cursor:`). `--level error` / `warn` filters.
- Recurring noise to ignore: `FPS` lines from `PerformanceLogger` (Editor often < 60 FPS), `PluginImporter`
  v1->v2 warnings for vendored DOTween/Astar DLLs, "There are no audio listeners in the scene" during
  transitions, `GameProgress loaded ...`.
- **Error Pause is enabled in this Editor**: any `LogError` pauses Play Mode immediately. If a probe seems
  to hang/freeze mid-flow, check `unity command editor status` for `playMode: paused` /
  `playerLoopTicking: false` and read `unity command console get --level error`; resume with
  `unity command editor.playmode pause` or stop Play Mode. DOTween caught exceptions are warnings and do
  not pause. A clean flow must never pause.
- `unity command console get --level log` without `--since` can return older entries; always scope with
  the cursor/session captured before the run. "Warning" entries also include benign Unity notices.

## Save data

Location: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\TypingGame\` (`progress.bin`, `highscores.bin`,
`PlayerPrefs`). They persist across Play Mode sessions and are **modified** by winning a level, opening the
high-scores page, or entering initials (`LevelCompleteMenuPage.OnEnable` saves progress; `HighScoresMenuPage`
writes a new high-score row when it opens; `SaveDataManager.Save` writes immediately).

Before a test that can complete a level: back up `progress.bin` and `highscores.bin` (copy aside in
`%TEMP%`), and restore them afterwards, or you will silently change which level buttons are unlocked and
the high-score table for later runs. Logs at start: `GameProgress loaded from ... progress.bin`.

## Known traps and non-bugs

- **Unfocused Editor / no mouse**: `Mouse.current` can be null; `EventSystemMouseFocusLossPreventer` now
  guards for it. Simulated pointer events create/activate the mouse device.
- **Time scale**: `LevelLoading`, `LevelIntroducing` and `LevelPausing` run at `Time.timeScale = 0`;
  `PlayerDying`/`LevelWinning` at 0.25. `await Task.Delay` is real time; `yield return null`/coroutines run
  per rendered frame regardless of time scale, but gameplay timers and DOTween default tweens slow/stop
  with time scale. UI tweens often use `SetUpdate(true)` (unscaled).
- **Player deactivated on death**: `Player.Instance` is still non-null; test `gameObject.activeInHierarchy`.
- **Intro START label blinks** (uGUI `Selected` animation alpha loop) - cosmetic, not a disappearing-button
  bug. Camera framing in levels can crop the maze edge at the intro - normal follow-camera framing.
- **Menu selection is transition-driven**: `MenuPage` selects its first item from the transition tween's
  `OnComplete`, so `EventSystem.current.currentSelectedGameObject` can legitimately be null during fade-in/out
  (~0.25-0.4 s). Wait for a non-null active selection rather than assuming synchronous selection after
  `OpenNext`/`SetActive`. Pages are nested and buttons share names (`UIGameButton`); inspect
  `activeInHierarchy` and the owning `MenuPage`, not just the object name or `activeSelf`.
- **Old scenes not in the build**: `Assets/Scenes/Test.unity`, `Assets/Scenes/Old/*`, `_Level.unity` are
  not in `EditorBuildSettings` and may still use the legacy `StandaloneInputModule`; don't use them for
  verification and don't "fix" them unless asked.
- **`FindObjectsByType<T>(FindObjectsInactive.Exclude)`** (the old `FindObjectsOfType` is obsolete in
  Unity 6); use `FindAnyObjectByType<T>()` for singletons.
- **Do not edit** `Assets/Player/PlayerInput.cs` (generated), vendor code under `Assets/_Libraries` /
  `Assets/AstarPathfindingProject`, `Library/`, `ProjectSettings` generated files. Unity re-saving
  `ProjectSettings/*.asset` with line-ending-only diffs is churn - restore with `git checkout -- <file>`,
  don't commit it.
- **Tests**: only PlayMode test assembly is `TypingGame.Tests.PlayMode` (`LevelTilemapTests`, asserts
  tilemap counts/bounds/hashes of every level). It cannot reference runtime game code (`Assembly-CSharp`),
  so don't add tests that use `GameplayManager`/`Player`/`MenuLevelButton` directly - use `script eval`
  probes instead. Changing a level's tilemap requires re-saving and updating expected hashes.

## Cleanup checklist

1. `unity command editor.playmode stop` (also restart Play Mode between independent runs to reset static
   singletons and scene state).
2. `unity command editor set_auto_tick --enabled false`.
3. Restore save files if a test modified them; restore line-ending-only `ProjectSettings` churn.
4. `unity command editor status` -> `status: ready`, `playMode: stopped`, `autoTick: false`.
5. `unity command console status` -> `consoleErrors: 0`.
6. `git status --short` in the repo -> only intended changes, no probes/screenshots/untracked files.
   Scratch files belong in `%TEMP%\opencode\...` or a workspace folder outside the repo.

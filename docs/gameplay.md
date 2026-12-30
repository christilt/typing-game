# Gameplay primer

Read this before playing the game, changing gameplay/balance data, or deciding whether something you
observe while playing is a bug. It describes **what the game is and how its loops work**.
For **how to drive and observe it in Play Mode**, see [playtesting.md](playtesting.md).

Verified against the code and assets on 2026-12-30 (Unity 6000.7.1f1). If you change behaviour, update this file.

## What the game is

A single-player 2D maze game with typing controls (Pac-Man-like): the player character moves through a
tile maze whose walkable tiles are each labelled with a key. You move by **typing the key of a tile next to
you**, collect all the fruit goals to clear the level, avoid ghosts that chase you, and use fruit/power-up
collectables (invincibility, eating ghosts, killing ghosts, slowing/quickening units) to survive.

- Three levels in the build: `Early1` ("World 1 - 1"), `Mid1` ("World 2 - 1"), `Later1` ("World 3 - 1").
  `Early1` -> `Mid1` -> `Later1`; `Later1` has no next level.
- All three are instances of `Assets/Scenes/_Levels/_Level.prefab`; per-level tuning lives in
  `Assets/Scenes/_Levels/Early1Settings.asset`, `Mid1Settings.asset`, `Later1Settings.asset`.
- Three difficulties: `Normal`, `Challenge`, `Extreme` (`Assets/Settings/Difficulties/*.asset`).

## Controls

| Input | Action | Notes |
|---|---|---|
| Letter keys | Move | Typing the key on an adjacent tile moves the player to that tile. Wrong key = no move (counts as a miss). The player's input is a legacy `UnityEngine.UI.InputField` on `Player.prefab`, driven by `Assets/Player/PlayerTypingMovement.cs`; the field is cleared after every keystroke. `Space` is reserved for attack and is ignored as a typing key. |
| `Space` | Attack | Input System action `AttackTrigger` (`Assets/Player/PlayerInput.inputactions`, `PlayerInputController`). Only works when the attack bar is full (`PlayerAttackManager`); spawns a short-lived `PlayerAttack` that destroys a ghost it touches. Availability depends on difficulty/level: Normal starts full, Challenge starts empty (fills via streaks/bursts), Extreme has no attack. |
| `Pause` (Pause/Break key) | Pause / unpause | Input System action `PauseTrigger`. Only valid while `LevelPlaying` (to pause) or `LevelPausing` (to unpause). |
| Arrow keys / Enter / mouse | Menus | Standard uGUI: mouse click, or arrow keys to move selection and Enter/Space to submit. All build scenes use `InputSystemUIInputModule`. |

There is no WASD/arrow-key movement for the player character.

## Rules and objects

- **Win:** collect every goal collectable. Goals are fruit prefabs (`Collectable_Goal_*`: Apple, Banana,
  Berries, Cherries, Pear, Strawberry) carrying `CollectableIsGoal`. Each registers with `GoalManager` at
  `Start`; collecting the last one calls `GameplayManager.LevelWinning()` -> `LevelWinning` -> `LevelWon`.
- **Lose:** a ghost touches the player while the player is in `Normal` state -> `PlayerDying` -> slowed
  death animation -> `LevelLost` (lost page, "TRY AGAIN"). There is no lives count: one hit ends the run.
- **Ghosts** (`Assets/Units/Enemy/Ghost_*.prefab`, Blue/Pink/Red/Yellow; `Enemy` + `UnitMovement` +
  `UnitBrain`): roam the maze; when the player enters their field-of-vision collider they chase the player
  using A* pathfinding. With the player `Invincible` a touch does nothing; with the player `Greedy` (or via
  a `KillEnemies` collectable / `PlayerAttack`) ghosts are destroyed.
- **Other collectables** (`Assets/Units/Collectable/`):
  - `Collectable_MakePlayerInvincible` - temporary `Invincible` player state.
  - `Collectable_MakePlayerGreedy` - temporary `Greedy` state; ghosts are frightened (evade the player) and
    a touch destroys them.
  - `Collectable_KillEnemies` - destroys all current ghosts immediately.
  - `Collectable_SlowUnits` / `Collectable_QuickenUnits` - temporary speed multiplier on all units
    (`CollectableChangesUnitSpeed`).
  - `Collectable_RandomEffectGood`, `Collectable_RandomEffectBad`, `Collectable_RandomGoal` - random
    variants. Not every prefab has to appear in every level.
  - Timed effects are tracked by `CollectableEffectManager` and shown in the HUD status-effect panel.
- **Goal pointers:** `Later1` enables HUD arrows pointing at remaining goals (`_areGoalPointersEnabled: 1`
  in `Later1Settings.asset`); `Early1`/`Mid1` do not.

## Levels, difficulties and character sets

`LevelSettingsSO` (`Assets/Settings/LevelSettingsSO.cs`) holds the scene name, display name, order, next
level, wall colour, **benchmark duration**, default **character set**, goal pointers flag, and optional
per-difficulty overrides (`_difficultyOverrides` for `Normal`/`Challenge`/`Extreme`) of character set,
benchmark seconds, unit speed modifier and player attack setting.

| Level | id / order | Default character set | Benchmark | Goal pointers | Next |
|---|---|---|---|---|---|
| `Early1` | `early_01` / 101 | `asdfjkl;` (home row); Challenge override `a-z0-9` | 30 s | off | `Mid1` |
| `Mid1` | `mid_01` / 201 | `a-z` | 45 s | off | `Later1` |
| `Later1` | `later_01` / 301 | `a-z0-9` (letters `l` and `o` omitted) | 90 s | on | none |

Difficulty defaults (`DifficultySO`):

| Difficulty | Default unit speed modifier | Default player attack |
|---|---|---|
| Normal | 0.85 | `StartFull` |
| Challenge | 1.0 | `StartEmpty` |
| Extreme | 1.15 | `None` |

Character sets are assets in `Assets/Settings/CharacterSets/` (`0-9`, `a-z`, `a-z0-9`, `a-zA-Z`, `asdf`,
`asdfjkl;`). Enemy and collectable movement speed = unit's own speed x `UnitSpeedModifier` x any active
`CollectableChangesUnitSpeed` multiplier.

## Scoring, rank and high scores

Calculated by `LevelStats.Calculate` (`Assets/_Managers/Stats/LevelStats.cs`) at the end of a level:

- **Accuracy** (`TypingRecorder`): correct keys / keys typed (0 if no correct keys). Rating = accuracy proportion.
- **Speed** (`SpeedRecorder`): time taken vs. the level's benchmark duration. Rating =
  `1 - min(timeTaken / benchmark, 2) / 2` (so taking 2x the benchmark or longer gives rating 0).
- **Rating** = `(accuracy * 2.5 + speed * 0.5) / 3.0` - i.e. weighted 5/6 accuracy, 1/6 speed.
  **Score** = `floor(rating * 100)` (0-100).
- **Rank** from rating: `S` >= 0.95, `A` >= 0.90, `B` >= 0.80, `C` >= 0.70, `D` >= 0.60, else `E`.
  Rank colour comes from `StatCategory`: S = Great, A/B = Good, C/D = Average, E = Bad.
- **Best streak** and **top burst** (WPM over a short burst) are also shown on the stats page.
  Attack-bar readiness is fed by streak/burst notifications rated Good (`+0.2`) or Great (`+0.4`).

The rank/score formula is known to award surprisingly high ranks to short, low-effort runs (e.g. rank B for
one key typed). That is tracked as **gameplay feedback, not a bug** - do not "fix" it as part of unrelated work.

High scores are per `{levelId}__{difficulty}` (e.g. `early_01__Normal`) in `highscores.bin`, sorted by
score descending, then time (minutes, seconds) descending, then initials. A new entry is added when the
high-scores page opens after a win; the player enters 3-character initials (`TMP_InputField`,
`HighScoresMenuPage`), and the "next"/OK button stays disabled until 3 characters are entered.

## Progression and save data

- Completing a level (opening `LevelCompleteMenuPage` after a win) raises
  `GameProgress.DifficultyHighestReachedLevels[difficulty]` to the **next** level's order (or the current
  level's order if there is no next) and saves `progress.bin`. This unlocks world/level buttons:
  `MenuLevelConditionalButton` makes a button interactable only when that difficulty's highest reached
  order >= the button's level order (or the button is marked always-interactable).
- **NEW GAME does not wipe saves**; it only opens the difficulty page.
- Save files are written with `BinaryFormatter` under `Application.persistentDataPath`
  (`%USERPROFILE%\AppData\LocalLow\DefaultCompany\TypingGame\` on Windows Editor):
  - `progress.bin` - `GameProgress` (difficulty -> highest reached level order).
  - `highscores.bin` - `HighScores` (level/difficulty -> rows).
  - `PlayerPrefs` key `player_last_initials` - last initials used.
- **Back up these files before any test that wins a level or opens the high-scores page.**
  See "Save data" in [playtesting.md](playtesting.md).

## Menus and screens

**Main menu** (`Assets/Scenes/MainMenu.unity`, pages from `Assets/UI/*.prefab`, flow driven by
`MenuPage.OpenNext` and `MainMenu.cs`):

1. `StartMenuPage`: NEW GAME, QUIT.
2. `DifficultyMenuPage`: NORMAL, CHALLENGE, EXTREME, BACK. Selecting one sets
   `GameSettingsManager.Difficulty` and opens the world page.
3. `WorldMenuPage`: WORLD 1, WORLD 2, WORLD 3, BACK.
4. `World1LevelMenuPage` / `World2LevelMenuPage` / `World3LevelMenulPage`: LEVEL 1, LEVEL 2, LEVEL 3,
   BACK. Selecting an enabled level calls `LoadSceneManager.StartLoad(levelSettings.SceneName)`.
   Buttons for content not yet reached are `interactable = false`.

**In-level HUD** (`Assets/UI/HUD.prefab`, `Hud.cs`): pages are shown/hidden purely from `GameplayManager`
state changes:

| Page | Shown in state | Buttons / content |
|---|---|---|
| `IntroPage` | `LevelIntroducing` | Level name and START (`Hud.StartLevel()`). Game is paused during the intro. |
| `PauseMenu` | `LevelPausing` (after fade) | RESUME, RESTART, MAIN MENU. |
| `LevelLostPage` | `LevelLost` | TRY AGAIN (reloads current level). |
| `LevelWonPage` -> `LevelStatsPage` -> `LevelHighScoresPage` -> `LevelNavigationPage` | `LevelWon` | Win flow: OK -> stats (rank/score/accuracy/speed/streak/burst) -> high scores (initials entry) -> NEXT LEVEL / REPLAY LEVEL / MAIN MENU / BACK. |

During gameplay the HUD also shows the status-effect panel, attack bar (hidden if attack is `None`),
streak/burst pop-ups, and goal pointers when enabled. The intro START label blinks because of the
`UIGameButton` Selected animation; that is cosmetic, not a bug.

## State machines

`GameState` (`Assets/_Managers/GameplayManager.cs`, logs `Game state changing to: <state>`):

- `LevelLoading` - level scene loaded, `Time.timeScale = 0`, key tiles initialised.
- `LevelStarting` - camera enabled, fade-in, music starts; immediately transitions to `LevelIntroducing`.
- `LevelIntroducing` - intro page; still paused (`timeScale = 0`). `StartLevel()` ->
  `LevelGameplayStarting`.
- `LevelGameplayStarting` - intro page disabled, fade, unpause; immediately transitions to `LevelPlaying`.
- `LevelPlaying` - normal gameplay; `timeScale = 1`.
- `LevelPausing` / `LevelUnpausing` - pause menu; `timeScale = 0`, then back to `LevelPlaying`.
- `LevelWinning` - `timeScale = 0.25` ("Slowing"), win sequence; then `LevelWon`.
- `LevelWon` - end-of-level menus (gameplay units hidden).
- `PlayerDying` - `timeScale = 0.25`, player death animation, sequence (~2.5 s unscaled) -> `LevelLost`.
- `LifeLosing` - set from the death animation event (`OnAnimationPacmanExploding`) mid-animation.
- `LevelLosing` - defined in the enum, currently unused.
- `LevelLost` - lost page.

`PlayerState` (`Assets/Player/Player.cs`): `Initial`, `Normal`, `Paused`, `Invincible`, `Greedy`, `Dying`,
`Celebrating`. `Normal` enables typing/attack; `Dying`/`Paused`/`Celebrating` disable movement, typing,
attack and the collider. `Player.Instance` is **not** cleared when the player object is deactivated.

`UnitState` (`Assets/Units/Unit.cs`): `Spawning`, `Normal`, `FearPlayer`, `Destroyed`.

Scenes (`ProjectSettings/EditorBuildSettings.asset`): `_Start` (only `Startup.cs`, loads `MainMenu` via
`LoadSceneManager`), `MainMenu`, `Loading` (transient loading scene loaded additively during every scene
change; its EventSystem is inactive), `Early1`, `Mid1`, `Later1`. `LoadSceneManager.StartLoad` fades out,
loads `Loading`, loads the target scene additively, waits for `ILoadsSlowly` objects, fades in, unloads
`Loading`, then invokes `OnLoadComplete`. Console line `Loaded scene <name>; Unloaded Loading scene` marks
completion.

## Where things live

- Managers: `Assets/_Managers/` (`GameplayManager`, `GoalManager`, `UnitManager`, `StatsManager`,
  `LevelSettingsManager`, `GameSettingsManager`, `PlayerAttackManager`, `LoadSceneManager`,
  `SaveDataManager`, `CollectableEffectManager`, `SoundManager`, ...). Most are `Singleton<T>` placed in
  scene/prefab objects; cross-scene ones are `PersistentSingleton<T>`.
- Player: `Assets/Player/` (`Player`, `PlayerTypingMovement`, `PlayerInputController`, `PlayerAttack`,
  `PlayerVisual`, `PlayerGoalPointers`, `PlayerInput.inputactions` + generated `PlayerInput.cs`).
- Units: `Assets/Units/` (`Unit`, `UnitBrain`, `UnitMovement`, `Collectable/`, `Enemy/`, `Explosion/`).
- UI: `Assets/UI/` (`Hud`, `MainMenu`, `MenuPage`, ...); TextMeshPro with DOTween transitions.
- Balance data: `Assets/Settings/` (`DifficultySO`, `CharacterSetSO`, `LevelSettingsSO`) and
  `Assets/Scenes/_Levels/*Settings.asset`. Prefer editing those assets over hardcoding constants.
- Level scenes/prefabs: `Assets/Scenes/_Levels/`; tilemap hashes are asserted by
  `Assets/Tests/PlayMode/LevelTilemapTests.cs` - changing a level layout requires updating those values.

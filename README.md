# FM27 Co-op: several humans, one club

FM27's online mode gives every human their own club. This project lets a group run **one club together** inside the real game, with every feature available.

How it works:

1. **One game, streamed to everyone (Parsec).** The host runs FM27. The others join through Parsec and see and control the real game. Setup: [docs/01-parsec-setup.md](docs/01-parsec-setup.md).
2. **The FM27 Co-op mod (this repo) runs in the host's game.** It adds:
   - **Control baton.** It shows who has the controls, keeps a queue for "my turn next", and has a one-key hand-over (F7).
   - **Roles.** Each person owns areas, such as Transfers, Tactics, Training or Contracts. The mod detects which area the current screen belongs to.
   - **Locks.** Choose Off, Warn or Block. In Block mode, a screen you don't own is disabled until you pass control to its owner. You can override once, and that shows up in the log.
   - **Proposals and votes.** Big calls, such as signings, sales or a formation change, go to a vote. Majority or unanimous.
   - **Log.** A record of who did what. It's saved between sessions.
3. **The second-manager experiment.** We're testing whether each person can play from their own copy, with two humans at one club in an FM online game. This is a research plan, and it may not work: [docs/03-second-manager-experiment.md](docs/03-second-manager-experiment.md).

The mod only **reads** FM's screens and turns the game's UI input on and off. It never edits your save, patches game code, or touches Denuvo or SEGA's servers.

## Status

| Part | State |
|---|---|
| Rules engine (`FM27Coop.Core`): roles, control, votes, screen matching, save/load | Done, 31 unit tests passing |
| In-game plugin (`FM27Coop.Plugin`): overlay, screen probe, input lock, hotkeys | Written and type-checked, **not yet run in FM27** |
| Screen rules for FM27's real screen titles | First guess. Tune with the UI dump (see below) |

## Install (Windows, Xbox app / Game Pass)

You need the Game Pass install in a normal folder, typically `C:\XboxGames\Football Manager 27\Content\`. Older locked `WindowsApps` installs can't be modded.

1. **BepInEx 6 (Unity IL2CPP, win-x64).** Download the latest "Bleeding Edge" IL2CPP x64 build from the [BepInEx builds page](https://builds.bepinex.dev/projects/bepinex_be). Extract it into the folder that holds `fm.exe`. Start FM27 once and wait for the main menu. The first start is slow because BepInEx generates `BepInEx\interop`. Then quit.
2. **Build the mod.** This needs the [.NET 8 SDK](https://dotnet.microsoft.com/download).
   ```powershell
   git clone https://github.com/wingedmk1/fm27-coop
   cd fm27-coop
   dotnet test                     # rules engine tests
   dotnet build src/FM27Coop.Plugin -c Release -p:FM27Dir="C:\XboxGames\Football Manager 27\Content"
   ```
   The build copies `FM27Coop.dll` and `FM27Coop.Core.dll` into `BepInEx\plugins\FM27Coop\`.
3. Start FM27 and load a save. A small bar at the top shows **Controls: …**. Press **F8** to open the panel.

Only the **host** needs the mod for steps 1 and 2.

## First session

1. Press **F8**, go to **Club** and add each person by name.
2. Click the owner button next to each area to cycle it from shared to each person. A typical split:
   - Person A: Transfers, Contracts, Scouting
   - Person B: Tactics, Match, Squad
   - Person C: Training, Youth, Staff
3. In **Settings**, pick a lock mode. Start with **Warn**, then move to **Block** once the screen rules are right.
4. Before you touch the game, hand over the controls. Click a name, press **F7** for the next person in the queue, or use **Pass** on the bar.
5. For anything big, go to **Votes**, type the proposal and click **Propose**. Each person clicks their own Yes or No. Parsec shares a single mouse, so voting works on trust.

## Tuning screen detection

FM27's screen names aren't documented, so the mod matches the visible screen titles against keyword rules in `BepInEx\config\FM27Coop\screens.json`.

1. Open a screen the mod gets wrong. The bar says "unmapped screen", or names the wrong area.
2. Press **Shift+F8**. This writes `BepInEx\config\FM27Coop\ui-dump.txt`. The top of the file lists the title candidates the mod saw, and below that is the full visible UI tree.
3. Add a keyword from the title to the right area in `screens.json`. Rules are checked top to bottom, so more specific rules go first. Then click **Settings > Reload screen rules**.

If you play in another language, replace the keywords with your language's screen titles.

## Settings

`BepInEx\config\fm27coop.sharedclub.cfg`, created on first run:

| Key | Default | What it does |
|---|---|---|
| `Keys.Panel` | F8 | Panel. Shift+F8 writes the UI dump |
| `Keys.PassControl` | F7 | Pass control to the next person |
| `Screens.TitleFontSize` | 20 | Text this size or larger counts as a screen title |
| `Screens.ProbeIntervalSeconds` | 0.4 | How often the current screen is checked |
| `Overlay.ShowStatusBar` | true | Status bar at the top |

The session (people, roles, votes) is saved in `BepInEx\config\FM27Coop\session.json`.

## Layout

```
src/FM27Coop.Core/     pure C# rules: CoopSession, ScreenMap, SessionStore (no game dependency)
src/FM27Coop.Plugin/   BepInEx plugin: Plugin, CoopBehaviour, Overlay, Game/{UiProbe, UiGate, Hotkeys}
tests/                 xUnit tests for Core
docs/                  Parsec guide and the second-manager experiment plan
```

## Legal

This is an unofficial fan mod. It is not affiliated with or endorsed by Sports Interactive or SEGA. SEGA's licence restricts modifying the game. Mods like this one are common and tolerated, but use it at your own risk. Keep it offline or in private lobbies, and never redistribute game files.

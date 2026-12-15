# Step 3 experiment: a second human at the same club

**Goal:** each co-manager plays from their own copy of FM27, at the same club, in an FM online game.

**Honest odds:** low. FM assumes one human per club, the online code is closed native code, and the game is protected by Denuvo. Mods can read and drive the UI, and can change data in memory, but they can't patch game logic. This plan is built to find out quickly whether there's a way in, and to stop if there isn't.

## What we know

- FM27 online games use a host model. The host's PC runs the game world and other managers connect to it.
- Code mods (BepInEx 6 IL2CPP) run on FM27 Steam and Game Pass. Director Mode shows that a mod can change a manager's job, from Manager to Director of Football, by editing data in memory. It doesn't patch code.
- The in-game editor can change staff and managers in single-player saves. Whether it works in online games, and on human managers, is unknown.

## Phase A: the built-in route (no code, about 1 hour)

All players use a throwaway online save in a private lobby.

1. Player 1 hosts and picks Club X. Player 2 joins with a new manager and picks any club, or none (unemployed).
2. **Test A1:** if the in-game editor is available in online games, try to make Player 2 a staff member at Club X, as Assistant Manager or Director of Football.
3. **Test A2:** as Player 2, unemployed, apply for a staff vacancy at Club X, if FM lists any for humans.
4. For each test, write down:
   - Is it allowed?
   - What does Player 2 see? A Club X inbox? Squad? Tactics? Transfers?
   - Can Player 2 do anything on Club X's screens?
   - Does the game stay stable for a week of game time, and does the save reload?

**Go/no-go:** if Player 2 gets any working view of Club X, move to Phase B. If the editor refuses and no staff route exists, try Phase C once and then stop.

## Phase B: widen what the second manager can do (mod, if Phase A partly works)

If Player 2 can sit at Club X but with limited rights:

1. Use the UI dump (Shift+F8) on both clients to map which screens Player 2 reaches.
2. Read the staff responsibilities data in memory, the same way Director Mode does, and see whether assigning Club X responsibilities to Player 2 unlocks screens. The responsibilities are transfers, contracts, training, scouting and so on.
3. Add a small network layer to the co-op mod so roles, the control baton and votes sync between everyone's copies. The rules engine (`FM27Coop.Core`) is already separate from the game for this reason.

## Phase C: a last try with memory edits (only if A fails)

On the host, with a mod: after Player 2's manager is created, change Player 2's employment record in memory to point at Club X, then save and reload.

**Stop if any of these happen:**
- The save won't load, or the game crashes on the next day's processing.
- Player 2's client loses sync or disconnects.
- It needs native code patches, which Denuvo blocks and which are higher legal risk.

## Rules for the experiment

- Use private lobbies and throwaway saves only, never a save you care about.
- Make no changes to Denuvo, SEGA's online services, or other people's games.
- If it works, it stays a private mod for your group.

## Result

To be filled in after Phase A.

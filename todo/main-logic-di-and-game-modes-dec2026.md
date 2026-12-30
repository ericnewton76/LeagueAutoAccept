# MainLogic: dependency injection and a class per game mode

## Problem

Phases 1 and 2 are done, on branch `feature/game-modes`: `MainLogic` was static and mixed three modes, and now leaves each champ select to a class in `GameModes/`. ARAM still uses `RankedMainLogic`, and with that the settings of the first role that the player queues for, which rarely fit a random champion.

## References

- Planned in Claude Code session `69e08c1f-02aa-4e0a-ad29-6ca8ad16faa7` (2026-12-30). The pick, ban, rune and spell states were done there.
- Phases 1 and 2 were done in session `32bdb011-8269-428e-9bd5-fdc6940df4f8` (2026-12-30).
- `LeagueAutoAccept/MainLogic.cs`, `Program.cs`, `LCU/ClientLifecycle.cs`, `Screens/MainScreen.cs`, `Screens/MainMenu.cs`
- `docs/main-logic-workflow.md`, and step 4.1 of `todo/codebase-improvements-dec2026.md`
- Queue ids: <https://static.developer.riotgames.com/docs/lol/queues.json>
- Champ select rules: <https://wiki.leagueoflegends.com/en-us/ARAM> and <https://wiki.leagueoflegends.com/en-us/Arena>

## Findings

- **ARAM:** players choose from two or three random champions, and the rest go to a bench that they can swap with. That choice may show up as a pick in the session, which wasn't checked on a real client. So don't recognise ARAM by a champ select without picks.
- **Queue ids:** 450 is ARAM and 2400 is ARAM: Mayhem. Arena is 1700, and 1710 for lobbies of 16.
- **ARAM: Mayhem** has no runes, only summoner spells.
- **Recommended runes:** League has separate ones for ARAM on map 12. The app always asks for map 11.
- **Arena:** six teams of three since patch 26.11, with simultaneous bans and picks, no runes and fixed spells. On Wednesdays only bravery and crowd favourites can be picked (patch 26.16).

## Open questions

1. ~~Wire the objects by hand in `Program.cs`, or add `Microsoft.Extensions.DependencyInjection`?~~ Resolved: by hand, as `ClientLifecycle` does.
2. ~~Should `isPaused` stay separate from the phase?~~ Resolved: yes, because it has to survive a restart of League.
3. Also convert `SettingsStore`, `LeagueData` and `LeagueClients.Current`? Not yet, because the screens use them everywhere.
4. What should happen in ARAM until something is chosen for it? Recommended: nothing.

## Phases

### Phase 1: dependency injection

- [x] 1.1 Make `MainLogic` an instance that gets the `ILeagueClient`, the `PollSignal` and the sleep function. Pass it to the screens and `ClientLifecycle`.
- [x] 1.2 Fold `isClientOpen` into the phase. A poll that ends after League closes must not reopen it.
- [x] 1.3 Pass the client to `RecommendedRunes.Apply`.

### Phase 2: a class per game mode

- [x] 2.1 Move the state of one champ select to its own object (step 4.1 of the codebase to-do). It is the object of the game mode, and a new one is created for each champ select.
- [x] 2.2 Add `MainLogicBase` with the shared steps, and `RankedMainLogic` and `ArenaMainLogic`. An `AramMainLogic` comes with phase 3. `MainLogic` keeps the phase, the pause, the ready check and the queue.
- [x] 2.3 Move the Arena code as it is, after adding tests for what it does today.

### Phase 3: ARAM

- [ ] 3.1 Look at the session of a real ARAM champ select, to see how the champion choice shows up.
- [ ] 3.2 Recognise ARAM by queue id in `MainLogic.createModeLogic`, and add `AramMainLogic`.
- [ ] 3.3 Add an ARAM screen with two spells and recommended runes on or off. The main menu has room for three buttons on its bottom line, so it needs a layout change.
- [ ] 3.4 Set the recommended runes of map 12 for the champion that the player got, and again after a swap. Only the spells in ARAM: Mayhem.

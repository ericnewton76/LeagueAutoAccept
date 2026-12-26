# Codebase improvements: console rendering, robustness, settings

## Problem statement

The console layer (`Print.cs`, `UI.cs`, `Navigation.cs`, `SizeHandler.cs`) is the weakest part of the codebase and the source of most of its real bugs:

- Drawing is done from three threads (key reader, League-client watcher, resize watcher) with no real synchronisation. `Print.canMovePos` / `Print.isMovingPos` are plain bools polled with `Thread.Sleep(2)`, and `printWhenPossible` releases the guard after every single line, so multi-line renders are never protected.
- Screens and navigation modes are magic strings (`UI.currentWindow`, `UI.windowType`) compared in about 40 places.
- Each menu is defined in five parallel places keyed by index (names, values, description switch, update switch, modify switch).
- The champion, rune and spell pickers are three near-identical 90-line copies, and their filter logic is copied again into `Settings.saveSelected*`, which selects by index into a re-computed list.

Outside the console layer, the worker loops have no exception handling, settings are stored in a fragile hand-rolled format, and there are no tests or CI.

All findings come from reading the code. Nothing was built or run during the analysis, so each bug should be reproduced before it is fixed.

## References

- Analysis session ID: `dbc79d63-e2e2-47ea-aed3-7211fb9337e6`
- Analysed at commit `788b11e` on `main`
- Source folder: `League Auto Accept/` (renamed from `Leauge Auto Accept/` after the analysis)
- Key files: `Print.cs`, `UI.cs`, `Navigation.cs`, `SizeHandler.cs`, `Settings.cs`, `MainLogic.cs`, `LCU.cs`, `Program.cs`, `Updater.cs`

## Open questions

1. Is an in-house renderer the preferred direction, or should a TUI library (Terminal.Gui) be used instead? The analysis recommends in-house: roughly 300 lines, no new dependency. Spectre.Console's prompts don't fit a persistent full-screen layout redrawn from background threads.
2. What does the League client do with a lock request for champion id 0? This decides whether the suspected instant-ban bug (step 1.16) is real.
3. Should the settings file keep its current name and location (`%AppData%\League Auto Accept Config.txt`) after moving to JSON, or move to a new file with a one-time import?
4. Should the update check keep pointing at `sweetriverfish/LeagueAutoAccept`, or at this fork?
5. ~~Is the "Leauge" typo worth fixing?~~ Resolved: fixed everywhere, and the old config file is renamed on startup. The exe is now `LeagueAutoAccept.exe`; the next release must ship an asset with that name for the README download link to work.
6. Target framework: move to .NET 10 (LTS)? Confirm the .NET 9 end-of-support date first.

## Phase 1: easy bugs and easy wins (do first)

Each item is a small, self-contained change and can be its own commit. Items are ordered by impact within each group.

### Easy bugs

- [ ] 1.1 Key loop dies permanently. `Navigation.cs:22-26` uses `break` where `continue` was meant. Once the window is too small, pressing any key other than Esc ends the key-reading loop for good.
- [ ] 1.2 Wrap each worker loop in a try/catch that logs and continues: `Navigation.ReadKeys`, `MainLogic.acceptQueue`, `LCU.CheckIfLeagueClientIsOpenTask`, `SizeHandler.SizeReader`. Today an exception kills the task silently and the UI still says auto accept is enabled. Likely throw sites: `ulong.Parse` at `MainLogic.cs:301` and `:309`, null `LocalMember` at `:334`, null `Timer` at `:441`.
- [ ] 1.3 Startup crash when the parent process has exited. `Program.cs:27-28` dereferences `parentProc.ProcessName`, but `ParentProcessUtilities.GetParentProcess` can return null.
- [ ] 1.4 Startup crash on a corrupt settings file. Wrap `Settings.loadSettings` in a try/catch that logs and falls back to defaults (`Boolean.Parse` / `Int32.Parse` at `Settings.cs:591-778`). Stopgap until Phase 3.
- [ ] 1.5 Resize doesn't redraw two screens. `UI.reloadWindow` (`UI.cs:114`) has no case for `arenaMenu` or `chatMessagesEdit`. Coming back from "too small" on those leaves the too-small message on screen.
- [ ] 1.6 Non-printing keys are typed into the search box and chat message editor. `handleInput` appends `key.KeyChar` unfiltered (`Navigation.cs:398`, `:406`), so F-keys, Home or Delete add a NUL character. Ignore control characters.
- [ ] 1.7 Wrong description text. `delayMenuDesc` case 4 (ban lock delay start) shows the pick description (`UI.cs:546`). Add `desc_ban_lock_delay_start` to `en.json` and `pt-BR.json`.
- [ ] 1.8 Startup shows the raw key `initializing`. `UI.initializingWindow()` runs before `Strings.LoadLanguages()` (`Program.cs:41` vs `:52`).
- [ ] 1.9 Stale dot after toggling. `arenaMenuUpdateUI` case 1 is missing the leading space (`UI.cs:340`), so toggling to Yes renders `.Yes`.
- [ ] 1.10 Quote the exe path passed to `conhost` (`Program.cs:34`). The folder name contains spaces.
- [ ] 1.11 `Log.Debug` at `MainLogic.cs:204` passes seven arguments to six placeholders (`sentChatMessages` is never logged).

### Easy wins

- [ ] 1.12 Enabling auto accept can take up to 10 seconds to take effect (`MainLogic.cs:113`). Shorten the idle sleep.
- [ ] 1.13 Update check: compare versions properly instead of string equality on the tag, so an older tag isn't reported as an update (`Updater.cs:56`).
- [ ] 1.14 Start the worker loops as `TaskCreationOptions.LongRunning` tasks instead of thread-pool tasks (`Program.cs:59-66`).
- [ ] 1.15 Update `System.Management` from 4.7.0.

### Small, but need investigation first

- [ ] 1.16 Suspected instant-ban bug (see OQ2). `handleBanAction` hovers the ban target, then calls `lockChampion` with the `championId` read before the hover (`MainLogic.cs:608`), which is 0 on the first pass. The pick path updates the id after hovering; the ban path doesn't.
- [ ] 1.17 Ban picker filter mismatch. The grid filters with `id < 10000` (`UI.cs:734`); `Settings.saveSelectedChamp` (`Settings.cs:237-250`) doesn't, so the saved champion can differ from the one shown. Phase 2 removes the duplication; fix here only if Phase 2 is delayed.

## Phase 2: console renderer and screen refactor

Replace `Print` and the string-switch navigation. Decide OQ1 first.

- [ ] 2.1 Add a `Screen` (or `ConsoleRenderer`) class that owns all console access. Screens build a frame (array of lines) and the renderer writes it under a single `lock`. Remove `canMovePos` and `isMovingPos`.
- [ ] 2.2 Route every direct `Console.*` call through it. There are 59 today across `UI.cs`, `Data.cs`, `Updater.cs`, `LCU.cs`, `Navigation.cs`, `SizeHandler.cs`, `Print.cs`, `MainLogic.cs` and `Program.cs`.
- [ ] 2.3 Background threads (client watcher, resize watcher) request a redraw instead of calling screen methods directly.
- [ ] 2.4 Turn each screen into an object with `Render()` and `HandleKey()`. Replace `UI.currentWindow`, `UI.windowType`, `UI.reloadWindow`, `handleNavEscape` and `handleNavEnter` string switches with a current-screen reference and a back stack.
- [ ] 2.5 Define menus as a list of items: label, value getter, description, on-enter action. This replaces the parallel `optionName` / `optionValue` arrays, the `*MenuDesc` and `*MenuUpdateUI` switches, and the index switches in `Settings.settingsModify`, `mainMenuNav` and `arenaMenuNav`.
- [ ] 2.6 One generic filterable grid picker to replace `displayChamps`, `displayRunes` and `displaySpells`. It returns the selected item itself, which removes the re-filtering in `Settings.saveSelectedChamp` / `saveSelectedSpell` / `saveSelectedRune`.
- [ ] 2.7 Grid layout: derive column count from the window width instead of the hardcoded 20-wide columns and 119-character rows (`UI.cs:767`), and truncate names longer than the column. Rune page names are user-defined and currently shift the columns when over 17 characters.
- [ ] 2.8 Compute the pointer position in one place. `handlePointerMovementPrint` (`Navigation.cs:420-544`) duplicates the coordinate logic for "erase old" and "draw new".
- [ ] 2.9 Replace `Print.centerString`'s `string[]` return (integers as strings, parsed back by the caller) with a typed result, or drop it once frames are built by the renderer.

## Phase 3: settings persistence

- [ ] 3.1 Introduce a settings class serialized with `System.Text.Json`. Replace the `string[] { name, id }` pairs with a small type, and the five numbered `crowdFavouraiteChampN` fields with a list.
- [ ] 3.2 One-time import of the existing `key:value,key:value` file (see OQ3).
- [ ] 3.3 Tolerate a corrupt or partial file field by field, replacing the blanket try/catch from step 1.4.
- [ ] 3.4 Store chat messages as a JSON array. Today they are joined with `|` and base64-encoded, so a message containing `|` is split in two on reload.
- [ ] 3.5 Replace the repeated `if (saveSettings) settingsSave();` blocks with a single save path.

## Phase 4: auto-accept logic and LCU client

- [ ] 4.1 Group the per-champ-select flags in `MainLogic` (`pickedChamp`, `lockedChamp`, `pickedBan`, ...) into one state object that is replaced when the chat room changes. Use an array for the crowd favourite ids.
- [ ] 4.2 `handleChampPositionPreferences` re-fetches the lobby on every poll during pick. Fetch once per champ select.
- [ ] 4.3 Merge the copy-pasted typed and untyped request paths in `LCU.cs`. Pass `Method` instead of parsing strings on every call.
- [ ] 4.4 Guard `S_restClient` with a lock. It is disposed on the watcher thread (`LCU.cs:51`) while the accept loop may be using it.

## Phase 5: project hygiene

- [ ] 5.1 Add a test project. Good first targets once separated from the statics: settings load/save and import, picker filtering, `delayCalculateNewValue`, `checkLockDelay`, `Strings.MatchLocale`.
- [ ] 5.2 Add CI (build and test on push and pull request).
- [ ] 5.3 Target framework upgrade (see OQ6).
- [ ] 5.4 Enable nullable reference types.
- [ ] 5.5 Point the update check at the repository chosen in OQ4.
- [x] 5.6 Naming cleanup per OQ5. Remaining: publish the next release with an asset named `LeagueAutoAccept.exe`.

## Suggested order

Phase 1 first, top to bottom: the easy bugs, then the easy wins. All of them are independent of the later phases. Phase 2 next; it removes the code that steps 1.5, 1.9 and 1.17 patch. Phase 3 can be done before or after Phase 2. Phases 4 and 5 are independent; 5.1 is easier after Phases 2 and 3.

# Codebase improvements: console rendering, robustness, settings

## Problem statement

Phase 2 is done, on branch `feature/console-ui-rewrite`. The console part below describes the code before it, and so do the file names and line numbers in the steps.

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
- Source folder: `LeagueAutoAccept/` (was `Leauge Auto Accept/` at the time of the analysis)
- Key files: `Print.cs`, `UI.cs`, `Navigation.cs`, `SizeHandler.cs`, `Settings.cs`, `MainLogic.cs`, `LCU.cs`, `Program.cs`, `Updater.cs`

## Open questions

1. ~~Is an in-house renderer the preferred direction, or should a TUI library be used instead?~~ Resolved: our own screens and renderer on top of the Spectre.Console package. Its prompts and live display are not used, because they are not thread safe; `SynchronizedAnsiConsole` is a thread-safe `IAnsiConsole`, and one UI thread does all drawing and key handling.
2. What does the League client do with a lock request for champion id 0? This would show how much the instant-ban bug (step 1.16, fixed) mattered.
3. ~~Should the settings file keep its current name and location (`%AppData%\League Auto Accept Config.txt`) after moving to JSON, or move to a new file with a one-time import?~~ Resolved: a new file, `%AppData%\LeagueAutoAccept.settings.json`, with a one-time import. The text file stays for older versions, until saving is turned off.
4. Should the update check keep pointing at `sweetriverfish/LeagueAutoAccept`, or at this fork?
5. ~~Is the "Leauge" typo worth fixing?~~ Resolved: fixed everywhere, and the old config file is renamed on startup. The exe is now `LeagueAutoAccept.exe`; the next release must ship an asset with that name for the README download link to work.
6. ~~Target framework: move to .NET 10 (LTS)?~~ Resolved: moved to .NET 10 in `8bbbee2`.

## Phase 1: easy bugs and easy wins (do first)

Each item is a small, self-contained change and can be its own commit. Items are ordered by impact within each group.

### Easy bugs

- [x] 1.1 Key loop dies permanently. `Navigation.cs:22-26` uses `break` where `continue` was meant. Once the window is too small, pressing any key other than Esc ends the key-reading loop for good.
- [x] 1.2 Wrap each worker loop in a try/catch that logs and continues: `Navigation.ReadKeys`, `MainLogic.acceptQueue`, `LCU.CheckIfLeagueClientIsOpenTask`, `SizeHandler.SizeReader`. Today an exception kills the task silently and the UI still says auto accept is enabled. Likely throw sites: `ulong.Parse` at `MainLogic.cs:301` and `:309`, null `LocalMember` at `:334`, null `Timer` at `:441`. Done: the UI thread, `MainLogic.acceptQueue` and `LeagueClientWatcher` log and continue, and the resize watcher is gone.
- [x] 1.3 Startup crash when the parent process has exited. `Program.cs:27-28` dereferences `parentProc.ProcessName`, but `ParentProcessUtilities.GetParentProcess` can return null.
- [x] 1.4 Startup crash on a corrupt settings file. Wrap `Settings.loadSettings` in a try/catch that logs and falls back to defaults (`Boolean.Parse` / `Int32.Parse` at `Settings.cs:591-778`). Stopgap until Phase 3.
- [x] 1.5 Resize doesn't redraw two screens. `UI.reloadWindow` (`UI.cs:114`) has no case for `arenaMenu` or `chatMessagesEdit`. Coming back from "too small" on those leaves the too-small message on screen.
- [x] 1.6 Non-printing keys are typed into the search box and chat message editor. `handleInput` appends `key.KeyChar` unfiltered (`Navigation.cs:398`, `:406`), so F-keys, Home or Delete add a NUL character. Ignore control characters.
- [x] 1.7 Wrong description text. `delayMenuDesc` case 4 (ban lock delay start) shows the pick description (`UI.cs:546`). Add `desc_ban_lock_delay_start` to `en.json` and `pt-BR.json`.
- [x] 1.8 Startup shows the raw key `initializing`. `UI.initializingWindow()` runs before `Strings.LoadLanguages()` (`Program.cs:41` vs `:52`).
- [x] 1.9 Stale dot after toggling. `arenaMenuUpdateUI` case 1 is missing the leading space (`UI.cs:340`), so toggling to Yes renders `.Yes`.
- [x] 1.10 Quote the exe path passed to `conhost` (`Program.cs:34`). The folder name contains spaces.
- [ ] 1.11 `Log.Debug` at `MainLogic.cs:204` passes seven arguments to six placeholders (`sentChatMessages` is never logged).

### Easy wins

- [ ] 1.12 Enabling auto accept can take up to 10 seconds to take effect (`MainLogic.cs:113`). Shorten the idle sleep.
- [x] 1.13 Update check: compare versions properly instead of string equality on the tag, so an older tag isn't reported as an update (`Updater.cs:56`).
- [ ] 1.14 Start the worker loops as `TaskCreationOptions.LongRunning` tasks instead of thread-pool tasks (`Program.cs:59-66`). Only `MainLogic.acceptQueue` and `LeagueClientWatcher.Run` are left.
- [ ] 1.15 Update `System.Management` from 4.7.0.

### Small, but need investigation first

- [x] 1.16 Suspected instant-ban bug (see OQ2). `handleBanAction` hovers the ban target, then calls `lockChampion` with the `championId` read before the hover (`MainLogic.cs:608`), which is 0 on the first pass. The pick path updates the id after hovering; the ban path doesn't. Confirmed with the fake client: the app does lock champion 0, with instalock ban on or when the ban is hovered in the last second. Fixed: it locks the champion that it hovered, and nothing while nothing is hovered. What League did with champion 0 is still OQ2, but it no longer matters for this.
- [x] 1.17 Ban picker filter mismatch. The grid filters with `id < 10000` (`UI.cs:734`); `Settings.saveSelectedChamp` (`Settings.cs:237-250`) doesn't, so the saved champion can differ from the one shown. Phase 2 removes the duplication; fix here only if Phase 2 is delayed. Fixed by the generic picker (2.6).
- [x] 1.18 Saved summoner spells are often not set. `handleChampSelect` skips them while `Data.spellsSorted` is empty, and that list is only loaded by opening a spell picker or by the "preload data" setting. It is emptied again when League closes. Seen in the log of a real run on 2026-12-26 ("Spell 1 not available for current gamemode or not loaded, skipping"). Fixed: champ select loads the list when it needs it. Still to be seen working in a real champ select.

## Phase 2: console renderer and screen refactor

Replace `Print` and the string-switch navigation. OQ1 is resolved. The code is in `LeagueAutoAccept/Terminal/` (drawing, UI thread, back stack) and `LeagueAutoAccept/Screens/`.

- [x] 2.1 Add a `Screen` (or `ConsoleRenderer`) class that owns all console access. Screens build a frame (array of lines) and the renderer writes it under a single `lock`. Remove `canMovePos` and `isMovingPos`.
- [x] 2.2 Route every direct `Console.*` call through it. There are 59 today across `UI.cs`, `Data.cs`, `Updater.cs`, `LCU.cs`, `Navigation.cs`, `SizeHandler.cs`, `Print.cs`, `MainLogic.cs` and `Program.cs`.
- [x] 2.3 Background threads (client watcher, resize watcher) request a redraw instead of calling screen methods directly.
- [x] 2.4 Turn each screen into an object with `Render()` and `HandleKey()`. Replace `UI.currentWindow`, `UI.windowType`, `UI.reloadWindow`, `handleNavEscape` and `handleNavEnter` string switches with a current-screen reference and a back stack.
- [x] 2.5 Define menus as a list of items: label, value getter, description, on-enter action. This replaces the parallel `optionName` / `optionValue` arrays, the `*MenuDesc` and `*MenuUpdateUI` switches, and the index switches in `Settings.settingsModify`, `mainMenuNav` and `arenaMenuNav`.
- [x] 2.6 One generic filterable grid picker to replace `displayChamps`, `displayRunes` and `displaySpells`. It returns the selected item itself, which removes the re-filtering in `Settings.saveSelectedChamp` / `saveSelectedSpell` / `saveSelectedRune`.
- [x] 2.7 Grid layout: derive column count from the window width instead of the hardcoded 20-wide columns and 119-character rows (`UI.cs:767`), and truncate names longer than the column. Rune page names are user-defined and currently shift the columns when over 17 characters.
- [x] 2.8 Compute the pointer position in one place. `handlePointerMovementPrint` (`Navigation.cs:420-544`) duplicates the coordinate logic for "erase old" and "draw new".
- [x] 2.9 Replace `Print.centerString`'s `string[]` return (integers as strings, parsed back by the caller) with a typed result, or drop it once frames are built by the renderer.

### Manual check

Tests cover the screens with made-up data. These need the real app, mostly with League open:

- [x] The app connects to League, accepts the ready check, hovers and locks a champion, and sets runes. Seen in the log of a real run on 2026-12-26, without warnings or errors.
- [ ] Champion, ban, rune and spell pickers: load, filter by typing, scroll right, Esc while loading. The chosen item shows in the menu.
- [ ] Chat messages: add, edit and delete. `|` can't be typed. The messages are sent in champ select.
- [ ] Settings, delays, language, arena, info and exit screens, in English and Portuguese.
- [ ] Resize with a picker and with the chat editor open: the position and the typed text stay. Below 70x20 a message asks for a larger window.
- [ ] Close and reopen League: the "cannot be found" message appears, then the main menu comes back.
- [ ] Settings are the same after a restart.

## Phase 3: settings persistence

- [x] 3.1 Introduce a settings class serialized with `System.Text.Json`. Replace the `string[] { name, id }` pairs with a small type, and the five numbered `crowdFavouraiteChampN` fields with a list. This also fixes names containing `:` or `,`, which are cut off when loaded today (a rune page called "Moba: ..." becomes "Moba").
- [x] 3.2 One-time import of the existing `key:value,key:value` file (see OQ3).
- [x] 3.3 Tolerate a corrupt or partial file field by field, replacing the blanket try/catch from step 1.4.
- [x] 3.4 Store chat messages as a JSON array. Today they are joined with `|` and base64-encoded, so a message containing `|` is split in two on reload. Since Phase 2 the editor ignores `|`; allow it again once this is done.
- [x] 3.5 Replace the repeated `if (saveSettings) settingsSave();` blocks with a single save path.

## Phase 4: auto-accept logic and LCU client

Steps 4.3 and 4.4, and the rest of 1.2, were done as part of `todo/league-client-abstraction-dec2026.md`.

- [x] 4.1 Group the per-champ-select flags in `MainLogic` (`champState`, `banState`, `runeState`, `spellState`, ...) into one state object that is replaced when the chat room changes. Use an array for the crowd favourite ids. Done: it is the object of the game mode, in `GameModes/`.
- [x] 4.2 `handleChampPositionPreferences` re-fetches the lobby on every poll during pick. Fetch once per champ select. Gone: picks are per role, and the role is in the champ select session.
- [x] 4.3 Merge the copy-pasted typed and untyped request paths in `LCU.cs`. Pass `Method` instead of parsing strings on every call.
- [x] 4.4 Guard `S_restClient` with a lock. It is disposed on the watcher thread (`LCU.cs:51`) while the accept loop may be using it.

## Phase 5: project hygiene

- [x] 5.1 Add a test project. Good first targets once separated from the statics: settings load/save and import, picker filtering, `delayCalculateNewValue`, `checkLockDelay`, `Strings.MatchLocale`. Done for the screens and picker filtering. Remaining: the other targets listed here.
- [ ] 5.2 Add CI (build and test on push and pull request).
- [x] 5.3 Target framework upgrade (see OQ6).
- [ ] 5.4 Enable nullable reference types.
- [ ] 5.5 Point the update check at the repository chosen in OQ4.
- [x] 5.6 Naming cleanup per OQ5. Remaining: publish the next release with an asset named `LeagueAutoAccept.exe`.

## Suggested order

Phase 1 first, top to bottom: the easy bugs, then the easy wins. All of them are independent of the later phases. Phases 2 and 3 are done. Phases 4 and 5 are independent.

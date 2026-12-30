# Fake League client as a separate process

## Problem statement

The only ways to see the whole app work are a real game or the tests:

- A real game takes a queue, other players and luck. Rare cases, such as a dodge, a banned first pick or a role swap, can't be produced on demand.
- `FakeLeagueClient` in the test project replaces `ILeagueClient` inside the tests. It skips finding League, the connection, the login, the real timing and the real screens.

**Goal:** a small program that poses as the League client and plays a chosen scenario, so that the normal, unchanged app can be run against it and watched.

**What it can't do:** show how the real League reacts. It only answers what we tell it to. For example, it can't settle what League does with a lock request for champion 0 (OQ2 of the codebase to-do).

## References

- Planning session ID: `e739716c-ab5e-493e-aa9a-183a65624333`
- Planned at commit `cbb81ff` on `main`
- `LeagueAutoAccept/LeagueClient/LeagueProcessLocator.cs`: how the app finds League
- `LeagueAutoAccept/LeagueClient/LcuTransport.cs`: the connection, login and certificate check
- `LeagueAutoAccept/LeagueClient/LeagueClient.cs`: every request the app makes
- `LeagueAutoAccept_Tests/FakeLeagueClient.cs`: the state and answers to reuse
- `LeagueAutoAccept_Tests/LeagueClientTests.cs`: the exact path and body of every request
- `docs/main-logic-workflow.md`: what the app does in each phase
- `todo/league-client-abstraction-dec2026.md`: the work that this builds on

## Findings

From reading the code. None of it has been tried.

- The app finds League by the process name `LeagueClientUx`, then reads `--app-port=` and `--remoting-auth-token=` from its command line. A program with that name and those arguments should be found without changing the app.
- The app connects to `https://127.0.0.1:{port}` with basic login `riot:{token}`. It accepts any certificate from that address, so a self-signed one is enough.
- If the real League is open too, the app uses whichever process Windows lists first.
- The app uses its normal settings file in `%AppData%`, so changes made while trying a scenario are kept.
- `feature/role-picks` changes `FakeLeagueClient`: it drops the lobby preferences and refuses the same spell twice. Starting after that merge avoids doing the work twice.

## Open questions

1. How are scenarios written: in C#, or in JSON files? Recommended: C#. They need steps and conditions ("after the app hovers, ban that champion"), and the state class already exists in C#.
2. How is a scenario controlled: on a timer, or by keys in its window? Recommended: both. Each step has a time, and a key skips to the next one.
3. How does the app keep its real settings safe? Recommended: an environment variable that names another settings folder, set by the script that starts both programs. It's the only change to the app. Debug builds of a branch have their own settings file already, but scenarios would still change that one.
4. Should the automated tests also run the app against this process? Recommended: no. They would be slow, and the in-process fake covers the logic.
5. Start before or after `feature/role-picks` is merged? Recommended: after.

## Design

New project `FakeLeague/`, not part of a release:

- Its program is named `LeagueClientUx.exe`. Started without arguments, it picks a free port and a token, and starts itself again with them on the command line.
- It refuses to start while the real League is running.
- The state (phase, champ select, bans, spells, runes, chat) moves out of `FakeLeagueClient` into a class that both use. The tests keep calling it directly, and the new program puts it behind HTTPS.
- Its window shows the current step and every action the app takes, such as `hover 7 233`.

## Phases

### Phase 1: prove that the app finds it

- [ ] 1.1 Add the project, the arguments, the self-signed certificate and the login check.
- [ ] 1.2 Answer `GET lol-gameflow/v1/session` with a phase that keys can change.
- [ ] 1.3 Start the unchanged app and check that it leaves "League client not found" and shows the phase. Stop here if this doesn't work, and rethink the approach.

### Phase 2: share the state

- [ ] 2.1 Move the state and the actions out of `FakeLeagueClient`. All existing tests must still pass.
- [ ] 2.2 Map every request in `LeagueClientTests` to it. Answer 404 to anything else, and show it in the window.
- [ ] 2.3 Add a list of champions, rune pages and spells, so that the pickers have something to show.

### Phase 3: scenarios

- [ ] 3.1 The steps: a time, a change to the state, and an optional condition on what the app did.
- [ ] 3.2 Normal draft: lobby, queue, game found, bans, pick, game.
- [ ] 3.3 The first pick is banned after it was hovered.
- [ ] 3.4 Someone dodges, and the queue starts again.
- [ ] 3.5 Jungle, with neither spell set to Smite, and a role swap during champ select.
- [ ] 3.6 Instalock ban, for the ban bug (step 1.16 of the codebase to-do).
- [ ] 3.7 ARAM and Arena.
- [ ] 3.8 League closes and opens again during champ select.

### Phase 4: make it easy to use

- [ ] 4.1 The separate settings folder (OQ3).
- [ ] 4.2 A script that starts the fake League and the app with a chosen scenario.
- [ ] 4.3 A short section in `docs/` on running and adding scenarios.

## Not included

- Copying how the real League checks requests. Where that isn't known, the fake says yes.
- WebSocket events, which the app now uses to react sooner (`todo/websocket-events-dec2026.md`). Without them it still works, by polling.
- Playing back recordings of real games. That could come later, once there are recordings (step 1.1 of the League client to-do).

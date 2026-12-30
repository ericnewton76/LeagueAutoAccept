# League client abstraction

## Problem statement

The code that talks to the League client's local API (the LCU API) is spread over `LCU.cs`, `Data.cs` and `MainLogic.cs`:

- `LCU.cs` mixes five jobs: finding League, HTTP, retries, JSON logging, and app decisions (language, preloading, turning auto accept on).
- `MainLogic` and `Data` build URLs and read `RestResponse` themselves, so the champ select flow can't be tested without League.
- The watcher thread disposes the HTTP client while the accept loop may be using it. The request code exists twice, typed and untyped.
- The rune list isn't cleared when League closes, so it can be out of date after a restart.

**Goal:** put our own small `ILeagueClient` between the app and the LCU API. Its methods are named after what the app wants, such as `AcceptReadyCheck()`. URLs, JSON, passwords and HTTP stay behind it. Polling stays for now.

Done on branch `feature/league-client`, except for the two recordings of a real game (1.1 and 6.1). The text above describes the code before it.

## References

- Planning session ID: `7c98552c-6f71-4803-bfb1-d35369e66533`
- Planned at commit `7152bc1` on `feature/console-ui-rewrite`
- Key files: `LeagueAutoAccept/LCU.cs`, `MainLogic.cs`, `Data.cs`, `Updater.cs`, `IAppStatus.cs`, `LCUTypes/`
- `docs/main-logic-workflow.md`: the current flow, and a table of the requests `MainLogic` makes
- `todo/codebase-improvements-dec2026.md`: this covers its steps 4.3 and 4.4, and the rest of 1.2

## Research findings (2026-12-26)

**Riot's rules**

- The client API is [not officially supported](https://developer.riotgames.com/league-client-apis.html) for third-party apps, with no promise of documentation, uptime or notice of changes.
- The [general policy](https://developer.riotgames.com/policies/general) asks for products using it to be registered. It also says products "should not remove game decisions". The pages read don't mention auto accept, pick or ban. This work doesn't change what the app does.
- A [2019 post](https://www.riotgames.com/en/DevRel/changes-to-the-lcu-api-policy) limits developers to an approved list of endpoints. Whether that still applies wasn't confirmed.
- The [Vanguard FAQ](https://www.riotgames.com/en/DevRel/vanguard-faq) (2024) expects apps that use the client API to keep working.

**C# libraries**

- [GrrrLCU](https://www.nuget.org/packages/BlossomiShymae.GrrrLCU) is deprecated in favour of BlossomiShymae.Briar, which wasn't evaluated.
- [Kunc.RiotGames.Lol.LeagueClientUpdate](https://www.nuget.org/packages/Kunc.RiotGames.Lol.LeagueClientUpdate) is active (0.20.0, November 2026), MIT licensed and has an interface. It is pre-1.0, and its request and WebSocket docs say "TODO".

**WebSocket events** (from [league-link](https://docs.rs/crate/league-link/0.1.0/source/src/websocket.rs), a Rust library; not tried here)

- Connect to `wss://127.0.0.1:{port}` with the same login as HTTP.
- Subscribe by sending `[5, "OnJsonApiEvent_lol-gameflow_v1_session"]`: the path without its leading slash, with `/` replaced by `_`.
- Events arrive as `[8, topic, { uri, data, eventType }]`, where `eventType` is `Create`, `Update` or `Delete`.
- No source said whether the current state is sent on subscribing. Test that with League open.
- What it could save: in the log of a real run, 1,421 of about 2,300 requests only polled the game phase.

**Finding the port and token:** the process command line, as today, or the client's lockfile (`name:pid:port:password:protocol`).

## Open questions

1. Add WebSocket events as part of this, or later? Resolved as recommended: later, as their own plan. They change timing, which would hide mistakes made in the move.
2. Our own client, or a library? Resolved as recommended: our own. The app uses about 17 endpoints, and this adds no dependency.
3. Which branch? Resolved: `feature/league-client`, started from `main`, which has `feature/console-ui-rewrite` by now.

## Design

New folder `LeagueAutoAccept/LeagueClient/`:

| Type | Job |
|---|---|
| `ILeagueClient` | One method per action or query. Queries return a small `ClientResult<T>` (success, status, value). No RestSharp types leave the folder. |
| `LeagueClient` | Implements it, and is the only place with endpoint paths. Reuses the `LCUTypes` records. |
| `LcuTransport` | One request path with the 5 second timeout, the retry rule and both logs. Uses .NET's `HttpClient`, so tests can fake the server. |
| `LcuConnection` | Process id, port and token, never changed after creation. Each request takes the current connection once; a replaced one is disposed only when its last request ends. |
| `LeagueProcessLocator` | Finds the connection from the process command line. The certificate check is skipped only for `127.0.0.1`. |
| `LeagueClientWatcher` | Only reports opened and closed, and survives errors. |
| `ClientLifecycle` | Does the language, preloading, cache clearing and auto accept steps, in today's order. |
| `LeagueClients.Current` | Holds the instance, like `AppStatus.Current`. This avoids rewriting the static `MainLogic`, `Data` and `Settings` now. |

## Phases and steps

Each phase builds, passes all tests and is one commit.

### Phase 1: transport

- [ ] 1.1 Before changing anything, record one real game with JSON logging on (see the comment in `NLog.config`) and keep the log for step 6.1. Still possible with a build of `682d975`, the last commit before the move.
- [x] 1.2 Add `LcuTransport`, `LcuConnection` and `LeagueProcessLocator`.
- [x] 1.3 Test against a fake server: login header, JSON bodies, timeout, retries, and League restarting during a request.
- [x] 1.4 ~~Make `LCU` forward to them.~~ Skipped: everything moved in one go, so `LCU` was deleted instead. This settles steps 4.3 and 4.4 of the codebase to-do.

### Phase 2: the client

- [x] 2.1 Add `ILeagueClient`, `ClientResult<T>`, `LeagueClient` and `LeagueClients.Current`.
- [x] 2.2 Add tests that pin the exact method, path and body of every request the app sends today.

### Phase 3: `Data`

- [x] 3.1 Move the summoner, chat id, champion, rune and spell loading to `ILeagueClient`.
- [x] 3.2 Clear the rune list when League closes.

### Phase 4: `MainLogic`

- [x] 4.1 Move every request to `ILeagueClient`, without changing decisions or timing.
- [x] 4.2 Add a fake client, and tests for ready check, dodge, pick, ban, spells, runes and chat.

### Phase 5: watcher and cleanup

- [x] 5.1 Split `CheckIfLeagueClientIsOpenTask` into `LeagueClientWatcher` and `ClientLifecycle`.
- [x] 5.2 Catch and log errors in the watcher and in `MainLogic.acceptQueue`, so neither can stop silently (the rest of step 1.2 of the codebase to-do).
- [x] 5.3 Delete `LCU.cs`, including `isLeagueOpen`, which nothing reads. `JsonLogTests` uses `LCU.FormatJson`, so move that with the logging.
- [x] 5.4 Move `Updater.cs` to `HttpClient` and remove the RestSharp package.

### Phase 6: check and document

- [ ] 6.1 Record another real game with JSON logging on, and compare its requests with the log from step 1.1.
- [x] 6.2 Update `docs/main-logic-workflow.md`, and tick the finished steps in the codebase to-do.

## Not included

- The suspected instant ban bug (step 1.16 of the codebase to-do) and other `MainLogic` fixes. The fake client makes 1.16 easy to test afterwards.
- JSON settings (Phase 3 of the codebase to-do).
- WebSocket events. They were done later, see `todo/websocket-events-dec2026.md`.

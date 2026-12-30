# WebSocket events of the League client

## Problem statement

The app only polled League, so it noticed a ready check or a turn in champ select up to a few seconds late.

**Goal:** react when something happens, and keep polling as the fallback, so that a lost event or connection costs speed and not a missed queue.

Built on branch `feature/websocket-events`, except for the check with a real game (step 4).

## References

- Session ID: `ab4881f1-a051-4944-98a3-8a51d61de85d`
- Planned at commit `ab24c81` on `main`
- `LeagueAutoAccept/LeagueClient/LcuEventListener.cs`, `LeagueAutoAccept/PollSignal.cs`, and `poll` in `LeagueAutoAccept/MainLogic.cs`
- `docs/main-logic-workflow.md`: how it works
- `todo/league-client-abstraction-dec2026.md`: the first notes on this

## Findings (2026-12-28)

Riot doesn't document this. The protocol was found through [Hextechdocs](https://hextechdocs.dev/getting-started-with-the-lcu-websocket/) and [league-link](https://docs.rs/crate/league-link/0.1.0/source/src/websocket.rs). The rest was measured with a real client, by a program that only listened.

**Connection**

- `wss://127.0.0.1:{port}/` with the same login as HTTP. Without the login the answer is 401, and `ws://` didn't connect within 5 seconds.
- The `wamp` subprotocol is optional. With it, League sends a welcome message (type 0).
- Two connections stayed open for 30 minutes. Closing League drops them without a closing message.

**Messages**

- Subscribe with `[5, "OnJsonApiEvent_lol-gameflow_v1_gameflow-phase"]`. League doesn't confirm it, and doesn't send the current state.
- Events are `[8, topic, { uri, eventType, data }]`. An empty message is possible.
- A topic also matches longer paths: the one for `/lol-lobby/v2/lobby` also sent `/lol-lobby/v2/lobby/countdown`.
- `GET /help` lists all 911 events.
- Seven topics sent about 40 events from the pick phase until 28 minutes into the game. Subscribing to everything sent about 620, of up to 143 KB.

**Timing**

- The phase and the ready check changed at the moment of the pop. The old version's accept showed 1.9 and 2.0 seconds later.
- The ready check then sent about two events a second, some of them right when the app accepted again. The matchmaking search sends one every second.
- The turns to ban and pick, and a pick order swap, all came as events.
- The champ select timer doesn't tick: up to 26 seconds passed between events.

## Open questions

1. Only wake the app up, or use the data in the events instead of asking again? Resolved: only wake it up. It's smaller and easy to undo.
2. Poll less often while connected? Resolved: not until step 4 shows that events are reliable. Champ select has to keep its 1 second, because of the delays.
3. Which phases does League report when someone else dodges? A short phase between champ select and `Matchmaking` or `ReadyCheck`, which polling usually missed, would now be seen. It would clear `lastChatRoom`, and `CancelQueueAfterDodge` wouldn't notice the dodge. Look at the `Phase=` lines in the log after one.

## Steps

- [x] 1. `LcuEventListener`: subscribe, connect again after a drop, and never throw into the app.
- [x] 2. End the wait between polls when something changed. The pauses between chat attempts stay as they are.
- [x] 3. Tests with a fake event server, and the docs.
- [ ] 4. Check with a real game:
  - The ready check is accepted sooner than the 2 seconds of before.
  - Closing and opening League with the app running connects again.
  - Turning on `CancelQueueAfterDodge` still works after someone dodges (OQ3).

## Not included

- Accepting each ready check only once. The app isn't woken by the ready check events that it causes, so accepting again is harmless. If two games were found in quick succession without an event connection, the second could be missed.

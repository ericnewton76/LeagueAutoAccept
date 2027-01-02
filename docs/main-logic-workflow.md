# MainLogic workflow

`LeagueAutoAccept/MainLogic.cs` is the automation engine. It polls the League client's local API (the LCU API) through `ILeagueClient`, sooner if League reports a change, looks at the current game phase, and acts on it: accepts the queue, picks and bans, sets runes and spells, and sends chat messages.

This was written from reading the code, not from watching a live game.

## Classes

- `MainLogic` has the poll loop, the phase, the pause, the ready check and the queue. In champ select it works out the game mode and leaves the rest to the class of that mode.
- `GameModes/MainLogicBase` is one champ select, with what is the same in every mode: the role, hovering and locking in, the lock delay, bans, chat messages and pick order swaps.
- `GameModes/RankedMainLogic` adds the runes and summoner spells. It is used for everything that isn't Arena, so also for normal games and ARAM.
- `GameModes/ArenaMainLogic` adds the crowd favourites, bravery and banning no one.

`Program.cs` creates the one `MainLogic` and passes it to the screens and to `ClientLifecycle`.

## Main loop

`acceptQueue` runs forever on its own task, started from `Program.cs`. It only acts while League is open (`ClientOpened` and `ClientClosed`, called by `ClientLifecycle`) and the user hasn't paused it (`isPaused`, set with Space or Enter in the main menu). A pause covers everything below, lasts when League restarts, and isn't saved, so the app always starts unpaused. It applies from the next pass. A pass that ends after League closed doesn't change the phase anymore. An unexpected error in one pass is logged, and the loop goes on.

```mermaid
flowchart TD
    Start(["acceptQueue"]) --> On{"League open<br/>and not paused?"}
    On -- "no" --> Idle["GET gameflow session if League is open, only to show the phase<br/>Forget the queue<br/>Wait up to 2 s"] --> On
    On -- "yes" --> Get["GET gameflow session"]
    Get --> Ok{"Request succeeded?"}
    Ok -- "no" --> Wait["Wait up to 1 s"]
    Ok -- "yes" --> Restart["handleQueueRestart<br/>if AutoRestartQueue is on"]
    Restart --> Phase{"Phase?"}
    Phase -- "Matchmaking" --> Cancel["handleMatchmakingCancel"]
    Phase -- "ReadyCheck" --> Accept["handleMatchmakingAccept"]
    Phase -- "ChampSelect" --> CS["handleChampSelect"] --> Swap["handlePickOrderSwap"]
    Phase -- "anything else" --> Nothing["Nothing"]
    Cancel --> Clear["Clear lastChatRoom<br/>unless phase is ChampSelect"]
    Accept --> Clear
    Swap --> Clear
    Nothing --> Clear
    Clear --> Next["Wait, depending on the phase"]
    Wait --> On
    Next --> On
```

The longest time between polls, not including request time. An event ends the wait early, see [Events](#events):

| Phase | Action | Wait |
|---|---|---|
| `Lobby` | None | 6 s |
| `Matchmaking` | Cancel the queue after a dodge, if enabled | 3 s |
| `ReadyCheck` | Accept after `AcceptDelaySeconds`, or decline | 1 s, or until the delay ends |
| `ChampSelect` | Champ select handling, then pick order swap | 1 s, or until the next action is due, or 2 s once everything is done |
| `InProgress`, `WaitingForStats`, `PreEndOfGame` | None | 10 s |
| `EndOfGame` | None | 6 s |
| Any other phase | None | 2 s |
| Paused, or League is closed | Show the phase | 2 s |

### Events

`LcuEventListener` keeps a WebSocket connection to League while it is open, started and stopped by `ClientLifecycle`. An event only ends the wait between two polls (`PollSignal`). The poll then asks League for the current state, as always, so without a connection the app works the same but reacts later.

- It listens to the phase, the champ select session and the pick order swap. The ready check isn't included: it changes about twice a second, partly because of the app accepting it, and the phase changes at the same moment.
- After connecting it polls once, because League doesn't send the current state. A lost connection is tried again every 2 seconds.
- Changes within 250 ms share one poll, because they come in bursts and the app causes some itself.
- Champ select is still polled at least every second. The hover and lock delays depend on time, and League can go 26 seconds without an event.

`todo/websocket-events-dec2026.md` has what was measured with a real client.

## Queue handling

**Restarting a long queue** (`handleQueueRestart`, setting `AutoRestartQueue`): records the time when the phase first becomes `Matchmaking`. Once the queue has lasted longer than `MaxQueueTimeSeconds`, it cancels the search, starts a new one and resets the timer.

**Accepting a game** (`handleMatchmakingAccept`): accepts once `AcceptDelaySeconds` (7 s by default) has passed since a poll first saw the ready check. The last wait is shortened to end with the delay. An event shows the ready check within about 0.25 s, but without a connection it can take up to 3 s. League allows about 10 s to accept, so delays above 8 s risk missing the game, or above 6 s without a connection. The menu doesn't allow more than 10 s. Declining after a dodge doesn't wait.

**After a dodge** (setting `CancelQueueAfterDodge`): `lastChatRoom` holds the chat room of the last champ select and is cleared as soon as another phase has been handled. If it is still set in `Matchmaking` or `ReadyCheck`, the previous poll was in champ select, so someone dodged.

**After a pause** (`forgetQueue`): the queue time starts again, and a champ select that ended during the pause doesn't count as a dodge. Resuming in the same champ select continues where it was.

| Phase | Setting off | Setting on, after a dodge | Setting on, normal queue |
|---|---|---|---|
| `Matchmaking` | Nothing | Cancel the search | Nothing |
| `ReadyCheck` | Accept | Decline | Accept |

## Champ select

`handleChampSelect` runs on every poll during champ select. For a new chat room, `MainLogic` creates an `ArenaMainLogic` if the queue id is 1700 or 1710, or else a `RankedMainLogic`. That object remembers what is already done, so each poll only attempts what is left. The pick (`champState`) and the ban (`banState`) each have one of three states:

- `NotPicked`: the app has not hovered anything.
- `NotLocked`: a champion is hovered, but not locked in.
- `Picked`: locked in. This stays so for the rest of the champ select, except in Arena with bravery on.

A pick or ban that nothing is chosen for is left to the player and counts as done. This is worked out from the settings on every poll, so a champion that is chosen during champ select is still used. `sentChatMessages` is a flag.

The runes (`runeState`) and the summoner spells (`spellState`) also have three states each:

- `Waiting`: no champion is locked in yet.
- `NotSet`: a champion is locked in, but they are not set.
- `Done`: they are set, or there is nothing to set. Runes are also done after three failed attempts.

```mermaid
flowchart TD
    A["GET champ select session"] --> B{"New chat room?"}
    B -- "yes" --> C["Create the class of the game mode"]
    B -- "no" --> R
    C --> R["handleRoleChange<br/>if the assigned role changed"]
    R --> P["handleLockedChampion<br/>if a champion is locked in or swapped"]
    P --> D{"Everything done?"}
    D -- "yes" --> E["Nothing, and wait longer"]
    D -- "no" --> G{"Arena?"}
    G -- "yes" --> H["GET crowd favourites, up to 5"]
    G -- "no" --> J
    H --> J["handleChampSelectActions"]
    J --> K{"Chat messages unsent?"}
    K -- "yes" --> L["handleChampSelectChat"]
    K -- "no" --> M
    L --> M["handleLoadout: runes and spells<br/>not in Arena"]
```

`handleChampSelectActions` takes the local player's incomplete actions and sends each one to `handlePickAction` or `handleBanAction`. Modes without actions are skipped.

### Picking a champion

**Role:** each role has three picks, and each pick is a champion with its own runes and summoner spells. The role is the player's `assignedPosition` in the champ select session. Modes without roles use the first role that the player queues for.

**Two roles or all of them:** normally only the two roles that the player queues for are shown. They are read from the lobby and remembered (`loadQueuedRoles`). Every role is shown (`RolePicks.UsesEveryRole`) if `ShowEveryRole` is on, the player queues as Fill, or the two roles aren't known yet. There are no separate picks for Fill: whichever role League assigns, the picks and bans of that role are used, also if it isn't shown. If the role isn't shown and nothing is chosen for it, the player takes over (`IsLeftToPlayer`): the app doesn't ban or pick, and doesn't set runes or spells, not even Smite. It still sends chat messages.

If the role changes during champ select, the picks of the new role are used. A champion that is locked in stays, but a new jungler still gets Smite.

**Rune pages:** the picker lists the ones that the user made, and then the ones that League recommends for the champion in that role (`RecommendedRunes`). Without a recommendation for the role, League returns the ones for the champion's usual role. League can't select a recommended page itself, so it is copied to one page called "Auto Accept", which is created if needed and changed after that. The user's own pages are never changed. If that fails, for example because there is no free page, it is tried three times and the runes stay as they are. The same goes for the user's own pages. If League has replaced the chosen one since, the one with the same name is used, or else the first.

**Runes and spells** (`handleLockedChampion`) wait until the champion is locked in, by the app or by the player. That is when League has completed the player's pick, or in the `FINALIZATION` phase in case a mode never completes it. Modes without picking, such as ARAM, don't wait.

They come from the pick with that champion. A champion that isn't one of the picks uses the first pick without a champion, if that has runes or spells. Otherwise they are left to the player, except that a jungler still gets Smite. Without picking, the spells of the first pick are used then.

If the champion or the role is swapped after that, both are set again in the same way. Otherwise the app doesn't touch them anymore, so the player can still change them. Arena has no runes and its spells are fixed, so the app sets neither there.

```mermaid
flowchart TD
    A{"Is a champion hovered?"} -- "no" --> B["A hover that was not<br/>locked in: NotPicked"]
    A -- "yes" --> C
    B --> C{"Not picked yet, and<br/>time to hover?"}
    C -- "no" --> K
    C -- "yes" --> D{"Arena?"}
    D -- "yes" --> E["Hover the first configured favourite<br/>that is in the crowd favourites list"]
    D -- "no" --> F
    E --> F{"Picked?"}
    F -- "yes" --> K
    F -- "no" --> G["Hover the first pick of the role that isn't<br/>banned, taken or ignored by League"]
    G --> K{"Is it my turn?"}
    K -- "no" --> Z(["Done for this poll"])
    K -- "yes" --> L{"Arena with bravery on,<br/>and nothing picked?"}
    L -- "yes" --> M["Hover bravery, id -3"]
    L -- "no" --> N
    M --> N["Lock in when the lock delay allows"]
```

It is time to hover when either of these is true: the champ select phase is no longer `PLANNING`, or `PickHoverDelaySeconds` has passed. If that is Instant, it is always time. If it is Never, nothing is hovered during `PLANNING`.

League says that it hovers and locks in a champion that the player doesn't have, but does neither. So the next poll checks whether the champion is really there (`confirmPick`). If not, the pick counts as not picked, even if it was locked in, and it is tried once more. After that the next pick is used.

If none can be hovered, the app leaves the pick to the player, and locks in whatever they hover.

In Arena the order is therefore: configured crowd favourites, the picks of the first role that the player queues for, then bravery.

### Banning a champion

Bans only happen on the player's turn and never in the `PLANNING` phase. Each role has two, in order of priority. Like the picks, they are used for whichever role League assigns. Without any, the player bans.

1. Once `BanHoverDelaySeconds` has passed since champ select started, choose the target and hover it:
   - In Arena with `BanCrowdFavourite` on, and the ban is a crowd favourite: no ban (id 0). The setting's name suggests the opposite.
   - Otherwise: the first ban of the role that isn't banned already, and that no teammate has picked or is showing. If there is none, the ban is left to the player.
   - If a teammate has picked or is showing the ban that would be used, and there is another one to use instead, nothing is hovered or locked in until 20 seconds into the phase, or `BanLockDelayEndSeconds` before its end if that is sooner (`millisecondsUntilTeammateWaitOver`). If the teammate moves off it in that time, it is used after all. Otherwise the next ban is.
   - If the hovered ban stops being usable before it is locked in, the next one is hovered. A ban that the player chose instead stays, even if a teammate wants it. League may still refuse that.
2. Lock in the hovered champion when the lock delay allows. Nothing is locked while nothing is hovered, except for the Arena case above.

If the hover gets cleared, the target is hovered again.

### Lock delay

`checkLockDelay` locks in when either condition is true, using the client's timer for the current phase:

- Time elapsed is at least `PickLockDelayStartSeconds` or `BanLockDelayStartSeconds`, unless that is Never
- Time remaining is at most `PickLockDelayEndSeconds` or `BanLockDelayEndSeconds`

If the start delay is Instant, it locks in without looking at the timer.

The client only updates that timer when something happens in champ select, so `StaleTimer` adds the time since the current values were first seen.

With the defaults (start Never, end 1 s), it locks in during the last second.

### Next action

The main menu shows what the app does next in place of the phase, with a countdown if the time is known (`NextAction`, `MainLogic.nextAction`). That is accepting a game, or hovering, picking or banning in champ select. Without anything to do, or while paused, it shows the phase.

- `handlePickAction` and `handleBanAction` add what they left to do on each poll (`addUpcoming`), so it follows the same rules as the automation. Looking ahead (`nextPick`, `chooseBan`) sends nothing to League that changes anything.
- What is the player's turn comes first, then a hover before the turn, then the ban and the pick on a later turn.
- The lock and its countdown use the same calculation (`millisecondsUntilLock`).
- The next poll is when the action is due, if that is in less than a second. An action that League refused has no time, and is tried again after a second.
- The screen is drawn about 5 times a second while a countdown is shown (`IsCountingDown`), without polling League more often.

Runes, spells, chat messages and pick order swaps aren't shown.

### Chat messages

Once `ChatMessagesDelaySeconds` has passed and the champ select chat room exists, each message is sent in order. Each gets up to 3 attempts, with short pauses between them.

### Summoner spells

The spells are set after the runes, because League can replace them when a rune page is selected. They wait for the poll after that, so that the session shows the spells that the player has now, and until the runes are done if League refuses them at first.

Both spells are set with one request, because League refuses the same spell twice. It is retried on the next poll if that fails. The spell list is loaded first if needed, and a failed load is also retried on the next poll. A spell that isn't configured or isn't available in the game mode leaves the current one alone.

League lists some spells more than once under the same name, with other ids for other game modes: Flash is 4 in most modes and 74 in `JADE` (League Classic). The picker shows each name once and saves the id for normal games. Champ select finds the spell by its saved id, and then the one with the same name for the current mode (`LeagueData.spellIdForMode`). The saved name is only used if the id isn't known, because names are in the language of the client.

If a chosen spell is in the other slot already, the two are swapped. A jungler always gets Smite, in the slot that nothing is chosen for or else the one without Flash. Smite can't be chosen for the other roles, and is cleared there when the settings are loaded (`SettingsJsonFile`).

### Pick order swap

`handlePickOrderSwap` runs after `handleChampSelect` when `AutoPickOrderTrade` is on and the champion isn't locked. It accepts any ongoing swap that another player started, then clears it.

## API calls

`LCU/LeagueClient.cs` is the only place with these paths, and `LeagueClientTests` pins every request. `MainLogicTests` runs this workflow against `FakeLeagueClient`, so it needs no League.

| Purpose | Request |
|---|---|
| Current phase | `GET lol-gameflow/v1/session` |
| Roles that the player queues for | `GET lol-lobby/v2/lobby` |
| Accept or decline | `POST lol-matchmaking/v1/ready-check/accept` or `/decline` |
| Stop or start the queue | `DELETE` or `POST lol-lobby/v2/lobby/matchmaking/search` |
| Champ select state | `GET lol-champ-select/v1/session` |
| Crowd favourites | `GET lol-lobby-team-builder/champ-select/v1/crowd-favorte-champion-list` (misspelled in the API) |
| Hover or lock in | `PATCH lol-champ-select/v1/session/actions/{id}` |
| Rune page | `PUT lol-perks/v1/currentpage` |
| Recommended rune pages | `GET lol-perks/v1/recommended-pages/champion/{championId}/position/{position}/map/11` |
| The app's own rune page | `GET` and `POST lol-perks/v1/pages`, `PUT lol-perks/v1/pages/{id}` |
| Summoner spells | `PATCH lol-champ-select/v1/session/my-selection` |
| Chat | `GET lol-chat/v1/conversations`, `GET lol-chat/v1/me`, `POST lol-chat/v1/conversations/{id}/messages` |
| Pick order swap | `GET lol-champ-select/v1/ongoing-swap`, `POST .../session/swaps/{id}/accept`, `POST .../ongoing-swap/{id}/clear` |

## Likely problems

Found while tracing the code. None has been reproduced in a live client.

1. **Fixed: saved spells were silently skipped.** They were marked as done when `LeagueData.spellsSorted` hadn't been loaded. Champ select now loads the list when it needs it.
2. **Fixed: instant ban could lock before the target registered.** `handleBanAction` locked with the champion id read before the hover, which was 0 on the first pass. It now locks the champion that it hovered.
3. **Fixed: the default lock window was about as long as the poll interval.** With a 1000 ms end delay and polls just over 1 second apart, the window could be missed. The next poll is now when the lock is due.
4. **An empty chat room id resets everything on each poll.** `champSelectStart` then never ages, so the hover delays never pass.
5. **Fixed: secondary champions depended on the primary being set.** Picks are now per role, and any of them can be empty.
6. **Failed chat messages can be lost.** One successful message marks them all as sent.
7. **Fixed: runes changed even if the hover failed.** They are now only set once the champion is locked in.

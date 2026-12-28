# Recommended rune pages

**Status: built, not yet tried in League (2026-12-27).** The user chooses a specific recommended page for a pick, instead of the app using one by itself. Creating, changing and selecting the app's page still has to be checked with a real client: 1.6, 1.7 and phase 5.

## Problem statement

A pick can only use a rune page that the user made. League also recommends rune pages for each champion and role, and the app doesn't offer them:

- They belong to a champion, so they can't be in the general list of rune pages.
- They can change with every patch, about every two weeks, so a saved copy goes out of date.

**Goal:** let a pick use League's recommended runes for its champion and role, always the current ones, without the user having to make a page first.

**First question to answer:** does League's own client hand them out in a way that the app can use? Reading them works, see **Tried on a real client** below. Putting them in a page has not been tried yet.

## References

- Planning session ID: `549392fb-986c-4fc0-9bf6-854da5744b18`
- Planned at commit `2468d40` on `feature/role-picks`, which this builds on
- `LeagueAutoAccept/Data.cs`: `loadRunesList` lists only the pages that the user made
- `LeagueAutoAccept/MainLogic.cs`: `usePick` and `handleRunes` select the page of a pick
- `LeagueAutoAccept/RolePicks.cs`: `ChampionPick.Runes`, the choice that is saved
- `LeagueAutoAccept/Screens/Pickers.cs`: the rune picker
- `LeagueAutoAccept/LCUTypes/LolPerksPagesV1.cs`: a rune page as League returns it
- `todo/league-client-abstraction-dec2026.md`: what is known about Riot's rules for the client API
- `todo/fake-league-process-dec2026.md`: could show this without a real game, once it exists

## Research findings (2026-12-27)

**From the client API schema.** [hasagi-types](https://github.com/dysolix/hasagi-types) publishes a [schema](https://raw.githubusercontent.com/dysolix/hasagi-types/main/swagger.json) generated from the client's own `/help`. The copy read is for client 16.21, from October 2026. It gives paths and types, but doesn't explain them. The remarks about what something is for are guesses from the names.

| Request | Returns |
|---|---|
| `GET lol-perks/v1/recommended-pages/champion/{championId}/position/{position}/map/{mapId}` | A list of recommended pages |
| `GET lol-perks/v1/recommended-pages-position/champion/{championId}` | A position, probably the one last used or the default for that champion |
| `GET lol-perks/v1/recommended-champion-positions` | The recommended positions of each champion |
| `GET` and `POST lol-perks/v1/rune-recommender-auto-select` | On or off, probably whether League selects a recommended page by itself |
| `POST lol-perks/v1/pages` | Creates a page |
| `PUT lol-perks/v1/pages/{id}` | Changes a page |
| `DELETE lol-perks/v1/pages/{id}` | Deletes a page |

- A recommended page has `primaryPerkStyleId`, `secondaryPerkStyleId`, `perks` (each with an `id`), `keystone`, `recommendationId`, `position`, `isDefaultPosition` and also `summonerSpellIds`.
- It has **no page id**. `PUT lol-perks/v1/currentpage`, which the app uses now, needs one. So the runes have to be put in a real page first.
- A rune page has the matching `primaryStyleId`, `subStyleId`, `selectedPerkIds` and `runeRecommendationId`, and also `isTemporary`.

**From other sources**

- The [League wiki](https://wiki.leagueoflegends.com/en-us/Runes) says that the recommendations are updated each patch, and that they replaced the five fixed preset pages in patch 12.23. It also says that a recommended page can't be edited and only exists for one game.
- It also says that a player without a valid page gets the recommended one when the game starts.
- A [guide on setting runes](https://hextechdocs.dev/how-to-set-runes-using-lcu/) creates a page with `name`, `primaryStyleId`, `subStyleId`, `selectedPerkIds` and `current`. Creating one fails when the player has the maximum number of pages.

**What this means:** if the first request works, League does the patch-to-patch work. The app would ask for the runes during champ select, and only save that the pick uses recommended ones. There would be no need to collect usage data or to use a third-party site.

**Tried on a real client** (16.24, 2026-12-27, during a game, only with `GET` requests)

- The recommended pages request works outside of champ select. Briar in the jungle returned three pages, Mordekaiser top returned two.
- `position` is `TOP`, `JUNGLE`, `MIDDLE`, `BOTTOM`, `UTILITY` or `NONE`, in upper or lower case. `support` isn't a position.
- A role that League has no recommendation for, an unknown one, and `NONE` on map 11 all return the pages of the champion's default role. There is no error.
- Each recommended role has its own pages: Annie returned different ones for `MIDDLE` and `UTILITY`.
- On map 12 it returns pages made for ARAM, with `NONE` as their position, whichever role is asked for.
- An unknown champion, or champion 0, returns an empty list with status 200.
- `isDefaultPosition` says whether the role is the champion's default one. It doesn't mark the best page.
- `perks` has nine ids, starting with the keystone and ending with the three stat shards.
- The date in `recommendationId` was from March 2026 for some champions, so not all of them change with every patch.
- `GET lol-perks/v1/inventory` has `canAddCustomPage`, `customPageCount` and `ownedPageCount`, so a free slot can be checked first.
- The user's pages have `isEditable` on and `isTemporary` off.
- `rune-recommender-auto-select` was off.

## Open questions

1. Does the recommended pages request work, and also outside of champ select? The second part decides whether the picker can show the runes, or only say "Recommended". **Answer:** it works, also outside of champ select.
2. Which values does `position` take (`TOP`, `top`, `UTILITY`, ...), and what does it return without a role, such as in ARAM (map 12)? **Answer:** see the findings. The app can send the role as League assigned it, or `NONE`.
3. How many pages does it return, up to three as in the client, and is the order the same as there? **Partly answered:** two or three so far. The order still has to be compared.
4. Which page do the runes go in? Recommended: one page of our own, with a fixed name such as "Auto Accept", that is changed every time. It never touches the user's pages, and uses one slot at most. A temporary page (`isTemporary`) would be better if League lets us create one.
5. What if there is no free slot for that page? Recommended: leave the runes as they are and log it. Never delete or change a page that the user made.
6. How does the user choose it? Recommended: "Recommended" as an entry in the rune picker, right after "Unselected". The first recommended page is used. Choosing between the three can come later. **Decided:** each page is its own entry, after the user's pages, because the user wants to choose between them.
7. Which role is asked for in the "Fill/Fallback" column? Recommended: the role that League assigned, or else `NONE`, which returns the champion's default role. **Decided:** the role of the column that the pick is in, and `NONE` for the fallback, so that the player gets the page they chose.
8. Should it also use the recommended `summonerSpellIds`? Recommended: no, not at first. The user chooses spells for each pick already.
9. Does League's own automatic selection (`rune-recommender-auto-select`) get in the way, or would turning it on be enough?

## Phases

### Phase 1: find out what League returns

Needs a running League client, but no code in the app. Steps 1.5 to 1.7 change things in League: a setting and an extra rune page. Put both back afterwards.

- [x] 1.1 Save the answer to `GET lol-perks/v1/pages`. Check that the user's pages have `isEditable` on and `isTemporary` off, because the rune picker already depends on it.
- [x] 1.2 Request the recommended pages of a few champions outside of champ select, for example Briar in the jungle on map 11. Try upper and lower case positions, a role the champion is rarely played in, no role, and map 12 (OQ1, OQ2).
- [ ] 1.3 Compare the answers with what the client shows in champ select, including the order (OQ3).
- [x] 1.4 Not needed, 1.2 wasn't refused: repeat 1.2 in a custom game or practice tool champ select.
- [ ] 1.5 Read `rune-recommender-auto-select`, and see what the client does with it on and off (OQ9).
- [ ] 1.6 Create a page from a recommended one, with and without `isTemporary`. See whether it takes a slot, is selected, and still exists after champ select (OQ4).
- [ ] 1.7 Change that page to the runes of another champion, select it, and then delete it.
- [ ] 1.8 Write the results here, with the answers as test data without any account details. **Stop here if 1.2 doesn't work**, and decide whether this is still worth doing.

### Phase 2: the requests

- [x] 2.1 Add the recommended pages request, and creating and changing a page, to `ILeagueClient` and `LeagueClient`. Pin each request in `LeagueClientTests`.
- [x] 2.2 Add them to `FakeLeagueClient`, including the case without a free slot.

### Phase 3: use them in champ select

- [x] 3.1 Save "Recommended" as the runes of a pick, without a rune page id. `ChampionPick.Runes` is a name and an id now, so give it an id that League doesn't use. Older versions of the app must not send it to League.
- [x] 3.2 When such a pick is used, request its runes, put them in our page and select that page (OQ4, OQ7).
- [x] 3.3 Do that again when the pick or role changes. If a request fails, try again on the next poll, but not forever.
- [x] 3.4 Leave the runes alone if there is no recommendation or no free slot (OQ5).
- [x] 3.5 Tests: the first pick, a banned first pick, a role swap, no recommendation, no free slot, and that the user's own pages are never changed.

### Phase 4: the screens

- [x] 4.1 Add "Recommended" to the rune picker, in both languages (OQ6).
- [x] 4.2 Leave our own page out of the list of the user's pages.
- [x] 4.3 Update `README.md`, where this is listed under Planned, and `docs/main-logic-workflow.md`.

### Phase 5: check it in a real game

- [ ] 5.1 The right runes are selected for a champion and role, the same as the client recommends.
- [ ] 5.2 They change when a banned first pick moves to the second one.
- [ ] 5.3 After the game, the user's own pages are unchanged and there is at most one extra page.

## Not included

- Collecting usage data, or reading it from sites such as op.gg or u.gg. Only worth looking at if phase 1 fails.
- Building or changing rune pages in the app. That is the "Manual runes creator" in `README.md`.
- Recommended items.

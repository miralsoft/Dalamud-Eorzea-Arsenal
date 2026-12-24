# Project state (living)

> The complete in-repo memory so an AI/contributor on another machine can continue without losing
> context (R3). Keep this current **in the same commit** as the change it describes.

_Last updated: 2026-12-24._

## Status: 2.0 built in `release/v2.0.0` (local), the whole interface on ArsenalUI; reviewed in game, rework under way. 1.3.0 is the release players have (tag `v1.3.0`, 2026-11-29).

2.0 is a redesign only; the concept, the operator's decisions of 2026-12-19 and the state of every page are in
`docs/agents/ui-2-0-redesign.md`. Done: ArsenalUI 1.1.0 with its host and licences; one main window with a
navigation rail, a toolbar (state, push now, main switch), a command palette and the first start inside it;
every page drawn with ArsenalUI (no 1.x window is left in it); the quantity question, problem report, image
view and developer window as small `ArsenalWindow`s; the BiS overlay in the theme; a launcher icon and the
server info bar entry on the library's; version 2.0.0 with its release notes (date set when it ships); a test
that every text key is used, after removing fifty-two unused ones. The ArsenalUI gaps are collected in the
concept and handed over in `docs/agents/prompts/arsenalui-gaps-2-0.md`.
**In-game review of 2026-12-19:** the operator went through every page; findings, evaluation, decisions and
the order of work are in `docs/agents/ui-2-0-review.md`. 2.0 ships only when the whole interface is finished
and right (no interim version, no new features). The plugin builds no workaround for what ArsenalUI gets
wrong. Done: step A, the real bugs; step B, ArsenalUI 1.2.0 (prompt `docs/agents/prompts/arsenalui-1-2-0.md`,
released 2026-12-20, pinned); step C, every page on ArsenalUI 1.2.0 (shell, gear, review/goals/relics, teams;
see the "Done in" sections of the review file); step D, ArsenalUI 1.3 tested before its release: rounds 2 to 4
in game, every gap handed over (`docs/agents/prompts/arsenalui-1-3-0.md` items 4 to 34,
`arsenalui-1-3-0-preview-fixes.md` items 35 to 68), all answered in ArsenalUI's report; the plugin pins the local
prerelease `[1.3.0-preview.19]` with everything adopted (round 4 closed by the operator 2026-12-20). Left:
the screenshots and tests on the preview, the frame cost (same four views), the release date of the 2.0.0
note; at the end, right before the release, ArsenalUI 1.3.0 on nuget.org and the switch below (operator,
2026-12-24: it has nothing to do with the screenshots), then the release.
**State of 2026-12-24:** every function is tested in game on preview 16, the help texts are written (DE/EN). Items 69 to 81
came back with preview 17, which is pinned. Left: the last pictures, the developer tools test and the frame cost.
The code sweep is done: the CHANGELOG entry says what differs from 1.3.0 instead of keeping a diary, ADR 0007, README,
and the findings of four reviews (S1 to S15 in `docs/agents/ui-2-0-review.md`) are fixed, not yet seen in game.
The collection is read in slices of a millisecond per frame; the first read logs its cost ("Collection: read ..."), still to be
seen in game. Dalamud's hitch warnings of about 60 ms at the load and one minute later are not that read (it does not run in
`OnFrameworkUpdate`); the first goals request, started in the framework update, was the suspect,
and every request now goes on in the background before HTTP does anything (`ApiClient.LeaveCallerAsync`). To see in game.
Preview 17 showed ImGui's "Debug" window with the BiS window, and lines in plain tables lost their centre
line: items 82 to 84 of `docs/agents/prompts/arsenalui-1-3-0-preview-fixes.md`, answered by preview 18; seen in game (2026-12-24), both are gone.
Preview 19, pinned, answers items 85 and 86 (a match of the settings search beside its heading, a style left after a page error). To see in game.
The 2.0.0 note opens with the new design as an addition, and has no "Improved" part (operator, 2026-12-24).
The csproj names the ArsenalUI version once; its licences come from `$(PkgArsenalUI)`.
The operator wants to release on this day. The website prompt is a draft (`docs/agents/prompts/website-help-2-0.md`).
**The pass before it (operator, 2026-12-20):** one pass in game for the English help screenshots and every function
together, against the dev server (the operator switched the plugin to dev), from
`docs/agents/test-and-screenshots-2-0.md` (first start without a connection, every page, errors on purpose). The
lead's code sweep (stale workaround comments, CHANGELOG and release notes against what ships, the diff against
1.3.0) and the dev probe come after, when the operator asks.
**Before the release:** while testing ArsenalUI 1.3 the plugin may pin a local prerelease `[1.3.0-preview.N]`
from `../local-feed` through an untracked `nuget.config`; switch back to `[1.3.0]` from nuget.org and delete
that `nuget.config` before 2.0 is pushed (CI cannot see the local feed).
Later: the minimap anchor for the launcher (optional `ArsenalUI.GameUi`). The foundation alignment to 6.2.0
runs on its own branch and joins `release/v2.0.0` later.

## Previous: 1.3.0, the release of 2026-11-29, for server 1.5.

1.3.0 brings what server 1.5 hands over in `BIS-Searcher/docs/plugin/prompt-1-5-overview.md`, one
contract per piece: the armoire in the inventory sync, relics, the currency sync, times and polls, drop
reports and spots for the world database. The open questions went to the server side on 2026-11-22 and
came back answered (server branch `feat/plugin-answers-1-5`): features are recognised from `features`
of `GET /version`, never from `app_version`; the currency sync has its own switch, on by default and
independent of the inventory sync, and replaces `PUT /me/tome-balance` only on a 1.5 server;
`game_version` takes the client's build string; a drop is everything in a duty's loot chest
(`seen: chest`, once, even when the player wins it) plus what arrives without a chest
(`seen: received`); `zone_id` is `TerritoryType.PlaceName` and territories with several maps are left
out.

Built for 1.3.0, branch by branch (all now in `release/v1.3.0`):

- `feat/server-features-armoire`: `ServerFeatures` and the armoire as its own scope.
- `feat/currency-sync`: `CurrencySyncService` with `GameCurrencySource`, the ids from `currencies` of
  `GET /gear/tracked-items`, the switch "Währungen" (`SyncCurrencies`, formerly "Tomesteine und Scrips", on by default). Sends
  after a gear or inventory sync that went through, and on a change seen by a look every minute, held to
  five minutes; the look follows the "when" switches, so with every automatic switch off the counts go
  up only after a sync the player started. A 404 waits for the next gear sync and sends once more; the
  switch also covers `PUT /me/tome-balance`, which is not called at all on a 1.5 server. To check in the
  game: the scrip counts against the currency window.
- `feat/absence-times`: the absence form of the Teams window takes hours and a level where the server
  lists `team-availability` (`AbsenceRules`); before 1.5 it stays the form of Phase D. An absence for
  every team (`team_id` 0) is shown but not edited there; it belongs to the player's own times, which the
  "Zeiten" tab of the next branch reads from `GET /me/availability`.
- `feat/relics`: the relic view as its own window, opened from the status menu where the server lists
  `relics`. Without a known server character id it asks `GET /me/relics` without one, which is the
  account's active character. The version bump to 1.3.0 and the release notes come last, once every
  piece is in, so the notes describe the whole release.
- `feat/times-polls`: the "Zeiten" tab of the Teams window (`TimesView`) and the waiting count on the
  Teams entry (`WaitingCounter`). `GET /me/polls` is read in both shapes (`{ polls }` as the contract
  writes it, or inside `data`), since the contract's example has no envelope. Writes whose answer the
  view does not need (answers, weeks, "not tonight", deletes) take any 2xx and read again. "Not tonight"
  asks once before it goes, because the team is told.
- `feat/drop-reports`: the consent dialog of 1.3.0 (`ConsentWindow`, `ReportConsentAsked`), the report
  switch (since 2026-11-27 one switch `ShareReports` for drops and spots, at the operator's request), the installation id (config version 4; made outside the version step, since a fresh config
  starts at 4), and the drop reports (`DropLedger` pure, `ReportUploader<T>` shared with the spot reports,
  `GameDropWatcher` reading `Loot.Items` once a second in an instanced duty). To check in the game: the
  `content_id` the log names when a duty starts (the Underkeep should be 101), that a chest piece is
  reported once and not again when won, and when the loot list empties.
- `feat/world-reports`: the spot reports (`WorldSpotter` and `WorldWantedCache` pure, `GameWorldWatcher`
  reading `IObjectTable` and `IFateTable` every two seconds). The map coordinate is
  `41 / s * ((world + offset) * s + 1024) / 2048 + 1` with `s = SizeFactor / 100`. To check in the game:
  that a reported spot matches the map's coordinates for that person, and the zone id the log names
  (Shaaloani should be 4508).
- `feat/release-notes-1-3-0`: the version is 1.3.0, the eight release notes are in `ReleaseNotes.cs` and
  `changelog.json`, and the CHANGELOG heading carries the date. The date is the shipping day, set in the
  release preparation of 2026-11-29 (live reports server 1.5.0 with every feature); if the merge slips
  past that day, the date moves with it.

Every piece of 1.3.0 is built and tested in game on dev (2026-11-22). On the same day all branches above,
plus `fix/consent-dialog` (the question waits for a quiet moment, ignores Escape, has a menu entry),
`docs/foundation-5-3-0` and `feat/absence-on-events` ("Away" on events an own absence covers), were
fast-forwarded into `release/v1.3.0`, `main` was merged in for the Dependabot updates (#22, #34), and the
branch was pushed. The feature branches are deleted. PR #21 is closed; its one live document is now
`docs/agents/prompts/gearset-plugin-briefing.md`. The server side fixed the one bug the test found (branch
`fix/answer-over-absence`): what the player said last counts between an answer and an absence, so the
"Away" mark shows only where the server answers "no". Added after that on 2026-11-24, straight in the release branch: the currency switch is "Währungen"
(the server's wallet puts gil, seals and the other currencies on the list), the relic window looks like
the website's page, and the BiS lines can go into the game's own tooltip (ADR 0006, `GameTooltipBis`,
a choice next to the window; to check in the game: field 13 is the description, the colours read on the
light and the dark tooltip). Then the goals (server feature `goals`, contract-goals.md): learned unlocks of goal items via
Dalamud's `IUnlockState` and `PUT /me/unlocks`; the tracked list read again on a manual sync and on a new
key; opened storages sent even when empty; PvP not watched for drops; the drop watcher notes the
inventory only after arrival and logs each report by name (a Mistwake run showed 6 false "received"). Then the collection (`unlock-collection`, own consent "Sammlung"): one kind a call, full reports by the
rules of contract-goals.md, the login check against the server's `learned` kept after every report (the
plugin side's proposal, confirmed by the server on 2026-11-27). Turning it off deletes nothing on the
server (contract revised 2026-11-27: `DELETE /me/unlocks` is the website's and answers a key with 403);
only the local records go, so turning it on again starts with a first sync. Not yet on dev when built. Then the goals to
read and write (`goals-progress`, `goals-from-plugin`): `GoalsService` (pure; the menu choice decided from the
goals last read), `GoalsWindow` (open, "Was noch fehlt", done; remove after a second click), the team tab
"Ziele" (memory only) and `GoalContextMenu` ("Als Ziel hinzufügen" / "Ziel entfernen" on an inventory slot or
the hovered item of another window). Both on dev 2026-11-27; to check in the game. Refined 2026-11-28 with the operator:
"add" only for what is still to get (never learned; a single thing only outside the own storage; something
that stacks anywhere, with a quantity), shops and exchanges sync on closing, "Im Besitz" on every goal. Then
`unlock-kinds` (server 2026-11-28): the collection takes ten kinds, and an item to learn is a goal to learn or
to collect (`purpose`). Then the goals in the item tooltip (`GoalHints`): the goal itself and
what a goal costs, beside the BiS block, following its placement. Then the goals of a team (`team-goals`,
server 2026-11-29, contract-team-goals.md): "Aus deinen Teams" in the goals view, the team's goals in the
team tab with the answers (`TeamGoalRules`: own characters, the same player's other characters by their
`user_id`, everybody with `may_manage`), "Als Teamziel festlegen" in the context menu; decided with the
operator: any item but gil and currencies, teams that have it already left out, a submenu for several teams,
"Habe ich schon" on a goal to learn after a second click, the team's goal in the tooltip, the duty as a link.
To check in the game. Then the achievements and job levels (`achievements`, contract-achievements.md,
`AchievementSyncService`): decided with the operator 2026-11-28, the plugin only reads what the game has
loaded and never requests the list from the game server (the settings ask to open the window once), and
a level-up is reported too, within the five-minute spacing. The day is the UTC day. Answered for the
server: `character.world` is always the home world (`IPlayerState.HomeWorld`), the plugin knows no
Lodestone id. On dev 2026-11-28: the game holds nothing before the window is opened (not even the last
five); after it, the full list (1740) went up, which the server counted as unknown (its game data not
imported yet); the levels went up with the client's German letters first, fixed to the English sheet, and
then all 34 were taken. The log line's id is right (3246 earned, sent with its day). Decided with the
operator: an answer with `unknown` ids sends everything again an hour later; after the server's import the
retry went through, the server holds 1741, 0 unknown, and ticked 29 relic stages. Achievements done.
Since: a team goal on something stackable asks how many each character needs; the server's new goal area
`exchange` (Tauschmittel) is known, and such a goal shows what it buys (`buys`) in the goals window.
The goals window has "Aktualisieren". "Menge ändern" on a team's open goal to collect (`team-goals-qty`).
The goal's source line (`goals-source`) replaces "Kein Weg mit Kosten bekannt", and "Teilen" chooses the
teams that see an own goal (`goals-share-from-plugin`). All three checked on dev with unchanged values
(PATCH and PUT 200); seen working in game 2026-11-29. Then: "Menge ändern" only on something collected in
numbers (stacks, unlocks nothing, not unique), and "Als Teamziel festlegen" beside an item members share
for a member who may manage the team's goals, when it is no open goal of the team yet; seen in game.
From the server's 2026-11-29 prompt: error texts in the reader's language (`message`), the `User-Agent`
on `POST /device/code`, `single` for "Menge ändern", "Erledigte entfernen" (`goals-clear-done`) and
"Für dein BiS" (`for_bis`). Not yet testable: dev does not list `goals-gear-area` or `goals-clear-done`
yet. Every 1.3.0 change is now in the release notes, for the operator to read through.
Then: relic series newest first, and "Restore defaults" in the settings (Display tab, after a question;
values from a fresh `PluginConfig`, connection, main switch, notice and characters kept). The help is
being redone: the operator takes English screenshots from a list kept locally under `docs/help/`.
Defaults changed (operator, 2026-11-29): everything the plugin sends starts on (main switch, push moments,
inventory with retainers, collection, weekly, teams, currencies, BiS in window and tooltip); only the drop and spot reports stay off
until the consent dialog. This departs from the website's 1.5 contracts, which said off by default; a prompt
to align them was handed to the website side.
The crystal container (own and retainer) is read now, so clusters of a crafted goal count; the game's
context menu finds the item in shop lists (last hovered item within a second). The goal entries of the
context menu are shared (`GoalItemActions`) and also offered on a right-click in Gear vs BiS, the purchase
advisor, the goals window and the team window. A BiS piece that is a goal is marked under its line
(tooltip, Gear vs BiS, advisor). Not yet seen in game.
Learned from the dev deploy of server 1.5 (2026-11-29): for about an hour dev answered `GET /version`
without `features` and the drop intake with 409, so the plugin offered nothing for up to half an hour after
and silenced the drop reports for a day. Now "Test connection" reads the features again, and a change in
the features list that names the reports ends a closed-intake wait (409) at once; the rate limit's wait
stays.
Learned from the first start on live (2026-11-29): the collection went in full at once, but live's catalog
was not imported yet and kept nothing; the next start saw matching counts (0 and 0) and sent nothing. Now a
kind whose server holds fewer learned than this machine reported goes in full again at the next look, and a
short full report is looked at again after an hour within the session.
Release prepared 2026-11-29: date set in `ReleaseNotes.cs` and the CHANGELOG, `changelog.json`
regenerated. Next: the PR into main,
merge and tag in one sitting, the release-note date set to that day.

The foundation moved from the 3.3.0 this repository was audited against to 5.3.0. The Dalamud profile
and blueprint are unchanged; `foundation-compliance.md` carries the 5.3.0 pass (2026-11-22): two new
findings (21: the C# check of C-03 and the IDE0005 line; 22: no `project.md` declaring the committing
identities), the rest holds or does not apply. Both stay parked with the other twenty.

## Previous: 1.2.0, the release of 2026-10-10. Players go from 1.0.0 straight to it; 1.1.0 is skipped.

1.2.0 reaches `main` through the single PR from `release/v1.2.0` and is tagged `v1.2.0` in the same
sitting, once server 1.4 is live. Before that it was walked through on dev in a rehearsal of the go-live
on 2026-10-10: live data on server 1.3.2, the first push with 1.2.0 and its reconciliation, the server
update to 1.4 (no row changed; a catalog left out of the dev deploy was caught and corrected), the
first push against 1.4 (`hq` arrived on every piece, nothing parked, no duplicates), the line-up after
a refresh of the team list, and the whole delete path: locked without `gear:delete`, free after allowing
it on the website, exactly one row removed. The rehearsal found one plugin fault, the key-scope answer
held across a server update, fixed in #31 before the release.

1.1.0 was merged into `main` on 2026-09-13 (PR #24, `768a5ff`) and **announced** the same day, because
the website reads `changelog.json` from `main`. It was never tagged, so it was never **installable**:
the index at `xivarsenal.app/plugin.json` still serves 1.0.0. On 2026-10-03 the operator decided not to
tag it after the fact. Everything in it ships with 1.2.0, and its notes stay as published. The rule
that came out of it, merge and tag in the same sitting, opens "Cutting a release" in
`docs/operations/build-test-release.md`.

From 1.2.0 on, nothing reaches `main` except through a release branch, and a branch reaches the release
branch only when the operator asks. 1.2.0 waits for server 1.4 on live, because its notes promise the
team line-up that only arrives there.

**In 1.2.0: Phase E, team line-up** (`feat/team-lineup` against `release/v1.2.0`). All five
steps are built: the line-up and coverage reads, what each team needs in the picker, the line-up tab, who
is in on each upcoming date, and the invitation link. The link is offered only when the team's
`capabilities` list `manage_members`, and a 403's cause is read from `missing_scope` or
`missing_capability`, never from a field's presence or the text of `detail`. The server shipped both to
dev on 2026-09-27. The line-up tab was seen in game in the rehearsal of 2026-10-10; there is no
recorded answer for the invitation itself, so its shape rests on the briefing alone until it has been
seen.

**Also in 1.2.0, by the operator's decision of 2026-10-04: BiS for crafters and gatherers**
(`feat/crafter-bis`, contract revision 21 in its third pass). No separate 1.3.0, because 1.2.0 has not
shipped. Built: `hq` on every pushed piece (`true`/`false`, a missing field means unknown) with the
payload limit at 128 KB; the crafter rows of `/gear/bis` in the BiS window (level, source with link,
"based on" with the swapped slots, totals named from the game's BaseParam sheet, the meld plan in slot
order); `CraftStats`, a 1:1 port of the web's `pieceStats`/`meldSatisfies`/`meldMatch`, computed with the
answer's `craft_tables` and tested against the shared `meld-match-cases.json`; the HQ rule (worn NQ where
HQ is wanted is not reached, unknown HQ is not held against the player); the purchase advisor withheld
for `craft:` targets, with a 422 `craft_target` remembered so it is not asked again every frame. Combat
rows compare as before. A currency sync is **not** in it: the server struck it from revision 21 until it
has a section of its own. The server work is on its `feat/crafter-bis`, local and not on dev as of
2026-10-05, so there is no recorded answer with a crafter row yet; the shape rests on the contract's
example and the server code (`CraftTargets::resolve`, `meta`, `tables`). That code writes an empty map as
`[]`, which `LenientMapConverter` reads as empty.

1.0.0 shipped. The branch `feat/stable-gearset-identity` carried 1.1.0: gearsets have a server-minted
identity, the reconciliation window is in, the plugin names a job the game added after the release, and
everything below was walked through in game on 2026-09-12 and 2026-09-13.

**What was verified in game**, so that nobody repeats it and nobody assumes more than was done: all four
resolution rungs, the cross-check firing and not falsely firing, a doubled identity withdrawn from both
claimants, all six reconciliation verbs, the question card, the candidate picker, bulk booking with a row
struck out, the window opening and closing by itself, set numbers, role groups, the grid view, the
settings page, persistence across reloads, a second character including the migration path from a build
without gear keys, switching characters both ways, and Beastmaster synced end to end the day the server
accepted `BST`.

**What was not:** the login switches (the operator does those separately), a hand-made row offered as a
resemblance, and crafter/gatherer BiS, which does not exist yet.

The four CI gates were run against a **fresh clone** rather than the working tree, where the format check
reports sixteen thousand line-ending failures that do not exist. Two real violations were hiding behind
that noise. Judge the format gate from a clone, never from the working tree.

### Done
- Repo scaffolding: `.slnx`, two projects + tests, `.editorconfig` (CRLF, naming), `global.json`
  (.NET 10), `.gitignore`.
- **Core (`EorzeaArsenal.Core`)** — abstractions, models/DTOs, `EorzeaJson` (snake_case,
  literal dict keys), `ApiClient` (device flow + `PUT /gear` + `GET /version`, full 4xx/429
  mapping, no body logging), `ConnectionService`, `GearSyncService` (single in-flight + coalesce,
  throttle/back-off, validate-before-send), gear mapping (`JobMap`, `EquipmentSlots`,
  `ItemIdNormalizer`), `CidHash`, `GearValidator`, `GearSanitizer`, `Localizer` (DE/EN).
- **Plugin (`EorzeaArsenalPlugin`)** — thin entry point, `GameGearSource`
  (`RaptureGearsetModule` via `IPlayerState`/`IClientState`/`IFramework`/`IDataManager`),
  `PluginConfig` (versioned + migrated), `ConfigStore` (`ITokenStore`/`IApiSettings`),
  `PluginLogAdapter`, `ConfigWindow` (ToS opt-in, language, base URL + test, connect/paste/
  disconnect, push options). Triggers wired: `/xivarsenal` (manual), login (`PushOnLogin`), and a
  throttled auto-push driven by `IFramework.Update` (requests at most once/min; the service then
  enforces the min interval + unchanged-skip). A dedicated gearset-change event is **not** hooked —
  the periodic auto-push + unchanged-skip covers "push when something changed".
- **Tests** — 74 passing: cid_hash vectors, job/slot maps, item-id normalize, validation,
  sanitizer, ApiClient (handler-scripted incl. 401/403/409/422/400/429 + Retry-After + network),
  ConnectionService (device flow/expiry/deny/cancel/paste/disconnect), GearSyncService (sent,
  not-connected, not-logged-in, unchanged, throttle, back-off, invalid-local, **coalescing/P11**).
- Build green (0 warnings), `dotnet format` clean, DalamudPackager produces `latest.zip` + manifest.
- Docs: README, CHANGELOG, AGENTS, this state, handoff, ADRs 0001–0005, operations guide.

### Added after the initial implementation (in-scope, no API change)
- **Status window** (`StatusWindow`): last push/outcome/`request_id`, rate-limit countdown; quick
  actions push-now, preview, open-web-app, open-settings. Opens via the Main UI button.
- **Per-character opt-in** (`PluginConfig.Characters` keyed by `cid_hash`; gated in the plugin).
- **Gearset-change detection**: `GameGearSource.ComputeGearsetSignature()` + debounced
  framework-tick trigger (`PushTrigger.GearsetChange`), still bounded by the sync throttle.
- **Scope check** after Test connection (`ScopeUtil.HasGearWrite` over `/version` scopes).
- **Toasts** (`IToastGui`), **log verbosity** (`PluginLogAdapter` + `LogVerbosity`), **web app URL**.
- `GearSyncService` now exposes `LastReport` / `LastSuccessfulPushUtc` / `IsRateLimited` for the UI.
- In-game verified so far: connect (device-flow/paste) + `/version` test + `/xivarsenal` push.

### Gear vs BiS (Feature A) — implemented (API contract published 2026-06-13)
- Keys now carry `gear:write gear:read`. New read path `GET /gear/bis` (optional `?cid_hash=`).
- Core: `BisResponse`/`BisGearset` models, `IApiClient.GetBisAsync`, `ApiErrorKind.NotFound`,
  pure `BisComparer` (match by gear_index+job; rings L/R interchangeable; materia multiset).
- Plugin: `BisWindow` reads live gear → `GET /gear/bis` → renders per-slot diff; opened from the
  status window. 403→reconnect, 404/empty→"no BiS pinned" messaging.
- **BiS hover overlay**: shared `BisService` (Services/) caches targets + comparison + reverse
  item lookup; `BisTooltip` (UI/) draws a safe ImGui overlay on `UiBuilder.Draw` using
  `IGameGui.HoveredItem` (no native-tooltip manipulation, P2/P6). `BisWindow` refactored onto
  `BisService`. Cache kept warm via a throttled framework-tick refresh. Toggle: `ShowBisTooltip`.
  Native-tooltip integration intentionally deferred (operator chose overlay-first).
- **Live equipped materia**: `GameGearSource` reads the active gearset's items + materia from the
  `EquippedItems` container (live), so melding without re-saving is sent/detected; the change
  signature folds the equipped container in too. Non-equipped sets keep their saved snapshot.
- **Device-flow UX**: opens `verification_uri_complete` (RFC 8628, fallback `verification_uri`),
  auto-copies `user_code`, copy button (FontAwesome) + "Open browser again". No programmatic approve.
- **BiS overlay** now docks beside the native `ItemDetail` addon (via `IGameGui.GetAddonByName` →
  `AtkUnitBasePtr.Position/ScaledWidth`) and shows only the current gearset index
  (`GameGearSource.GetCurrentGearsetIndex`).
- **Feature B (inventory) stays deferred** to `protocol_version: 2` (see agent memory).

### Next / open
- **A refused review decision now says why** (`fix/review-refusal-says-so`, for 1.2.0). Until then
  `ReviewWindow.AfterCall` returned in silence on anything but a missing route, so a refused click looked
  like a dead button. `ReviewService.LastError` keeps the error, `ReviewRules.RefusalOf` names the cause
  from `missing_scope` / `missing_capability` (never from `detail`), and the window shows one sentence.
  It matters from server 1.4 on: deleting needs `gear:delete`, and keys paired before the split are never
  topped up, so their delete is refused with `missing_scope: "gear:delete"`. No release note: 1.1.0, the
  version with the silent window, was never installable, so no player saw the fault.
- **The key's own scopes come from `GET /device/key`** (`feat/device-key-scopes`, for 1.2.0, on top of
  the refusal fix). `KeyScopeService` asks once per key and holds `Known`, `NotOffered` (404, a server
  before 1.4) or `Failed`. Only a known list without `gear:delete`, or a 403 that named it, locks the
  delete verb: the button stays visible, disabled, with the sentence how to get the right. A 404 or a
  failed question checks nothing and lets a 403 decide, because on a pre-1.4 server deleting works
  without the scope. "Verbindung testen" now judges `gear:write` from the same answer; it used to check
  the `/version` scopes, which are the server's catalogue and so could never fail.
  `NotOffered` used to be held for the session; the live rehearsal on dev on 2026-10-10 showed the cost:
  the reconciliation window had been opened while dev was on 1.3.2, the server then moved to 1.4, and the
  delete stayed live for a key without `gear:delete` (a 403 would still have refused it). Since then a
  404 is asked again on each opening of the window (`fix/key-scopes-recheck`), until the server answers.
- **Waiting on the server, not on us:** nothing. Both open questions of 2026-09-12 came back. `BST` is in
  the job table since version `2026-08-22`, and `orphans[].similar[]` is now guaranteed never to name a
  row that is not in game. The hazard handed over with the first, a client that cannot name a newly
  added job still declaring `scope: all` and having its row parked, was already answered in the contract
  ("What the client can name", since 2026-08-22): the push may carry `named_jobs[]`, and the server parks
  only rows of those jobs. This was recorded here as open until the server pointed it out on 2026-10-09.
  From 1.2.0 every push sends it (`GearPayload.NamedJobs`, the codes `JobMap.ValidCodes` holds: the
  compiled floor plus what the game's sheet taught it, never the server's table), and never as `[]`,
  which the server reads as "did not say".
- **`pluginmaster.json` is no longer in the repo** (2026-09-13). It is build output: the release workflow
  generates it from the built manifest at tag time and attaches it to the release, and that attachment is
  the URL players give Dalamud. The committed copy was read by nobody and had sat at `0.4.0.0` through
  two releases. It is in `.gitignore` now, so a local release rehearsal does not put it back.
- **CI:** workflows run on `windows-latest` with the Dalamud distrib download. **CodeQL** is active
  (`codeql.yml`, free on the now-public repo); actions are SHA-pinned + Dependabot-managed.
- **Custom repo:** the release workflow ships `pluginmaster.json` + `latest.zip` as **release
  assets** (no push to `main`); users add `releases/latest/download/pluginmaster.json`.
- **Deferred (design only, do not build yet):** pairing-code connect path. (Inventory upload is
  implemented — opt-in, Phase 2b.)
- **Plural seams outside the reconciliation window.** Around a dozen strings still count with a bracketed
  suffix: `PushSuccess` ("{0} Gearset(s) übertragen"), `PreviewHeader`, `StatusGearsetIdentityAmbiguous`,
  `StatusGearsetIdentityPositional`, `InventorySuccess` ("Gegenstand/Gegenstände", "Bereich(en)"),
  `WeeklySuccess`, `AdvisorWhenWeeks`, `AdvisorWhenBooks`, `AdvisorNoSteps`, `BisNeedsWeeks`,
  `BisNeedsUnknown`. The reconciliation window was cleared of them in 1.1.0 by splitting each key into a
  singular and a plural and choosing in the caller; the rest of the plugin was deliberately left alone,
  because touching it there would have mixed a cosmetic sweep into a feature branch. Same fix: one key
  pair per string, both catalogues, and the caller picks. Note German has cases the suffix hides, so
  `InventorySuccess` needs "einen Gegenstand" and not just a swapped ending.
- **Whether a job has BiS lists now comes from the server** (`feat/bis-per-job`, for 1.2.0). From server
  1.4 on, `GET /gear/jobs` carries `"bis": true|false` per job; `JobMap.HasBisCatalogue(code, table)` takes
  that word when it is there and falls back to the compiled rule (combat, not a base class) when the
  field or the job is missing. The BiS window reads the cached table, so the day the website adds crafter
  lists a carpenter is told "nothing pinned yet" rather than "nothing to pin". Live did not send the field
  on 2026-10-03.

## Key facts
- Build needs **.NET 10 SDK** + local Dalamud dev libs (`%AppData%\XIVLauncher\addon\Hooks\dev`,
  Dalamud 15 → `Dalamud.NET.Sdk/15.0.0`, .NET 10 target). Don't hand-pick versions (P6).
- `dotnet format` does not accept `.slnx` yet — run it per-project.
- Commit author: **Sanaka** (`20637644+miralsoft@users.noreply.github.com`, repo-local identity);
  **never** add an AI co-author (R34).

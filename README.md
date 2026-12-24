# Eorzea Arsenal — Dalamud Plugin

Reads your **FFXIV gearsets across all jobs** and pushes them to your
[Eorzea Arsenal](https://github.com/miralsoft/Dalamud-Eorzea-Arsenal) account so the web app can
show *"my gear vs BiS"* for every job. The plugin's job is intentionally small: **connect once,
then push gear**.

> [!WARNING]
> **Third-party tool notice.** Dalamud and third-party tools officially **violate the FFXIV
> Terms of Service**. Using this plugin is **at your own risk**. Nothing leaves your machine until
> you accept this notice in the settings and connect your account.

## What it does

- Reads every in-game gearset (all jobs) via `RaptureGearsetModule`.
- Computes a stable, privacy-preserving character id (a salt-free SHA-256 hash of your
  ContentId — the raw ContentId is **never** sent).
- Pushes the gearsets to the API with a single `PUT /gear`. Re-pushes update in place.
- Everything sits in **one main window** with a navigation rail: overview, gear, reconciliation, goals,
  relics, teams, sharing, settings and what's new. A **launcher icon** on the screen opens and closes it.
- Shows **"Gear vs BiS"** for every set and the BiS information at an item's tooltip, plus a compact status
  entry in the **server-info bar** (DTR): time since last push, click to open the main window
  (toggleable).
- A **gearset reconciliation** page, which opens by itself when there is something
  to answer. Identity is minted by the server and travels with the set, so
  reordering, renaming and re-gearing no longer move a pinned BiS target, a team share or a hidden flag.
  Where it is genuinely unclear which stored set a live one is, the plugin **asks instead of guessing**:
  one card per question with the two sets side by side, and six answers (link, new, ignore, reopen,
  release, delete). Sets the game no longer has are listed with what hangs on them, so keep-or-delete is
  a decision rather than a guess. A job the game adds after a release names itself from the game's own
  `ClassJob` sheet; whether it may be **sent** still rests with the job table the server publishes.
- A **purchase advisor** (`/xivarsenal advisor`): what to buy next for a pinned target, with its
  tomestone price, whether you can afford it now or in N weeks, the vendor and the material per step.
- A **diagnostics log** (`/xivarsenal log`) with copy/clear for support.
- A **"what's new"** page (`/xivarsenal whatsnew`) summarising what each version changed in plain
  language; it opens once after an update.
- Bilingual UI (**Deutsch / English**).

It also uploads which **owned, equippable items** you have (equipped, armoury, bags, saddlebag,
glamour dresser and armoire, plus your **retainers**, scanned when you open them at a summoning bell)
so the web app can tick off what you already own. Only equippable items and the items the website
tracks are sent; your manual web-app markings are never touched. Both are **on by default** since
1.3.0, can be switched off in the settings, and need an `inventory:write` key (reconnect if an upload
reports a 403).

It also fills your **weekly checklist** automatically: weekly tomestones, Custom
Deliveries, per-floor **Savage loot**, the **Unreal** trial, **Wondrous Tails**, and the **normal**
and **alliance** raid clears are read from the game and merged into the web app so you never have to
tick them by hand. It only ever sends values it can read with certainty and only what changed, so
your manual entries are never overwritten. It is **on by default** since 1.3.0 and needs a key with
`characters:write` + `gear:read`.

It also offers a **Teams companion** (`/xivarsenal teams` or "Teams" on the rail): your teams'
**calendar** with in-game **RSVP**, **mit cheat sheets**, a **content hub** (images shown inline,
links/PDFs open in the browser), the **farm** overview (who needs what), **FFLogs**, and your own
**absence** management, plus in-game **toasts** (with sound and a clickable link) for new loot, event
reminders and newly planned events. It only reads and renders what the server sends and only writes your
own RSVP/absence. It is **on by default** since 1.3.0 and needs a key with `teams:read` + `teams:write`.

Only the **drop and spot reports** (what drops in duties, where missing NPCs, monsters and FATEs stand)
stay **off** until you agree: they go to a shared database rather than serving your own data. The
dialog "What may be sent?" asks for them once.

## Install (custom plugin repository)

This plugin is distributed through a **custom Dalamud repository**, not the official plugin list.

1. In game, open Dalamud settings: `/xlsettings` → **Experimental**.
2. Under **Custom Plugin Repositories**, add this URL, then **Save**:

   ```
   https://github.com/miralsoft/Dalamud-Eorzea-Arsenal/releases/latest/download/pluginmaster.json
   ```

   (This `releases/latest/download` link always resolves to the newest release, so updates are
   picked up automatically.)
3. Open `/xlplugins`, find **Eorzea Arsenal**, and install it.

## Connect

Open the settings with `/xlplugins` → Eorzea Arsenal → settings, or the gear icon.

1. **Accept the ToS notice**. **Enable connecting and pushing** (the main switch) is on by default.
2. Set the **API base URL** — the full URL **including `/api/v1`**. It defaults to the production
   server `https://xivarsenal.app/api/v1`; for local testing use the launcher's URL (e.g.
   `http://127.0.0.1:8080/api/v1`). Use **Test connection** to confirm.
3. Connect one of two ways:
   - **Connect via browser** (device flow): click the button — the plugin opens the approval page
     with the code pre-filled and copies the code to your clipboard, so you just click **Approve**
     (logged in via Discord). The dialog also has a copy button and an "Open browser again" button.
   - **Paste API key** (works today): create a key in the web app at `/me/keys` and paste it.

The issued key is **write-only (`gear:write`)** — it can do nothing except push gear. Use
**Disconnect** to wipe the stored key at any time.

## Usage

- Run **`/xivarsenal`** to push all your gearsets. `/xivarsenal menu` opens the main window,
  `/xivarsenal config` the settings.
- The **toolbar** of the main window shows the last push on every page, with **Push now** and the main
  switch; the **overview** lists what is waiting for you, *Gear*, *Preview* shows what will be sent.
- Optionally enable **Push on login**, **Push automatically** and **Push on gearset change**
  (all throttled — at most one push every few minutes, only when something changed, to respect the
  API's 30 uploads/hour limit).
- **Per-character opt-in**, **toast notifications**, **log verbosity** and a **website address** are
  configurable in the settings.
- **Gear vs BiS:** the *Gear* page reads your pinned BiS targets
  (`GET /gear/bis`, needs the `gear:read` scope your key now carries) and shows a per-slot diff of
  your current gear against BiS. If you connected before this existed, **reconnect** to get read
  access. No BiS shown? Pin one for your gearsets in the web app.
- **BiS on hover:** with *Show BiS info on item hover* enabled, hovering an item that is one of
  your BiS targets shows a small overlay listing the matching slot/gearset and your current state
  (complete / materia differs / different item / empty). It sits next to the game tooltip and never
  modifies it.
- **How to get it:** with *Show 'how to get it' on BiS pieces* enabled, a BiS piece's hover also shows
  where it comes from and what it costs — the fight it drops in with its coffer, or what to trade and
  with which vendor, down the full chain. This is impersonal game data (`GET /gear/obtain`), cached
  for the session, and uses the same renderer as the team farm so the two never disagree.

## Base URL note

The default is the production server **`https://xivarsenal.app/api/v1`**. For **local testing**,
set it to `localhost` with the port the API's launcher printed (it falls back from `8080` to
`8081`, …) — e.g. `http://127.0.0.1:8080/api/v1`. The value is the full base **including `/api/v1`**;
a trailing slash is trimmed automatically.

## Troubleshooting

| Symptom | Fix |
|---|---|
| "Not connected" | Connect via browser or paste a key in settings. |
| "Your key is invalid or expired" (401) | Reconnect. |
| "lacks gear:write" (403) | Use a key with the `gear:write` scope. |
| "already linked to another account" (409) | The character belongs to a different account; this is expected and not retried. |
| "Rate limit reached" (429) | The plugin backs off automatically; try again later. |
| Test connection fails | Check the base URL (must include `/api/v1`) and that the API is running. |

Logs go to the Dalamud log (`/xllog`). The plugin **never logs your API key** or request bodies.

## Building from source

See [docs/operations/build-test-release.md](docs/operations/build-test-release.md). In short:
`dotnet build -c Release` (requires the .NET 10 SDK and a local Dalamud dev install) produces the
plugin and, via DalamudPackager, the distributable zip + manifest.

## Security & privacy

- **What leaves your machine (only after you opt in):** your character **name + home world**, a
  one-way **hash of your ContentId** (`cid_hash` — the raw id is never sent), an optional public
  Lodestone id, your **gearsets**, and — if you enable it — your **owned equippable items**. Never
  your API key, never request bodies in any log, never chat or personal messages.
- **The API key** is stored only in your local Dalamud config on your own machine.
- **Found a vulnerability?** Please report it privately — see **[SECURITY.md](SECURITY.md)**. Don't
  open a public issue for security problems.

## License & attribution

Licensed under **[AGPL-3.0-or-later](LICENSE)**. This is a **non-commercial fan project**.

The interface is built on [ArsenalUI](https://github.com/miralsoft/ArsenalUI), LGPL-3.0-or-later.
Its licence texts and those of the fonts it embeds ship with the plugin under `licences/ArsenalUI/`;
`ArsenalUI.dll` and `ArsenalUI.Core.dll` stay separate, replaceable files.

FINAL FANTASY XIV © SQUARE ENIX CO., LTD. All material used under the
[FFXIV Materials Usage License](https://support.na.square-enix.com/rule.php?id=5382&tag=authc).
FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. This project is not
affiliated with or endorsed by SQUARE ENIX.

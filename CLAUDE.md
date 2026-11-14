# CLAUDE.md: working on creme-servers

Context for Claude Code sessions on this server. Human-facing docs: `README.md`, `docs/`.
Private details (real user names, LAN specifics) live in `CLAUDE.local.md`, which is git-ignored.

## What runs here
One old laptop (Samsung 270E5G, 4 cores, 8 GB; battery installed 2026-11-13) running Ubuntu 24.04. It hosts:
- **Website** `https://mongrol.qzz.io`, behind the Cloudflare proxy. Static files are in `hub/public/`, and `/srv/hub` is a symlink to `hub/`.
- **Skins page** `/skins/`: the static page plus the PHP API. The deployed copy of the API is `/srv/skins-api/api.php`, root-owned; `hub/api/skins/` is only the versioned copy.
- **Game servers**, managed by Pelican + Wings (Docker):
  - CS2 volume: `/var/lib/pelican/volumes/999fb31a-…/game/csgo`
  - Minecraft volume: `/var/lib/pelican/volumes/3d21fc9f-…`
- **CS2 plugin ModoJogo**: source in `plugins/modojogo/`, and `/srv/cs2-modojogo` is a symlink to it.
- **Timers:** `hub-status` (every 30 s), `cf-ddns` (every 5 min), `cs2-update` (every 10 min: auto-updates CS2 and CounterStrikeSharp when a patch is out and nobody is playing; state in `/var/lib/cs2-update/`).

## Everyday commands
| Task | Command |
|---|---|
| Send a CS2 console command / read its console | `sudo cs2-console "status"` / `sudo cs2-console ""` |
| Build and deploy the plugin (hot reload) | `sudo deploy-modojogo` |
| Regenerate the skins catalog | `sudo gerar-catalogo-skins` |
| Snapshot server configs into the repo | `sudo tools/coletar` (dry run: `--check`) |
| Secret scan | `sudo docker run --rm --network none -v /srv/creme-servers:/repo:ro zricethezav/gitleaks:v8.21.2 detect --source /repo --no-banner --redact` |
| Test the site locally | `curl -s --resolve mongrol.qzz.io:443:127.0.0.1 https://mongrol.qzz.io/...` |

**sudo needs the user's password.** Claude has no root of its own. When a step needs root, stop and ask the
user to run the exact command, either with `! sudo …` in the prompt or in their own terminal. Group exactly the
commands that need root into one block, and say what each one does.

## Repo rules (it is PUBLIC on GitHub)
- **Never commit secrets or personal data.**
  - `infra/` and `games/` only change through `tools/coletar`, which redacts and aborts if a known secret appears. Never copy a config in by hand.
  - Pix data (`hub/config/pix.json`, `hub/public/pix.json`, the QR SVG) is git-ignored. Keep it that way.
  - Real login names are mapped to generic ones in `tools/coletar.local.json`, which is git-ignored.
  - Before every push, run gitleaks. Also grep the diff for private hostnames, e.g. `*.ts.net`.
- Commits go out as `filiperf1 <77978003+filiperf1@users.noreply.github.com>`; the repo-local git config already sets this.
- CI (`.github/workflows/ci.yml`) runs gitleaks, builds the plugin and lints. Keep it green.
- The server is the source of truth for `/etc`. Never write `/etc` from the repo.

## Gotchas learned the hard way
**CounterStrikeSharp / CS2**
- Replacing a plugin DLL triggers a hot reload.
- `css_plugins reload X` can fail. Use `css_plugins unload X` and then `css_plugins load X`.
- **Never reload RetakesAllocator while players are online.** It only tracks players who connect after it loads, so
  `!guns` breaks with "valid player" errors until they reconnect.
- A new plugin translation file (`lang/<culture>.json`) is only loaded after a **server restart**. The server language is pt-BR.
- RetakesAllocator stores weapon *indices* into its config lists in `weapons.db`. **Only append** weapons to the end of a list; never reorder or insert.
- The CounterStrikeSharp JSON configs start with a `//` comment (JSONC). Strip it before parsing.
- Plugin build: `dotnet` 10 inside Docker (the `deploy-modojogo` script). `CounterStrikeSharp.API` comes from NuGet, pinned to the server's version.
- **After a CS2 patch** ("seu cliente está desatualizado", `Bad host version` in the log): use the `atualizar-cs2` skill. Lessons:
  the egg can run a **0-byte SteamCMD** and "update" nothing (silent, exit 0); an old **CounterStrikeSharp crashes the server
  when a player connects** (`general protection fault in counterstrikesharp.so`, Wings "crashed state"); Metamod plugins such as
  `multiaddonmanager` can fail to load until a new release (rename its `.vdf` to disable). Detect a patch without root with the public
  `ISteamApps/UpToDateCheck` API. Never paste the startup log whole: it contains the server token.

**Web**
- The CSP is `'self'` only: **no inline `<script>` or `style=""`**. The skins page has its own CSP in `infra/nginx/hub.conf`.
- Cloudflare caches assets. After changing CSS or JS, **bump `?v=` on every page that links them**. Pages and
  versions are listed in each HTML `<head>`.
- PHP-FPM `open_basedir` checks **real paths**. `/srv/hub` is a symlink, so pools must list
  `/srv/creme-servers/hub/...`. That's already done for `skins`.
- PHP rewrites dots in query parameter names (`openid.mode` becomes `openid_mode`). The Steam login parses the raw query string because of this.
- `/minecraft/` must never show the spectator permission, even though it exists in LuckPerms.

**System**
- MariaDB listens on `127.0.0.1` and on the Docker bridge gateway `172.18.0.1`, and only starts after Docker (drop-in).
- `/srv/hub.antigo-*` and `/srv/cs2-modojogo.antigo-*` are pre-monorepo backups. Delete only when the user says so.
- **Power (battery):** on this laptop the machine **dies within seconds (7 to 99 s) when running on battery with deep CPU C-states enabled**;
  with them off it ran 25+ min (tests of 2026-11-13; turbo and bursty load were ruled out). The `cpu-sem-cstates` service
  (`tools/energia/`) holds `/dev/cpu_dma_latency=0` all the time (+14 W, CPU 70-80 C), and UPower is set to `PowerOff` at 8%.
  If you ever remove the service, expect hard cuts on the next power blink. Before the fix, ~10 hard cuts in 4 days also happened
  on AC only. Never test by pulling the cable with the games running unless the user asks; every cut is a hard power loss.

## How to work here
- Check before changing. Prefer the wrappers in `/usr/local/sbin` over raw commands.
- Verify after deploying: CS2 console log, `curl` on the site, `git status`.
- Commit each logical change with a clear message. Push only when the user asks or a skill says so.
- Reusable procedures are skills in `.claude/skills/`: `meta-doacao`, `deploy-plugin`, `coletar`, `atualizar-cs2`.

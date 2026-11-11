# creme-servers

**English** · [Português](README.pt-BR.md)

Self-hosted game servers for a group of friends, running on an **old laptop** in a living room.
This repository holds everything I built around them: the website, a custom CS2 plugin,
and the configs of the system and games, with secrets removed.

- **Minecraft Java** (Paper): survival on hard difficulty.
- **Counter-Strike 2**: Retakes by default. Players can vote it into a regular 5v5 competitive match without a restart.
- **Hub website** with live server status, how-to-join guides, a donation goal and a skin picker for CS2 with Steam login.

| Home (live status) | CS2 skin picker |
|---|---|
| ![Home page with live status of both servers](docs/img/home.png) | ![Skin picker page](docs/img/skins.png) |

## Architecture

```mermaid
flowchart LR
  subgraph Internet
    P[Players' browsers]
    G[Game clients]
    CF[Cloudflare<br/>proxy + TLS]
    ST[Steam OpenID]
  end
  subgraph Laptop["Laptop server · Ubuntu 24.04"]
    NX[nginx :443]
    HUB[Static site<br/>hub/public]
    API[Skins API<br/>PHP-FPM]
    DB[(MariaDB)]
    HS[hub-status.timer<br/>every 30 s]
    DD[cf-ddns.timer<br/>every 5 min]
    subgraph Docker["Pelican Wings · Docker"]
      MC[Minecraft<br/>Paper]
      CS[CS2<br/>Metamod + CounterStrikeSharp]
    end
  end
  P --> CF --> NX
  NX --> HUB
  NX -->|/skins-beta/api| API --> DB
  API -. login .-> ST
  CS -->|WeaponPaints| DB
  HS -->|Server List Ping / A2S| MC & CS
  HS -->|status.json| NX
  DD -->|update DNS A records| CF
  G -->|DNS only, no proxy| MC & CS
```

More detail in [docs/architecture.md](docs/architecture.md) and the reasoning behind each choice in
[docs/decisions.md](docs/decisions.md).

## What's interesting here

- **No build step and no backend for the site.** The site is plain HTML, CSS and JS. A small Python job tests every
  server each 30 s and writes `status.json`; the browser fetches that file. If the job dies, the site still loads.
- **Custom CS2 plugin, [`plugins/modojogo`](plugins/modojogo)** (C#, CounterStrikeSharp):
  - switches Retakes ⇄ 5v5 by player vote, loading and unloading the Retakes plugins at runtime;
  - `!ready` warmup flow for 5v5;
  - admin commands such as `!warmup <minutes>` and `!map`;
  - in warmup, gives players the weapons they picked in `!guns` immediately, reading the allocator's SQLite DB read-only.
- **Skin picker with Steam login** ([`hub/public/skins-beta`](hub/public/skins-beta), [`hub/api/skins-beta`](hub/api/skins-beta)):
  - hand-written OpenID 2.0 verification;
  - every value validated against a generated catalog;
  - strict CSP: no inline scripts or styles;
  - CSRF protection with a custom header plus an Origin check.
- **Hardening on a home connection:**
  - Cloudflare in front of the site, with a valid certificate on the origin too (Full strict);
  - a catch-all `default_server` drops unknown hosts, so the panel never leaks to the internet;
  - an isolated PHP-FPM pool per app with `open_basedir`;
  - sandboxed systemd units (`ProtectSystem=strict`, `NoNewPrivileges`…);
  - SSH from the internet only with a key, plus fail2ban;
  - a second admin gets a **narrow sudo allow-list** instead of root.
- **Config snapshots without leaking secrets.** [`tools/coletar`](tools/coletar) copies a fixed list of configs into the repo:
  - it replaces sensitive values with `<REDACTED>`;
  - then refuses to write anything if any secret known to the machine still shows up in any file;
  - CI also runs gitleaks on the full history.
- **Built for a laptop with no battery.** The lid switch is ignored and a health logger writes temperature, clock
  and AC state with `fsync`, so a sudden power loss leaves a trail.

## Repository layout

| Path | What it is | Source of truth |
|---|---|---|
| [`hub/`](hub) | Website, status generator, Pix QR generator, skins catalog generator, skins API | this repo (`/srv/hub` on the server is a symlink to it) |
| [`plugins/modojogo/`](plugins/modojogo) | CS2 plugin (C# / .NET 10) | this repo |
| [`infra/`](infra) | nginx, systemd, PHP-FPM, MariaDB, SSH, fail2ban, sudoers, Wings, scripts | the server; collected with `tools/coletar` |
| [`games/`](games) | CS2 and Minecraft configs | the server; collected with `tools/coletar` |
| [`docs/`](docs) | Architecture, decisions, operations | this repo |

Operational notes written during the build are in Portuguese: [`hub/LEIAME.md`](hub/LEIAME.md), [`plugins/modojogo/LEIAME.md`](plugins/modojogo/LEIAME.md).

## Stack

Ubuntu 24.04 · nginx · Cloudflare (proxy, DNS, DDNS via API) · Let's Encrypt (DNS-01) · Pelican Panel + Wings (Docker) ·
Paper (Minecraft) · CS2 with Metamod and CounterStrikeSharp · C# / .NET 10 · Python 3 (stdlib only) · PHP 8.4 · MariaDB ·
vanilla HTML/CSS/JS · GitHub Actions

## What is *not* here

- Secrets: tokens, passwords, the Steam API key, Wings keys. They live in root-only files on the server.
- Player data: whitelists, ops, login databases, worlds, warps.
- Third-party code: the plugins we use (Retakes, WeaponPaints, RockTheVote, AuthMe…) are only configured here.
- The Pix (Brazilian instant payment) details: [`hub/config/pix.example.json`](hub/config/pix.example.json) shows the format.

## License

[MIT](LICENSE) for the code in this repository. Third-party plugins and games keep their own licenses.

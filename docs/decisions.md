# Decisions

Short records of the choices that shaped this setup: the context, the decision and the trade-off.

## 1. Static site plus a generated `status.json`, no backend
- **Context:** the laptop also runs the games, and the site needs live server status.
- **Decision:** a timer runs a stdlib-only Python script every 30 s and writes a JSON file that nginx serves.
- **Trade-off:** status can be up to 30 s old. In return, nothing listens on the internet besides nginx, and a
  crash in the checker never takes the site down: the page shows "status unavailable".

## 2. Cloudflare proxy for the site only
- **Context:** home connection with a dynamic IP; game traffic can't go through the free proxy.
- **Decision:** the site goes through Cloudflare's proxy, with Full (strict) TLS and a Let's Encrypt cert at the origin
  issued over DNS-01. Game hostnames are DNS-only. A DDNS script owns both the IPs and the proxy flags.
- **Trade-off:** the home IP is visible through the game hostnames. That's unavoidable for direct game connections
  and acceptable for a friends' server.

## 3. Minecraft behind an SRV record
- **Decision:** the bare domain belongs to the site. `_minecraft._tcp` points to `mc.` on a non-default port, so
  players still type just `mongrol.qzz.io`.

## 4. Pelican for the games
- **Decision:** Pelican Panel + Wings. Each game gets an isolated container, a web console and file access, and
  admins can be given panel accounts without touching the host.
- **Trade-off:** Docker uses memory, but the operations and isolation it gives are worth it.

## 5. A custom plugin instead of two servers for Retakes and 5v5
- **Context:** a second CS2 instance would cost several GB of RAM on an 8 GB machine that also runs Minecraft.
- **Decision:** one server that unloads the Retakes plugins and applies a competitive cfg when players vote. A
  server restart always comes back in Retakes, the safe default.

## 6. Live weapons in warmup by reading another plugin's database
- **Context:** RetakesAllocator only applies `!guns` choices at round start, and warmup has no rounds.
- **Decision:** ModoJogo opens the allocator's SQLite file **read-only** every second, without pooling, and swaps
  the weapons that changed.
- **Trade-off:** it couples to the allocator's schema. New weapons are only ever appended to its config lists,
  so the stored indexes stay valid.

## 7. Our own skin picker page instead of the plugin's official site
- **Context:** the in-game menu is clumsy, and the plugin's official website didn't match the hub.
- **Decision:** a small static page plus about 330 lines of PHP that write to the plugin's tables. It replaced the plugin's official
  website at `/skins/` (retired 2026-11-11 after a test period at `/skins-beta/`).
- **Trade-off:** we maintain the login and validation code ourselves. Each part is kept narrow: one endpoint
  file, every value validated against a catalog generated from the plugin's own data.

## 8. Limited sudo for a second admin, not "almost root"
- **Context:** another admin (a developer) needs to deploy and restart things.
- **Decision:** a short sudo list of exact commands and root-owned wrapper scripts. No Docker group, no editors, and
  no scripts the user can edit run as root. The deploy builds as an unprivileged user and installs only regular files.
- **Trade-off:** new needs mean new wrappers. Anything broader would be root with extra steps.

## 9. Config snapshots: the server is the source of truth for `/etc`
- **Decision:** `tools/coletar` copies a fixed list of files into the repo and redacts them. A human reviews the diff.
  The repo never writes into `/etc`.
- **Why:** a sync that writes `/etc` from git is one bad commit away from locking you out of a remote box. A snapshot
  is enough for history and for a portfolio.

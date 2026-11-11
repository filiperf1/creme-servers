# Architecture

## Hardware and base system

- An old Samsung laptop: 4 cores, 8 GB RAM, no battery. Ubuntu Server 24.04.
- The lid switch is ignored ([`infra/systemd/logind.conf.d`](../infra/systemd/logind.conf.d)).
- `monitor-saude` logs temperature, CPU clock, load, free memory and AC state every 10 s, with `fsync`, so the
  log survives a hard power cut ([`infra/scripts/monitor-saude`](../infra/scripts/monitor-saude)).
- `teste-energia` is the staged stress test used to check that the power supply can hold full load
  ([`infra/scripts/teste-energia`](../infra/scripts/teste-energia)).

## Network and DNS

| Name | Cloudflare | Points to | Used by |
|---|---|---|---|
| `mongrol.qzz.io` | proxied (orange) | home IP, port 443 | website |
| `mc.mongrol.qzz.io` | DNS only (grey) | home IP | Minecraft (via SRV record), SSH |
| `cs.mongrol.qzz.io` | DNS only (grey) | home IP | CS2 |
| `_minecraft._tcp.mongrol.qzz.io` | SRV | `mc.mongrol.qzz.io:10000` | players type just `mongrol.qzz.io` |

- The home IP is dynamic. [`cf-ddns`](../infra/scripts/cf-ddns) runs every 5 min. It updates every record **and** forces
  the right proxy flag on each one, so a manual change in the dashboard can't silently expose or break something.
- Game traffic can't go through Cloudflare's free proxy, so game hostnames are DNS-only. Only the website is proxied.
- The router forwards only the ports in use: 443 (site) and the game ports. SSH goes on a high external port.

## Website ([`hub/`](../hub))

```
browser ─► Cloudflare ─► nginx :443 (server_name mongrol.qzz.io)
                           ├─ /                → hub/public (static)
                           ├─ /status.json     → /var/lib/hub-status/status.json (no-store)
                           ├─ /skins-beta/     → static page + catalog.json
                           │   └─ /api/        → PHP-FPM pool "skinsbeta" → api.php → MariaDB
                           └─ /skins/          → older third-party skins site (not in this repo)
         any other Host ─► default_server → 444 (connection closed)
```

- **TLS:** Let's Encrypt wildcard certificate issued over DNS-01, so port 80 doesn't need to be open. Cloudflare is
  in *Full (strict)* mode.
- **Status:**
  - `hub-status` (Python, stdlib only) reads [`hub/config/servers.json`](../hub/config/servers.json);
  - checks Minecraft with the Server List Ping protocol and CS2 with A2S_INFO over UDP;
  - writes `status.json` atomically;
  - runs as its own system user under a sandboxed systemd unit
    ([`infra/systemd/hub-status.service`](../infra/systemd/hub-status.service)).
- **Front end:**
  - no framework and no build step; design tokens live in `tokens.css`;
  - the CSP is `'self'` only, so there are no inline scripts or styles;
  - `nav.js` shows live status dots in the header of every page.
- **Pix donations:** [`hub/bin/gerar-pix`](../hub/bin/gerar-pix) builds a static BR Code (EMV + CRC16) and its QR as SVG,
  server-side, once. Real data is git-ignored.

## Skin picker ([`hub/public/skins-beta`](../hub/public/skins-beta), [`hub/api/skins-beta`](../hub/api/skins-beta))

- **Catalog:** [`gerar-catalogo-skins`](../hub/bin/gerar-catalogo-skins) turns the WeaponPaints plugin's data files into
  `catalog.json`:
  - weapons by category, knives, gloves, agents, music kits, pins;
  - duplicate names such as Doppler phases get a suffix so they can be told apart.
- **Login:** Steam OpenID 2.0, verified by hand.
  - The raw query string is parsed, because PHP rewrites dots in parameter names.
  - It checks `op_endpoint`, `return_to` and the signed fields, then confirms with `check_authentication`.
- **Writes:**
  - every request must send JSON with a custom `X-Skins` header and a same-origin `Origin`;
  - every value is validated against the catalog; wear, seed and name tag are clamped;
  - choosing "default" deletes the row instead of storing a sentinel.
- **Storage:** writes go to the same MariaDB tables the CS2 plugin reads. Players type `!wp` in game to apply.
- **Isolation:**
  - its own PHP-FPM pool and Unix user, started on demand;
  - `open_basedir` limited to the API, the catalog and its session folder;
  - dangerous functions disabled; secure, path-scoped cookies.

## Game servers

- **Pelican Panel + Wings:** each game runs in its own Docker container. The panel listens only on the LAN (port 80,
  `server_name 192.168.18.40`) and is never exposed to the internet.
- **Minecraft:** Paper with AuthMe, LuckPerms, EssentialsX, CoreProtect, ViaVersion, Chunky.
  Configs: [`games/minecraft`](../games/minecraft).
- **CS2:**
  - Metamod and CounterStrikeSharp;
  - plugins: Retakes, RetakesAllocator, Instadefuse, RockTheVote, WeaponPaints with MenuManager, MultiAddonManager;
  - our own plugin, [ModoJogo](../plugins/modojogo).
  - Configs: [`games/cs2`](../games/cs2).
- **MariaDB** listens on `127.0.0.1` and on the Docker bridge gateway, so the CS2 container can reach it. A systemd drop-in
  starts it after Docker ([`infra/systemd/mariadb.service.d`](../infra/systemd/mariadb.service.d)).

## ModoJogo plugin ([`plugins/modojogo`](../plugins/modojogo))

| Feature | How |
|---|---|
| Retakes ⇄ 5v5 by vote (60%) | unloads/loads the three Retakes plugins with `css_plugins` and applies `cfg/modojogo/*.cfg`; the hostname gets a suffix |
| 5v5 warmup with `!ready` | the match starts when everyone in a team is ready (minimum 2) |
| `!warmup <min>` (admin) | sets `mp_warmuptime` for the current map only; restored on map change |
| `!map <name>` (admin) | partial name matching against RockTheVote's map list |
| Weapons in warmup | reads RetakesAllocator's SQLite DB read-only every second and swaps the weapon the player picked in `!guns`, live |

## Access

- **SSH:**
  - from the internet, key only; on the LAN, passwords are still accepted ([`infra/ssh`](../infra/ssh));
  - only listed users can log in, and root login is off;
  - fail2ban adds increasing bans ([`infra/fail2ban`](../infra/fail2ban)).
- **Second admin:**
  - group `hubadmin` gives write access to the repo; `adm` gives log access;
  - sudo covers only a short list of root-owned commands ([`infra/sudoers/admin`](../infra/sudoers/admin)):
    reload or restart services, send CS2 console commands, deploy the plugin, rebuild the catalog;
  - the deploy script builds as an unprivileged user with no capabilities;
  - before installing anything as root, it copies the output somewhere root-owned and rejects symlinks
    ([`infra/scripts/deploy-modojogo`](../infra/scripts/deploy-modojogo)).

# Operations

Day-to-day tasks. Longer notes in Portuguese: [`hub/LEIAME.md`](../hub/LEIAME.md), [`plugins/modojogo/LEIAME.md`](../plugins/modojogo/LEIAME.md).

## After changing a config on the server
```bash
sudo /srv/creme-servers/tools/coletar --check   # what would change
sudo /srv/creme-servers/tools/coletar           # copy + redact
cd /srv/creme-servers && git diff               # review: no secrets, only intended changes
git commit -am "..." && git push
```
To track a new file, add it to `MANIFEST` in `tools/coletar`.

## Website
- Edit files in `hub/public/`. Changes are live right away. Bump the `?v=` query string in the HTML when changing
  CSS or JS, so Cloudflare and browsers fetch the new version.
- Add or remove a game server: edit `hub/config/servers.json`. It shows up on the site within 30 s.
- Maintenance: set `"maintenance": true` on that server.
- Pix data: copy `hub/config/pix.example.json` to `hub/config/pix.json`, then run `sudo hub/bin/gerar-pix`.
- New skins after a WeaponPaints update: run `sudo gerar-catalogo-skins`.

## CS2 plugin
```bash
cd /srv/creme-servers/plugins/modojogo
# edit, then:
sudo deploy-modojogo          # build without root + hot reload on the server
sudo cs2-console "css_plugins list"
```
When the server's CounterStrikeSharp is updated, bump `CounterStrikeSharp.API` in `ModoJogo.csproj` to the same version.

## Useful checks
| What | Command |
|---|---|
| Status JSON | `jq . /var/lib/hub-status/status.json` |
| Timers | `systemctl list-timers hub-status cf-ddns` |
| nginx config | `sudo nginx -t` |
| SSH bans | `sudo fail2ban-client status sshd` |
| Laptop health | `tail -f /var/log/monitor-saude.log` |
| CS2 console | `sudo cs2-console "status"` |

## Adding an admin
1. `sudo useradd -m -s /bin/bash -G hubadmin,adm NAME && sudo passwd -l NAME`
2. Put their public key in `/home/NAME/.ssh/authorized_keys` (directory 700, file 600, owned by NAME).
3. Add NAME to `AllowUsers` in `/etc/ssh/sshd_config.d/10-acesso.conf`, then run `sudo sshd -t && sudo systemctl reload ssh`.
4. Copy the existing admin sudoers file (`infra/sudoers/admin` here) to `/etc/sudoers.d/NAME`, change the user name and validate it with `visudo -cf`.

Never give out the `docker` group, general sudo, or sudo on an editor or on any script the user can edit. Each of
those is full root.

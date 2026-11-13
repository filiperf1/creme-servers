#!/bin/bash
# Só leitura. Mostra versão do jogo, quedas recentes (kernel + Wings) e o estado do SteamCMD. Rodar como root.
set -uo pipefail
source "$(dirname "$(readlink -f "$0")")/lib.sh"
echo "== versão instalada =="; sed -n 1,3p "$VOL/game/csgo/steam.inf"
echo "== versão que a Steam exige (UpToDateCheck) =="
V=$(grep -m1 '^PatchVersion=' "$VOL/game/csgo/steam.inf" | cut -d= -f2)
curl -s "https://api.steampowered.com/ISteamApps/UpToDateCheck/v0001/?appid=730&version=$V" | head -c 300; echo
echo "== binários do SteamCMD (0 bytes = quebrado) =="; ls -l "$VOL"/steamcmd/linux32/steamcmd "$VOL"/steamcmd/linux64/steamcmd
echo "== quedas (kernel, 24h) =="; journalctl -k --since "-24h" --no-pager | grep -iE "general protection|segfault" | grep cs2 | tail -10
echo "== quedas (Wings, 24h) =="; journalctl -u wings --since "-24h" --no-pager | grep -i "crashed state" | tail -5 | cut -c1-160
echo "== container =="; docker inspect -f 'Running={{.State.Running}} OOMKilled={{.State.OOMKilled}} Mem={{.HostConfig.Memory}}' "$CS2_UUID"
echo "== plugins do Metamod =="; ls "$MM"/*.vdf* 2>&1

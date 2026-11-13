#!/bin/bash
# Reinstala o SteamCMD do volume (binário de 0 bytes faz o egg "atualizar" sem baixar nada) e atualiza o jogo. Root; servidor PARADO.
set -uo pipefail
source "$(dirname "$(readlink -f "$0")")/lib.sh"; exigir_parado
IMG=$(docker inspect -f '{{.Config.Image}}' "$CS2_UUID")
timeout 2400 docker run --rm --memory 3g -u 999:987 -e HOME=/home/container -v "$VOL":/home/container -w /home/container --entrypoint bash "$IMG" -c '
set -u
mv steamcmd "steamcmd.quebrado-$(date +%Y%m%d%H%M)" || exit 1
mkdir steamcmd && cd steamcmd
curl -fsSL -o s.tgz https://steamcdn-a.akamaihd.net/client/installer/steamcmd_linux.tar.gz || { echo "FALHA no download"; exit 1; }
tar xzf s.tgz && rm -f s.tgz; cd /home/container
for i in 1 2; do echo "--- rodada $i"; ./steamcmd/steamcmd.sh +@ShutdownOnFailedCommand 1 +@NoPromptForPassword 1 +force_install_dir /home/container +login anonymous +app_update 730 +quit; done
ls -l steamcmd/linux32/steamcmd steamcmd/linux64/steamcmd' 2>&1 | tr -d '\r' | tail -60
sed -n 1,3p "$VOL/game/csgo/steam.inf"

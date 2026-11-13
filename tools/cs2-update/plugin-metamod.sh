#!/bin/bash
# Desativa/reativa um plugin do Metamod renomeando o .vdf (ex.: multiaddonmanager quebra a cada update do CS2). Root.
set -uo pipefail
source "$(dirname "$(readlink -f "$0")")/lib.sh"
ACAO="${1:?uso: plugin-metamod.sh desativar|reativar <nome>}"; N="${2:?nome do .vdf sem extensão}"
case "$ACAO" in
  desativar) mv -n "$MM/$N.vdf" "$MM/$N.vdf.desativado" && echo "desativado: $N" ;;
  reativar)  mv -n "$MM/$N.vdf.desativado" "$MM/$N.vdf" && echo "reativado: $N" ;;
  *) echo "ação inválida"; exit 1 ;;
esac

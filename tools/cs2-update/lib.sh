# Funções comuns. O UUID do servidor de CS2 vem de tools/cs2.local.env (ignorado pelo git; nunca commitar).
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
# shellcheck disable=SC1091
source "$HERE/../cs2.local.env" || { echo "Falta tools/cs2.local.env com CS2_UUID=..."; exit 1; }
VOL=/var/lib/pelican/volumes/$CS2_UUID
CSS="$VOL/game/csgo/addons/counterstrikesharp"
MM="$VOL/game/csgo/addons/metamod"
exigir_parado() {
  if [ "$(docker inspect -f '{{.State.Running}}' "$CS2_UUID" 2>/dev/null)" = "true" ]; then
    echo "O servidor está ligado. Pare no painel (o Wings religa sozinho depois de uma queda) e rode de novo."; exit 1
  fi
}

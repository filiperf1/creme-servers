#!/bin/bash
# Instala o serviço que mantém os C-states desligados e configura o UPower para DESLIGAR com segurança quando a bateria
# chegar a 8% (o padrão é "HybridSleep" aos 2%, que não funciona neste servidor). Rodar como root, uma vez. Idempotente.
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
install -m 755 "$HERE/cpu-sem-cstates" /usr/local/sbin/cpu-sem-cstates
install -m 644 "$HERE/systemd/cpu-sem-cstates.service" /etc/systemd/system/cpu-sem-cstates.service
[ -f /etc/default/cpu-sem-cstates ] || install -m 644 "$HERE/cpu-sem-cstates.default" /etc/default/cpu-sem-cstates
systemctl daemon-reload
systemctl enable cpu-sem-cstates.service
systemctl restart cpu-sem-cstates.service
CONF=/etc/UPower/UPower.conf
[ -f "$CONF.bak-claude" ] || cp -a "$CONF" "$CONF.bak-claude"
sed -i -E 's/^PercentageLow=.*/PercentageLow=25/; s/^PercentageCritical=.*/PercentageCritical=12/; s/^PercentageAction=.*/PercentageAction=8/; s/^CriticalPowerAction=.*/CriticalPowerAction=PowerOff/' "$CONF"
systemctl restart upower
echo "== serviço =="; systemctl is-active cpu-sem-cstates.service
echo "== upower =="; grep -E '^(UsePercentageForPolicy|Percentage|CriticalPowerAction)' "$CONF"
echo "Instalado. Desfazer: sudo systemctl disable --now cpu-sem-cstates.service; sudo cp $CONF.bak-claude $CONF; sudo systemctl restart upower"

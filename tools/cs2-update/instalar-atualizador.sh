#!/bin/bash
# Instala o atualizador automático do CS2 (script, serviço e timer). Rodar como root, uma vez. Idempotente.
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
source "$HERE/../cs2.local.env"
install -m 600 /dev/null /etc/cs2-update.env
echo "CS2_UUID=$CS2_UUID" > /etc/cs2-update.env
install -m 755 "$HERE/cs2-atualizador" /usr/local/sbin/cs2-atualizador
install -m 644 "$HERE/systemd/cs2-update.service" /etc/systemd/system/cs2-update.service
install -m 644 "$HERE/systemd/cs2-update.timer" /etc/systemd/system/cs2-update.timer
install -d -m 755 /var/lib/cs2-update
[ -f /var/lib/cs2-update/css_version ] || echo "${CSS_VERSION_INSTALADA:-1.0.380}" > /var/lib/cs2-update/css_version
echo "== simulação (nada é alterado) =="
/usr/local/sbin/cs2-atualizador --check
systemctl daemon-reload
systemctl enable --now cs2-update.timer
systemctl list-timers cs2-update.timer --no-pager | head -3
echo "Instalado. Log: /var/lib/cs2-update/log.txt   Estado: /var/lib/cs2-update/state.json"
echo "Desligar: sudo systemctl disable --now cs2-update.timer"

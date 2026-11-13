#!/bin/bash
# Atualiza o CounterStrikeSharp para a versão pedida (ex.: 1.0.380). Root; servidor PARADO.
# Troca só api/ bin/ dotnet/ gamedata/ shared/ source/. Não toca em configs/, plugins/, lang/. Backup antes; confere o SHA-256 do GitHub.
set -uo pipefail
source "$(dirname "$(readlink -f "$0")")/lib.sh"; exigir_parado
VER="${1:?uso: atualizar-css.sh <versao, ex.: 1.0.380>}"
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
python3 -I - "$VER" "$T" <<'PY' || exit 1
import json, sys, urllib.request, hashlib
ver, d = sys.argv[1], sys.argv[2]
rel = json.load(urllib.request.urlopen(f"https://api.github.com/repos/roflmuffin/CounterStrikeSharp/releases/tags/v{ver}"))
nome = f"counterstrikesharp-with-runtime-linux-{ver}.zip"
a = next(x for x in rel["assets"] if x["name"] == nome)
dados = urllib.request.urlopen(a["browser_download_url"]).read()
dig = (a.get("digest") or "").removeprefix("sha256:")
if dig and hashlib.sha256(dados).hexdigest() != dig: sys.exit("SHA-256 não confere, abortando")
open(f"{d}/css.zip", "wb").write(dados); print("baixado:", nome, "sha256", "ok" if dig else "(GitHub não informou)")
print("notas:", (rel.get("body") or "")[:300].replace("\n", " "))
PY
BK="$VOL/css-backup-$(date +%Y%m%d%H%M).tar.gz"
tar czf "$BK" -C "$CSS" api bin gamedata shared source dotnet || { echo "FALHA no backup"; exit 1; }; echo "backup: $BK"
python3 -I - "$T/css.zip" "$CSS" <<'PY'
import sys, os, zipfile
zp, dest = sys.argv[1], sys.argv[2]
ALLOW = tuple(f"addons/counterstrikesharp/{d}/" for d in ("api","bin","dotnet","gamedata","shared","source"))
z = zipfile.ZipFile(zp); n = 0
for i in z.infolist():
    if not i.filename.startswith(ALLOW) or '..' in i.filename or i.filename.endswith('/'): continue
    t = os.path.join(dest, i.filename[len("addons/counterstrikesharp/"):]); os.makedirs(os.path.dirname(t), exist_ok=True)
    open(t, 'wb').write(z.read(i)); m = (i.external_attr >> 16) & 0o777; os.chmod(t, m or 0o644); n += 1
print("arquivos gravados:", n)
PY
for d in api bin dotnet gamedata shared source; do chown -R 999:987 "$CSS/$d"; done; echo OK

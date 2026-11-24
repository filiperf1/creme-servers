#!/bin/bash
# Remendo NÃO OFICIAL do CounterStrikeSharp v1.0.380 para o CS2 1.42.0.1 (build 2000950), Linux. Root; servidor PARADO.
#
# Por quê: a Valve inseriu uma função virtual em ISource2Server, e todos os "slots" seguintes andaram 1 posição.
# Os hooks do CSS 1.0.380 foram compilados com o layout antigo; o de GameFrame cai em ApplyGameSettings() e o CS2 dá
# segfault no libtier0 ao carregar o mapa. Referência: roflmuffin/CounterStrikeSharp#1502 e #1500 (comentário do karolhel);
# correção oficial pendente: alliedmodders/s2sdk#128 + release novo do CSS.
#
# O que faz: troca 8 valores fixos (índices dos hooks, +1 slot cada) dentro de counterstrikesharp.so. Nada é baixado.
# Segurança: só mexe se o SHA-256 do arquivo for o do release oficial 1.0.380 e se os bytes de cada posição forem os
# esperados; calcula o resultado na memória e só grava se o SHA-256 final for o publicado; guarda backup do original.
# Quando sair o release oficial do CSS, use atualizar-css.sh (ele sobrescreve este arquivo remendado).
#
# Uso:  corrigir-css-1.42.sh              aplica o remendo   (servidor parado)
#       corrigir-css-1.42.sh --desfazer   restaura o original (servidor parado)
#       corrigir-css-1.42.sh --teste ARQ [--desfazer]  o mesmo numa cópia qualquer, sem root e sem tocar no servidor
set -uo pipefail

MODO=aplicar; TESTE=""
case "${1:-}" in
  "") ;;
  --desfazer) MODO=desfazer ;;
  --teste) TESTE="${2:?uso: --teste <arquivo.so> [--desfazer]}"; [ "${3:-}" = "--desfazer" ] && MODO=desfazer ;;
  *) echo "uso: $0 [--desfazer | --teste ARQUIVO]"; exit 1 ;;
esac

if [ -n "$TESTE" ]; then
  SO="$TESTE"; BK="$TESTE.original"
else
  [ "$EUID" -eq 0 ] || { echo "Rode com sudo."; exit 1; }
  source "$(dirname "$(readlink -f "$0")")/lib.sh"; exigir_parado
  SO="$CSS/bin/linuxsteamrt64/counterstrikesharp.so"
  BK="$VOL/counterstrikesharp.so.original-1.0.380"
fi
[ -f "$SO" ] || { echo "Não achei $SO"; exit 1; }

python3 -I - "$MODO" "$SO" "$BK" <<'PY'
import hashlib, shutil, sys, os
modo, so, bk = sys.argv[1:4]
ORIG = "525035e1cb56a3340dc53572c275c8333119209460da855f9549580b912a5213"   # counterstrikesharp.so do release oficial v1.0.380
NOVO = "f20c4c4f2d965364bee0295ed08d09738ac61aa894c5f267e24858d90453d94e"   # resultado publicado do remendo
# (posição no arquivo, bytes originais, bytes novos): o índice do hook sobe 1 slot (+8 no valor codificado)
TAB = [
  (0x9e3ef,  "be99000000", "bea1000000"),  # GameFrame 19->20
  (0x1b4d30, "beb1000000", "beb9000000"),  # ServerHibernationUpdate 22->23
  (0x1b4d7a, "be49010000", "be51010000"),  # GameServerSteamAPIActivated 41->42
  (0x1b4da0, "be51010000", "be59010000"),  # GameServerSteamAPIDeactivated 42->43
  (0x1b4dc4, "be59010000", "be61010000"),  # OnHostNameChanged 43->44
  (0x1b4e7d, "2c",         "2d"),          # PreFatalShutdown 44->45
  (0x1b533e, "be69010000", "be71010000"),  # UpdateWhenNotInGame 45->46
  (0x1b5363, "be79000000", "be81000000"),  # PreWorldUpdate 15->16
]
sha = lambda b: hashlib.sha256(b).hexdigest()
def grava(dados):                      # abre em r+b: mantém dono e permissões do arquivo
    with open(so, "r+b") as f:
        f.seek(0); f.write(dados); f.truncate(); f.flush(); os.fsync(f.fileno())
    if sha(open(so, "rb").read()) != sha(dados): sys.exit("ERRO: o arquivo gravado não confere")

dados = open(so, "rb").read(); h = sha(dados)
print("arquivo:", so); print("sha256 atual:", h)

if modo == "desfazer":
    if not os.path.exists(bk): sys.exit(f"Sem backup em {bk}")
    orig = open(bk, "rb").read()
    if sha(orig) != ORIG: sys.exit("O backup não tem o hash do original; não restauro")
    grava(orig); print("restaurado o original 1.0.380. Pronto."); sys.exit(0)

if h == NOVO: print("Já está remendado. Nada a fazer."); sys.exit(0)
if h != ORIG: sys.exit("ABORTADO: este não é o counterstrikesharp.so do release oficial 1.0.380 (versão diferente?). Nada foi alterado.")

novo = bytearray(dados)
for off, o, n in TAB:
    o, n = bytes.fromhex(o), bytes.fromhex(n)
    if dados[off:off+len(o)] != o: sys.exit(f"ABORTADO: bytes inesperados em 0x{off:x}. Nada foi alterado.")
    novo[off:off+len(n)] = n
if sha(bytes(novo)) != NOVO: sys.exit("ABORTADO: o resultado não bate com o hash publicado. Nada foi alterado.")

if not os.path.exists(bk): shutil.copy2(so, bk); print("backup:", bk)
else: print("backup já existe (mantido):", bk)
grava(bytes(novo)); print("Remendo aplicado, sha256 final conferido:", NOVO, "\nPronto.")
PY

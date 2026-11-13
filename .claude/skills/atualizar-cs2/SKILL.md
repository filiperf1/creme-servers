---
name: atualizar-cs2
description: Atualiza o servidor de CS2 depois de um patch do jogo (SteamCMD, CounterStrikeSharp, plugins do Metamod) e diagnostica "seu cliente está desatualizado" ou quedas ao conectar. Use quando o usuário disser que saiu atualização do CS, que não consegue entrar ou que o servidor cai.
---

# Atualizar o CS2 depois de um patch

O Claude não tem root. Os scripts ficam em `tools/cs2-update/` (UUID do servidor em `tools/cs2.local.env`, ignorado
pelo git). Eles precisam de root: **peça ao usuário para rodar**, num terminal normal (o `! sudo` no prompt não tem
terminal para a senha) e **em uma linha só**; colar comandos longos quebra. Os scripts de `~/ferramentas-claude/`
foram a primeira versão, a de `tools/cs2-update/` é a que vale.

## Automático
Desde 13/11/2026 o `cs2-atualizador` (timer `cs2-update.timer`, a cada 10 min) faz os passos 1, 3 e 4 sozinho quando não há jogadores.
Olhe primeiro `/var/lib/cs2-update/state.json` e `log.txt` (legíveis sem root): `status` = ok, pending, waiting_css, updating ou failed.
Só siga o fluxo manual abaixo se estiver `failed` ou se o problema for outro (plugin, assinatura nova sem release).

## Fluxo manual (nesta ordem; só relate e peça confirmação antes de cada mudança)
1. **Saber se há patch:** `curl -s "https://api.steampowered.com/ISteamApps/UpToDateCheck/v0001/?appid=730&version=<PatchVersion do steam.inf>"`.
   Se vier `up_to_date:false`, a mensagem traz `Server version required`. Sem root, o usuário vê no cliente "desatualizado".
2. **Diagnóstico (só leitura):** `sudo tools/cs2-update/diagnostico.sh`. Mostra versão, SteamCMD, quedas.
3. **Servidor velho (log: `Bad host version`, `OLDPROTOCOL`):** o egg diz "Checking for game server updates" mas pode não baixar nada.
   Causa já vista: `steamcmd/linux32/steamcmd` com **0 bytes** (instalação incompleta); ele sai com código 0 sem imprimir nada.
   Conserto: parar o servidor no painel e `sudo tools/cs2-update/reparar-steamcmd.sh` (renomeia a pasta velha, nada é apagado).
4. **Cai ao um jogador conectar** (`general protection fault ... in counterstrikesharp.so` no `journalctl -k`, e o Wings
   mostra "crashed state"): o **CounterStrikeSharp** está velho para o jogo novo. Ver a release em
   `roflmuffin/CounterStrikeSharp` (a nota diz `fix: Game Update <versão>`) e rodar, com o servidor parado,
   `sudo tools/cs2-update/atualizar-css.sh <versão>`. Desfazer: restaurar `css-backup-*.tar.gz` do volume.
5. **Plugin do Metamod que não carrega** (log: `[META] Failed to load plugin`; ex.: `multiaddonmanager`: "address lookups failed"):
   ou sai versão nova, ou se desativa com `sudo tools/cs2-update/plugin-metamod.sh desativar <nome>`. O usuário não usa workshop.
6. **Conferir (só leitura):** `sudo docker logs --tail 1500 <uuid>` (sem cores, sem tokens): todos os plugins `Finished loading`,
   `GC Connection established for server version <nova>`, sem `Bad host version`. Depois o usuário testa entrando de verdade.

## Armadilhas
- O token do servidor (GSLT) aparece no log de inicialização: **nunca cole o log inteiro**; filtre com `grep`.
- Após o update, o `gameinfo.gi` volta ao original; o egg refaz o Metamod no start (`patch-metamod.sh`).
- O Wings **religa sozinho** depois de uma queda: o servidor precisa estar parado de verdade para os scripts rodarem.
- `/tmp` some no reboot: scripts e saídas ficam em `~/ferramentas-claude/` ou no repo.
- O sudo temporário (`/etc/sudoers.d/claude-temp`) é feito pelo usuário e **removido no fim da sessão**.
- Confira que o `ModoJogo.csproj` usa a mesma versão do `CounterStrikeSharp.API` do servidor; se subir o CSS, suba o csproj e rode `deploy-plugin`.

# Plano: automatizar a atualização do CS2

**Problema:** a cada patch do CS2 o servidor fica "desatualizado" ou cai ao conectar, e hoje o conserto é manual (ver a skill
`atualizar-cs2` e os scripts em `tools/cs2-update/`). Em 12/11/2026 foram três causas encadeadas: SteamCMD do container com
binário de 0 bytes (nada atualizava), CounterStrikeSharp velho derrubando o servidor ao conectar, e um plugin do Metamod
(`multiaddonmanager`) que não carregava.

**Princípios:** o Claude não tem root; nada novo (timer, cron, porta) é criado sem o usuário aprovar; toda mudança tem backup e
caminho de volta; nada de segredos no repo (UUID em `tools/cs2.local.env`).

## Fase A — Já feita (manual, com ajuda do Claude)
Scripts em `tools/cs2-update/` (`diagnostico`, `reparar-steamcmd`, `atualizar-css`, `plugin-metamod`) e a skill `atualizar-cs2`.
O usuário roda o que pede root, o Claude lê as saídas.

## Decisões do usuário (13/11/2026)
- **Aviso:** só pelo site, de forma discreta: o card do CS2 mostra "Em manutenção" enquanto o atualizador mexe no servidor.
- **Aplicar:** automático, assim que a API da Steam disser que há patch **e** não houver jogadores; não precisa ser de madrugada.
- **`multiaddonmanager`:** continua desativado (não usamos workshop nem conteúdo customizado).

## Fases B e C — implementadas em `tools/cs2-update/cs2-atualizador`
Um timer (`cs2-update.timer`, a cada 10 min) roda o script como root. A cada execução:
1. Compara o `PatchVersion` instalado com `ISteamApps/UpToDateCheck` (API pública da Steam, que devolve a versão exigida).
2. Procura release do CounterStrikeSharp cuja nota cite a versão do jogo e que ainda não instalamos.
3. Se o jogo está em dia e não há CSS novo: não faz nada.
4. Se há patch mas **nenhuma release do CSS cita a versão nova**: espera até 90 min (para não deixar o servidor caindo ao
   conectar) e depois atualiza só o jogo, porque desatualizado ninguém entra de qualquer jeito.
5. Se há jogadores (A2S): fica "pendente" e tenta de novo daqui a 10 min.
6. Sem jogadores: para o servidor pela API do Wings, faz backup do CSS, roda o SteamCMD num container descartável (reinstalando
   o SteamCMD se o binário estiver vazio), instala o CSS novo (confere o SHA-256 do GitHub), liga e observa 5 min.
7. Falhou: restaura o backup do CSS, liga e **não repete a mesma versão por 6 h**. O estado fica em `/var/lib/cs2-update/state.json`
   e o log em `/var/lib/cs2-update/log.txt`.

Instalar: `sudo tools/cs2-update/instalar-atualizador.sh` (faz uma simulação antes de ligar o timer).
Desligar: `sudo systemctl disable --now cs2-update.timer`. Simular: `sudo cs2-atualizador --check`.

**Limites conhecidos (por isso o Claude ainda entra em cena):** a verificação só pega queda imediata; o crash do CounterStrikeSharp
de 12/11 só aparecia quando um jogador conectava. Plugins do Metamod novos que falham, `ModoJogo.csproj` (versão da API) e
RetakesAllocator continuam sendo decisão do usuário. Se o log mostrar `failed`, chame o Claude com a skill `atualizar-cs2`.

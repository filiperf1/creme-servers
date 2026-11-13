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

## Fase B — Detectar e avisar (sem mudar nada no servidor)
Um timer systemd (a cada 30 min), serviço de **só leitura**, como o `hub-status`:
1. Versão instalada (`steam.inf`) contra `ISteamApps/UpToDateCheck` (API pública da Steam; devolve `required_version`).
2. Versão do CounterStrikeSharp instalada contra a última release do GitHub, e se a nota cita a versão nova do jogo
   (`Game Update 1.x.y.z`).
3. Sinais de problema: binário do SteamCMD com 0 bytes, `general protection fault ... counterstrikesharp.so` no kernel,
   plugin do Metamod com "Failed to load" no log.
4. Mostra o resultado no `status.json` do site (ou num arquivo) e **avisa o usuário** (Discord via webhook; o webhook é um
   segredo, fica fora do repo).

Custo: ~50 linhas de script. Risco: nenhum para o jogo. **Precisa de aprovação por criar um timer.**

## Fase C — Aplicar sozinho, com portões de segurança
Só roda quando **todas** as condições valem:
- A Fase B detectou patch **e** existe release do CounterStrikeSharp que cita a versão nova (senão espera e avisa).
- Não há jogadores (consulta A2S na porta 27015) e é horário de baixa (ex.: 04:00), ou o usuário confirmou.

Sequência: anuncia no jogo, para o servidor, faz backup (`css-backup-*`), roda o SteamCMD (reparado se preciso), instala o CSS
novo, desativa plugins do Metamod que falharem, liga e **verifica**: A2S responde, os plugins do CounterStrikeSharp carregaram
e não há queda por N minutos. Se falhar: restaura o backup do CSS e **avisa**; nunca fica em loop.

Fica fora da automação (sempre pergunta): `ModoJogo.csproj` (versão da API) e qualquer coisa que mexa em RetakesAllocator.

## Decisões que o usuário precisa tomar
1. Aprova a Fase B (timer de só leitura)? Qual canal de aviso (Discord, WhatsApp, só o site)?
2. Fase C: totalmente automático (madrugada) ou "o Claude prepara e eu aprovo"? Parar e ligar o servidor por API do Wings
   (o token já é usado pelo `cs2-console`, dentro de um script root) ou ainda pelo painel?
3. O `multiaddonmanager` fica desativado de vez?

## O que não dá para automatizar sem risco
Mudança de assinatura que nenhum projeto corrigiu ainda: o servidor fica parado ou desatualizado até sair release. O plano é
avisar cedo (Fase B), não adivinhar.

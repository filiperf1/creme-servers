---
name: coletar
description: Copia as configs atuais do servidor (nginx, systemd, SSH, CS2, Minecraft…) para o repositório creme-servers, sem segredos, revisa e faz commit e push. Use depois de mudar uma config do servidor ou quando o usuário pedir para versionar, salvar ou subir as configs.
---

# Coletar configs para o repositório

O repositório `/srv/creme-servers` é **público** no GitHub (`filiperf1/creme-servers`). Segurança vem primeiro.

## Passos
1. Pedir ao usuário (precisa de root, ler `/etc` e os volumes):
   ```
   ! sudo /srv/creme-servers/tools/coletar
   ```
   Se ele terminar com `ABORTED`, um segredo conhecido iria para o repo: **pare** e investigue o arquivo citado.
   Normalmente falta uma regra no `redact()` ou no `NOT_SECRET`.
2. Revisar `git -C /srv/creme-servers diff` linha por linha, procurando:
   - valores com cara de segredo que não viraram `<REDACTED>` (tokens, hashes longos, senhas);
   - nomes reais de pessoas ou logins (devem aparecer como `owner`/`admin`), e-mails, SteamIDs (`7656119…`);
   - hostnames privados (`*.ts.net`), IPs públicos (o da casa muda e não deve ir para o repo).
3. Arquivo novo para versionar: adicionar ao `MANIFEST` em `tools/coletar` e rodar de novo.
4. Varredura de segredos (o usuário roda, porque precisa de docker com sudo):
   ```
   ! sudo docker run --rm --network none -v /srv/creme-servers:/repo:ro zricethezav/gitleaks:v8.21.2 detect --source /repo --no-banner --redact
   ```
   Tem que terminar com `no leaks found`.
5. Commit com mensagem descrevendo o que mudou no servidor. **Confirme com o usuário antes do `git push`.**
6. Depois do push, conferir o CI: `gh run list -L1` e `gh run view <id>`.

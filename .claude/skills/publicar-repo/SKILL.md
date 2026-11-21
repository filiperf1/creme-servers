---
name: publicar-repo
description: Faz o push do repositório creme-servers (público) para o GitHub com as verificações de segurança - git status, busca por hostnames privados no diff, gitleaks e conferência do CI. Use quando o usuário pedir para subir, publicar ou dar push no repositório.
---

# Publicar o repositório (push seguro)

O repositório é **público**. Só execute esta skill quando o usuário pedir o push (ou invocar `/publicar-repo`).

## Passos
1. `cd /srv/creme-servers && git status -sb` e `git log --oneline origin/main..HEAD`. Se houver alterações
   não commitadas, avise e pergunte; não commite o que o usuário não pediu. Se não há commits à frente, pare.
2. Dados privados no diff: `git diff origin/main..HEAD | grep -n -iE 'ts\.net|192\.168\.|pix|token|senha|password'`.
   Revise cada achado; hostname `*.ts.net` ou IP da LAN em arquivo versionado = **não suba**, avise o usuário.
3. Gitleaks: `sudo -n /usr/local/sbin/scan-segredos` (sem senha, liberado no sudoers só para este script).
   - Saída "no leaks found" = ok. Qualquer achado = **não faça push**; mostre só o arquivo/regra (a saída já vem `--redact`).
   - Se der "a password is required" ou o script não existir, a instalação não foi feita: peça ao usuário o
     comando de `tools/publicar/README` (ou o `gitleaks` manual de `CLAUDE.md`) e espere o resultado dele.
4. `git push` (usa a conta `filiperf1` do `gh`). Nunca `--force`.
5. Conferir o CI: `gh run list --limit 1` e, se estiver rodando, `gh run watch` (ou volte a conferir). Relate o
   resultado; se falhar, mostre o motivo (`gh run view --log-failed | tail -30`) e **não conserte sem pedir**.
6. Responda: commits enviados (hashes), resultado do gitleaks e do CI. Diga o que **não** foi verificado.

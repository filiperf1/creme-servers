---
name: meta-doacao
description: Registra uma doação para a meta da bateria do servidor. Atualiza a barra, a porcentagem e os doadores no site mongrol.qzz.io e gera os anúncios para Discord e WhatsApp. Use quando o usuário disser que alguém doou, pedir para adicionar um doador ou atualizar o valor da meta.
---

# Meta de doação

Entrada: **nome** do doador (opcional) e **valor** em reais (ex.: "Rafael 13,36"). Se faltar o valor, pergunte.

## Passos
1. Ver a situação atual: `/srv/creme-servers/hub/bin/atualizar-meta --mostrar`
2. Aplicar: `/srv/creme-servers/hub/bin/atualizar-meta <valor> --nome "<Nome>"`
   - Sem nome: `atualizar-meta <valor>`. Para corrigir o total: `--total <valor>`. Para mudar a meta: `--meta <valor>`.
   - O script calcula a porcentagem (arredonda para baixo) e o "faltam", e não duplica doador. Não edite o HTML à mão.
3. Conferir no site (o `index.html` não é cacheado):
   `curl -s --resolve mongrol.qzz.io:443:127.0.0.1 https://mongrol.qzz.io/ | grep -E 'goal-pct|arrecadados|Faltam|<li>'`
4. Commit em `/srv/creme-servers`: `git add hub/public/index.html && git commit -m "Meta: R$ X (N%), doação de <Nome>"`.
   **Não faça push** sem o usuário pedir.
5. Anúncios: veja o maior N em `~/anuncio-discord-N.txt` / `~/anuncio-whatsapp-N.txt` e grave os dois com N+1.
   - **WhatsApp:** negrito com `*texto*`. **Discord:** negrito com `**texto**`.
   - Conteúdo: agradecimento ao doador pelo nome; a meta "R$ X de R$ 140 (N%)"; o link `https://mongrol.qzz.io/#apoie`.
   - Tom: informal, de amigos, poucos emojis (🔋 para a bateria, 🙏 para agradecer). Use como modelo de estilo o último arquivo existente.
   - Se o usuário pediu para incluir outra novidade (um comando, um mapa), coloque antes da parte da meta.
6. Responda com o novo total e a porcentagem, e mostre o texto do WhatsApp pronto para colar.

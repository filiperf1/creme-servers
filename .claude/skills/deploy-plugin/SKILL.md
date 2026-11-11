---
name: deploy-plugin
description: Compila e publica o plugin ModoJogo do CS2 (plugins/modojogo, C#) no servidor, com hot reload, e confere o log. Use depois de mudar o código do plugin ou quando o usuário pedir para atualizar ou publicar o plugin do CS2.
---

# Deploy do plugin ModoJogo

O deploy precisa de root, e **o sudo pede a senha do usuário**. O Claude prepara e confere; o usuário roda o comando de root.

## Antes
1. Ver o que muda: `git -C /srv/creme-servers status -s plugins/modojogo` e o diff.
2. Ver quem está jogando, porque o hot reload do ModoJogo não derruba ninguém, mas é bom saber:
   peça ao usuário `! sudo cs2-console "status"` e procure a linha `players :`.
   - Se a mudança mexer em **RetakesAllocator**, nunca recarregue com gente online (o `!guns` quebra até reconectarem).
3. Se mudou `ModuleVersion`, confira se faz sentido: patch para correção, minor para comando novo.

## Deploy
Peça ao usuário para rodar:
```
! sudo deploy-modojogo
```
Ele compila num container sem root e instala com hot reload. O fim da saída deve ter `0 Error(s)` e
`Finished loading plugin ModoJogo`. Se aparecer `Error(s)` diferente de 0 ou uma exceção, leia a saída e corrija.

## Depois
1. Testar o comando mexido pelo console, quando der: `! sudo cs2-console "css_<comando>"`.
   Comandos que mexem na partida (warmup, troca de modo ou de mapa) só com o servidor vazio ou com o usuário autorizando.
2. Atualizar `plugins/modojogo/LEIAME.md` se surgiu ou mudou um comando. Comandos que **todos** podem usar também vão em `hub/public/cs2/index.html`.
3. Commit com mensagem clara. Push só se o usuário pedir.
4. Diga o que foi testado e o que **não** foi.

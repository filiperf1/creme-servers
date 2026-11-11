# Hub Crème de la Crème

Página: https://mongrol.qzz.io — HTML/CSS/JS estático servido pelo nginx desta máquina,
atrás do proxy da Cloudflare.

## Como funciona
```
navegador ─HTTPS─> Cloudflare (proxy) ─HTTPS 443─> roteador ─> nginx (hub.conf)
                                                          ├─ /            → /srv/hub/public
                                                          └─ /status.json → /var/lib/hub-status/status.json
hub-status.timer (a cada 30 s) → bin/hub-status lê config/servers.json, testa cada servidor
                                 e grava o status.json
```

## Pastas
| Caminho | O que é |
|---|---|
| `config/servers.json` | Lista de servidores exibidos (fonte da verdade) |
| `config/pix.json` | Dados do Pix (chave, nome, cidade) |
| `bin/hub-status` | Gera o status (rodado pelo `hub-status.timer`) |
| `bin/gerar-pix` | Gera `public/pix.json` + QR Code a partir do `config/pix.json` |
| `public/index.html` | Textos da página |
| `public/assets/css/tokens.css` | Identidade visual: cores, fontes, raios |
| `public/assets/css/main.css` | Layout e componentes |
| `public/assets/js/app.js` | Busca o status e monta os cards |
| `public/assets/img/logo.svg` | Logo (placeholder) e favicon |

## Tarefas comuns

### Adicionar / remover / alterar um servidor
Edite `config/servers.json`. Em até 30 s aparece no site. Campos:
- `id`, `name`, `game`, `description`, `address` (o que os jogadores digitam)
- `join`: lista de passos de "Como entrar"
- `check`: como testar se está no ar
  - `{"type": "minecraft", "host": "127.0.0.1", "port": 10000}` (Minecraft Java)
  - `{"type": "tcp", "host": "127.0.0.1", "port": 27015}` (qualquer jogo: só testa a porta)
- `maintenance`: `true` mostra "Em manutenção" no lugar de "Offline"
- `hidden`: `true` esconde do site sem apagar

Testar sem esperar: `/srv/hub/bin/hub-status -p`

### Atualizar o Pix
1. Edite `config/pix.json`:
   - `chave`: e-mail, CPF/CNPJ (só números), chave aleatória ou telefone **com +55** (ex.: `+5511987654321`)
   - `nome`: nome do recebedor como está no banco (até 25 letras)
   - `cidade`: cidade do recebedor (até 15 letras)
   - `chave_exibida` (opcional): como mostrar a chave na página (ex.: mascarada)
2. Rode `/srv/hub/bin/gerar-pix`
3. Teste lendo o QR com o app do banco antes de divulgar.

Deixar `chave` vazia volta a mostrar "Em breve".

### Mudar textos
Edite `public/index.html`.

### Identidade visual (logo / cores)
Troque `public/assets/img/logo.svg` e os valores em `public/assets/css/tokens.css`.
Depois aumente o `?v=1` → `?v=2` nos links do `index.html` para a Cloudflare e os
navegadores pegarem a versão nova (ou use *Caching → Purge Everything* na Cloudflare).

### Salvar alterações no histórico
```bash
cd /srv/hub
git add -A && git commit -m "descreva a mudança"
git log --oneline        # histórico
```

## Serviços relacionados
| Serviço | Comando útil |
|---|---|
| Status | `systemctl status hub-status.timer` · `journalctl -u hub-status` |
| nginx | `sudo nginx -t && sudo systemctl reload nginx` · logs em `/var/log/nginx/hub.*.log` |
| Certificado | `sudo certbot certificates` (renova sozinho via `certbot.timer`) |
| DDNS | `sudo cf-ddns -v` (mantém `mongrol.qzz.io` laranja e `mc.mongrol.qzz.io` cinza) |

## Páginas de cada servidor
- `public/minecraft/index.html` e `public/cs2/index.html`: guia, como entrar e comandos.
  Para editar textos ou comandos, é só mudar o HTML e salvar (sem build).
- A faixa de status ao vivo usa `assets/js/server.js`, que lê o servidor pelo `data-server` do `<body>`.
- O link "Guia e comandos →" no card vem do campo `"page"` em `config/servers.json`.
- Novo servidor com página: copie uma das pastas, troque `data-server` e o conteúdo, e coloque `"page"` no servers.json.
- Se mudar CSS/JS, aumente o `?v=` nos links das páginas para furar o cache.

## Lista de doadores
Fica em `public/index.html`, na seção "Apoie" (bloco `<div class="donors">`). Para adicionar alguém, copie uma linha `<li>Nome (apelido)</li>`.

## Meta de doação
Em `public/index.html`, bloco `<div class="goal">`. Para atualizar: mude `value="75"` (e `max` se a meta mudar) no `<progress>`, a porcentagem (`goal-pct`), o "arrecadados" e o "Faltam". Quando a meta for batida, dá para trocar o título por "Meta batida!" ou remover o bloco.

## Site de skins do CS2 (/skins/)
- Site oficial do plugin WeaponPaints (PHP), em `/srv/skins` (fora deste git), traduzido e endurecido:
  sem `getskins.php`, erro de banco sem detalhes, só `data/skins_pt-BR.json`.
- nginx: bloco `location ^~ /skins/` em `/etc/nginx/sites-available/hub.conf` (só `index.php` executa;
  `class/`, `steamauth/`, `data/` bloqueados). Backup antes da mudança: `/root/hub.conf.bak-skins`.
- PHP: pool próprio `/etc/php/8.4/fpm/pool.d/skins.conf` (usuário `skins-web`, sobe só quando acessado).
- Config: `/srv/skins/class/config.php` (640 root:skins-web). Segredos em `/root/.secrets/steam-api-key`
  e `/root/.secrets/weaponpaints-web-db` (usuário MariaDB `weaponpaints_web`, só SELECT/INSERT/UPDATE).
- Atualizar: baixar `WeaponPaints-Website.zip` da release, refazer os ajustes e manter o `config.php`.

## Página nova de skins (/skins-beta/)
Página própria, com o visual do hub, em teste (o site antigo continua em /skins/).
- Tela: `public/skins-beta/` (index.html, skins.css, skins.js). Sem frameworks; CSP própria no nginx
  (`location ^~ /skins-beta/`) que libera só as imagens do GitHub (raw.githubusercontent.com) e os avatares da Steam.
- Catálogo: `public/skins-beta/catalog.json`, gerado por `sudo bin/gerar-catalogo-skins` a partir dos dados
  do plugin WeaponPaints. Rodar de novo quando o plugin for atualizado (skins novas).
- API: fonte em `api/skins-beta/api.php` (ver INSTALAR.md), rodando em `/srv/skins-beta-api/api.php` ( config em `/srv/skins-beta-api/config.php`, 640 root:skins-web).
  Pool PHP `skinsbeta` (`/etc/php/8.4/fpm/pool.d/skinsbeta.conf`), sessões em `/var/lib/skins-php/sessions-beta`.
  Login Steam por OpenID validado com a própria Steam; gravações só aceitam JSON do próprio site
  (cabeçalho X-Skins + Origin) e tudo é conferido contra o catálogo.
- Link direto para uma arma: `/skins-beta/#arma-<número>` (ex.: `#arma-7` = AK-47).

## Acesso de outros admins (SSH)
- SSH na porta 22. Da internet só entra com chave; da rede de casa (192.168.18.0/24) a senha também vale. Config em `/etc/ssh/sshd_config.d/10-acesso.conf` (`AllowUsers <usuários>`). O fail2ban bane IPs que erram demais (`sudo fail2ban-client status sshd`).
- De fora, conectar por `mc.mongrol.qzz.io` (nuvem cinza). `mongrol.qzz.io` passa pela Cloudflare e não serve para SSH.
- Grupo `hubadmin`: pode editar `/srv/hub` e `/srv/cs2-modojogo` (git compartilhado). O grupo `adm` lê os logs.
- Sudo limitado (`/etc/sudoers.d/<admin>`): reload/restart do nginx, restart do php8.4-fpm e do mariadb, `nginx -t`, `cs2-console`, `deploy-modojogo` e `gerar-catalogo-skins` (em `/usr/local/sbin`, donos root).
- Não dar a ninguém: grupo `docker`, sudo geral, editores ou scripts editáveis via sudo. Tudo isso vira root completo.
- Novo admin: `sudo useradd -m -s /bin/bash -G hubadmin,adm NOME && sudo passwd -l NOME`, colocar a chave em `/home/NOME/.ssh/authorized_keys` (700/600, dono NOME), incluir em `AllowUsers` e copiar o sudoers.

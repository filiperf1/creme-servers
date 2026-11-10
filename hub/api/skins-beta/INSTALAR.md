# API do /skins-beta/

Fonte versionada aqui; o que roda fica em `/srv/skins-beta-api/` (o `config.php` com segredos NÃO entra no git).

Para publicar uma mudança:
```bash
sudo install -o root -g skins-web -m 640 /srv/hub/api/skins-beta/api.php /srv/skins-beta-api/api.php
```

# API do /skins/

Fonte versionada aqui; o que roda fica em `/srv/skins-api/` (o `config.php` com segredos NÃO entra no git).

Para publicar uma mudança:
```bash
sudo install -o root -g skins-web -m 640 /srv/hub/api/skins/api.php /srv/skins-api/api.php
```

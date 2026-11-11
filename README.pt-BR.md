# creme-servers

[English](README.md) · **Português**

Servidores de jogo da galera "Crème de la Crème", rodando num **notebook velho** em casa.
Este repositório reúne tudo o que foi construído em volta deles: o site, um plugin próprio de CS2 e as configs do
sistema e dos jogos, com os segredos removidos.

- **Minecraft Java** (Paper): sobrevivência no difícil.
- **Counter-Strike 2**: Retake por padrão. Os jogadores podem votar pra virar Competitivo 5x5, sem reiniciar o servidor.
- **Site** com status ao vivo, guias de como entrar, meta de doação e um seletor de skins do CS2 com login da Steam.

| Início (status ao vivo) | Seletor de skins |
|---|---|
| ![Página inicial com o status dos dois servidores](docs/img/home.png) | ![Página de skins](docs/img/skins.png) |

## Arquitetura

O diagrama está no [README em inglês](README.md#architecture), com detalhes em [docs/architecture.md](docs/architecture.md)
e o porquê de cada escolha em [docs/decisions.md](docs/decisions.md).

Resumo:
- **Site:** os navegadores passam pela Cloudflare (proxy e HTTPS) e chegam no nginx da máquina.
- **Status:** um script Python testa os servidores a cada 30 s e grava o `status.json`.
- **Jogos:** rodam em containers Docker gerenciados pelo Pelican (painel + Wings). Os jogadores conectam direto, sem proxy.
- **Skins:** a página usa uma API PHP pequena com login pela Steam. O plugin WeaponPaints lê as escolhas do mesmo banco MariaDB.
- **IP de casa:** o `cf-ddns` atualiza o DNS na Cloudflare quando o IP muda.

## Destaques

- **Site sem build e sem backend próprio:** HTML, CSS e JS puros. Se o gerador de status parar, o site continua no ar.
- **Plugin de CS2 próprio, [`plugins/modojogo`](plugins/modojogo)** (C#, CounterStrikeSharp):
  - troca Retake ⇄ 5x5 por votação;
  - `!ready` no aquecimento do 5x5;
  - comandos de admin, como `!warmup <minutos>` e `!mapa`;
  - armas do `!guns` entregues na hora durante o aquecimento.
- **Seletor de skins com login da Steam:**
  - verificação OpenID 2.0 feita à mão;
  - todo valor é validado contra um catálogo gerado;
  - CSP rígida;
  - proteção contra CSRF.
- **Segurança numa conexão residencial:**
  - Cloudflare com certificado válido também na origem;
  - o painel nunca aparece na internet;
  - um pool PHP isolado por aplicação;
  - serviços systemd em sandbox;
  - SSH de fora só com chave, mais fail2ban;
  - admin extra com **sudo limitado**, em vez de root.
- **Configs versionadas sem vazar segredo:** o [`tools/coletar`](tools/coletar) esconde os valores sensíveis e aborta se
  qualquer segredo conhecido da máquina aparecer num arquivo. O CI ainda roda o gitleaks no histórico inteiro.
- **Feito pra um notebook sem bateria:** fechar a tampa não faz nada, e um monitor grava temperatura e energia com `fsync`.

## Estrutura

| Pasta | O que é | Fonte da verdade |
|---|---|---|
| [`hub/`](hub) | Site, gerador de status, gerador do Pix, catálogo e API de skins | este repo (`/srv/hub` no servidor é um atalho pra cá) |
| [`plugins/modojogo/`](plugins/modojogo) | Plugin de CS2 (C# / .NET 10) | este repo |
| [`infra/`](infra) | nginx, systemd, PHP-FPM, MariaDB, SSH, fail2ban, sudoers, Wings, scripts | o servidor, via `tools/coletar` |
| [`games/`](games) | Configs do CS2 e do Minecraft | o servidor, via `tools/coletar` |
| [`docs/`](docs) | Arquitetura, decisões, operação (em inglês) | este repo |

As anotações de operação estão em português: [`hub/LEIAME.md`](hub/LEIAME.md) e [`plugins/modojogo/LEIAME.md`](plugins/modojogo/LEIAME.md).

## O que **não** está aqui

- Segredos: tokens, senhas, chave da Steam, chaves do Wings.
- Dados dos jogadores: whitelist, ops, banco de logins, mundos, warps.
- Código de terceiros: os plugins usados (Retakes, WeaponPaints, RockTheVote, AuthMe…). Aqui ficam só as configs deles.
- Os dados do Pix: [`hub/config/pix.example.json`](hub/config/pix.example.json) mostra o formato.

## Licença

[MIT](LICENSE) para o código deste repositório. Plugins de terceiros e os jogos seguem as licenças deles.

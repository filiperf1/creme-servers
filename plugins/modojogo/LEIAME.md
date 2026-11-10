# ModoJogo (plugin CounterStrikeSharp)

Troca o servidor de CS2 entre **Retake** e **Competitivo 5x5** sem reiniciar.

| Comando | Quem | O que faz |
|---|---|---|
| `!comp` / `!retake` | todos | votação (60% dos conectados) |
| `!modo comp` / `!modo retake` | admin (@css/root) | troca na hora (também funciona no console do painel: `css_modo comp`) |
| `!ready` / `!unready` | todos | aquecimento do competitivo: começa quando todos nos times estão prontos (mínimo 2) |
| `!start` | admin | começa a partida na hora |
| `!mapa <nome>` (ou `!map`) | admin | troca de mapa na hora, sem votação (ex.: `!mapa mirage`, `!mapa anc`). Usa a lista do RockTheVote |

- Retake = plugins RetakesPlugin, InstadefusePlugin, RetakesAllocator carregados.
- Competitivo = esses três descarregados + `cfg/modojogo/comp.cfg` a cada mapa.
- Reiniciar o servidor sempre volta para Retake.
- O nome do servidor ganha o sufixo "Retake" ou "5x5".

## Compilar e instalar
```bash
cd ~/cs2-modojogo
sudo docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet build -c Release -o /src/out
G=/var/lib/pelican/volumes/999fb31a-9e46-4b50-a9cd-561fde616e8d/game/csgo
sudo cp out/ModoJogo.dll out/ModoJogo.deps.json $G/addons/counterstrikesharp/plugins/ModoJogo/
sudo cp cfg/*.cfg $G/cfg/modojogo/
sudo chown -R 999:987 $G/addons/counterstrikesharp/plugins/ModoJogo $G/cfg/modojogo
```
`lib/` tem as DLLs da API copiadas do servidor; se o CounterStrikeSharp for atualizado, copie de novo de `addons/counterstrikesharp/api/`.

## Ferramentas
- `tools/console-cs2 "comando"`: manda um comando ao console do CS2 pelo Wings e mostra a saída (vazio = só lê).

## Log do jogo
`server.cfg` liga `log on`: arquivos em `game/csgo/logs/` (um por mapa), com entradas/saídas, chat, rounds e placares.
Ver quem jogou:
`sudo grep -h 'entered the game' /var/lib/pelican/volumes/999fb31a-9e46-4b50-a9cd-561fde616e8d/game/csgo/logs/*.log`

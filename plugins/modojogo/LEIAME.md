# ModoJogo (plugin CounterStrikeSharp)

Troca o servidor de CS2 entre **Retake** e **Competitivo 5x5** sem reiniciar.

| Comando | Quem | O que faz |
|---|---|---|
| `!comp` / `!retake` | todos | votação (60% dos conectados) |
| `!modo comp` / `!modo retake` | admin (@css/root) | troca na hora (também funciona no console do painel: `css_modo comp`) |
| `!ready` / `!unready` | todos | aquecimento do competitivo: começa quando todos nos times estão prontos (mínimo 2) |
| `!start` | admin | começa a partida na hora |
| `!mapa <nome>` (ou `!map`) | admin | troca de mapa na hora, sem votação (ex.: `!mapa mirage`, `!mapa anc`). Usa a lista do RockTheVote |
| `!warmup <min>` (ou `!aquecimento`) | admin | aquecimento de N minutos (1 a 180), começa na hora ou reinicia o tempo. `!warmup` sozinho mostra quanto falta; `!warmup 0` encerra. Vale só para o mapa atual |

- Retake = plugins RetakesPlugin, InstadefusePlugin, RetakesAllocator carregados.
- Competitivo = esses três descarregados + `cfg/modojogo/comp.cfg` a cada mapa.
- Reiniciar o servidor sempre volta para Retake.
- O nome do servidor ganha o sufixo "Retake" ou "5x5".

## Compilar e instalar
Jeito simples (qualquer um do grupo `hubadmin`): `sudo deploy-modojogo`. Compila sem root e instala com hot reload. A cópia que vale é `/usr/local/sbin/deploy-modojogo`; `infra/scripts/deploy-modojogo` é a cópia versionada. Se mudar, o root reinstala.

Na mão:
```bash
cd ~/cs2-modojogo
sudo docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 dotnet build -c Release -o /src/out
G=/var/lib/pelican/volumes/999fb31a-9e46-4b50-a9cd-561fde616e8d/game/csgo
P=$G/addons/counterstrikesharp/plugins/ModoJogo
sudo mkdir -p $P/runtimes/linux-x64/native && sudo cp out/runtimes/linux-x64/native/libe_sqlite3.so $P/runtimes/linux-x64/native/
sudo cp out/Microsoft.Data.Sqlite.dll out/SQLitePCLRaw.*.dll out/ModoJogo.deps.json $P/
sudo cp out/ModoJogo.dll $P/   # por ultimo: o hot reload dispara ao trocar a DLL
sudo cp cfg/*.cfg $G/cfg/modojogo/
sudo chown -R 999:987 $G/addons/counterstrikesharp/plugins/ModoJogo $G/cfg/modojogo
```
A API vem do NuGet (`CounterStrikeSharp.API`), na mesma versão do servidor. Se o CounterStrikeSharp do servidor for atualizado, suba a versão no `ModoJogo.csproj`.

## Ferramentas
- `sudo cs2-console "comando"` (script em `infra/scripts/cs2-console`): manda um comando ao console do CS2 pelo Wings e mostra a saída (vazio = só lê).

## Log do jogo
`server.cfg` liga `log on`: arquivos em `game/csgo/logs/` (um por mapa), com entradas/saídas, chat, rounds e placares.
Ver quem jogou:
`sudo grep -h 'entered the game' /var/lib/pelican/volumes/999fb31a-9e46-4b50-a9cd-561fde616e8d/game/csgo/logs/*.log`

## Armas do !guns no aquecimento (ArmasAquecimento.cs)
No modo Retake, durante o aquecimento, entrega a primaria e a pistola escolhidas no `!guns`:
ao renascer e na hora em que a escolha muda (le `plugins/RetakesAllocator/weapons.db` a cada 1 s,
somente leitura). O banco guarda o indice da arma nas listas do `RetakesAllocator.json`, entao novas
armas devem ser acrescentadas no FIM das listas. Quem marcou AWP (as vezes/sempre) recebe a AWP no lugar da primaria.
O build copia Microsoft.Data.Sqlite (CopyLocalLockFileAssemblies); se der erro de dono em out/ ou obj/,
apague com sudo.

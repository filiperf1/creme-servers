// ModoJogo: troca o servidor entre Retake e Competitivo 5x5 sem reiniciar.
//
//   !comp / !retake        votam pela troca (60% dos jogadores conectados)
//   !modo comp|retake      admin (@css/root) troca na hora
//   !ready / !unready      no competitivo, marca pronto durante o aquecimento
//   !start                 admin forca o inicio da partida
//   !mapa <nome>           admin troca de mapa na hora (ex.: !mapa mirage)
//   !warmup <min>          admin poe aquecimento de N minutos (0 encerra; sem numero mostra o tempo)
//
// Retake  = plugins RetakesPlugin + InstadefusePlugin + RetakesAllocator carregados.
// Comp    = esses tres descarregados + cfg/modojogo/comp.cfg aplicado a cada mapa.
// Ao reiniciar o servidor tudo carrega de novo, entao ele sempre volta em Retake.
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;

namespace ModoJogo;

public partial class ModoJogoPlugin : BasePlugin
{
    public override string ModuleName => "ModoJogo";
    public override string ModuleVersion => "1.2.0";
    public override string ModuleAuthor => "mongrol";
    public override string ModuleDescription => "Troca entre Retake e Competitivo 5x5";

    private enum Modo { Retake, Comp }

    // Ordem importa: o Allocator depende do Retakes, entao sai primeiro e entra por ultimo.
    private static readonly string[] PluginsRetake = { "RetakesAllocator", "InstadefusePlugin", "RetakesPlugin" };
    private const double PorcentagemVoto = 0.6;
    private const int MinimoProntos = 2;

    private Modo _modo = Modo.Retake;
    private readonly HashSet<ulong> _votosComp = new();
    private readonly HashSet<ulong> _votosRetake = new();
    private readonly HashSet<ulong> _prontos = new();
    private string _nomeBase = "";
    private bool _trocando;

    private static string Prefixo => $" {ChatColors.Green}[Modo]{ChatColors.Default}";
    private static void Avisar(string msg) => Server.PrintToChatAll($"{Prefixo} {msg}");
    private static void Responder(CCSPlayerController p, string msg) => p.PrintToChat($"{Prefixo} {msg}");

    public override void Load(bool hotReload)
    {
        _nomeBase = ConVar.Find("hostname")?.StringValue ?? "";
        // Recarregado com o servidor ligado: o hostname ja tem o sufixo do modo; tira e recupera o modo.
        if (_nomeBase.EndsWith(" 5x5")) { _modo = Modo.Comp; _nomeBase = _nomeBase[..^4]; }
        else if (_nomeBase.EndsWith(" Retake")) _nomeBase = _nomeBase[..^7];
        RegisterListener<Listeners.OnMapStart>(_ => AoIniciarMapa());
        IniciarArmasAquecimento();
        IniciarComandoWarmup();
        RegisterListener<Listeners.OnClientDisconnect>(slot =>
        {
            var p = Utilities.GetPlayerFromSlot(slot);
            if (p == null || !p.IsValid) return;
            _votosComp.Remove(p.SteamID);
            _votosRetake.Remove(p.SteamID);
            _prontos.Remove(p.SteamID);
            Server.NextFrame(VerificarProntos);
        });
    }

    // ---------- ciclo do mapa ----------
    private void AoIniciarMapa()
    {
        _votosComp.Clear();
        _votosRetake.Clear();
        _prontos.Clear();
        _trocando = false;
        // Aplica ja (vale mesmo com o servidor vazio/hibernando) e de novo 3 s depois,
        // caso algum cfg do proprio jogo (gamemode_*.cfg, server.cfg) rode depois e sobrescreva.
        AplicarModo();
        AddTimer(3.0f, () =>
        {
            AplicarModo();
            if (_modo == Modo.Comp)
            {
                Avisar($"Modo {ChatColors.Gold}Competitivo 5x5{ChatColors.Default}. Aquecimento: digite {ChatColors.Lime}!ready{ChatColors.Default} quando estiver pronto.");
            }
        }, TimerFlags.STOP_ON_MAPCHANGE);
        AddTimer(30.0f, LembrarReady, TimerFlags.REPEAT | TimerFlags.STOP_ON_MAPCHANGE);
    }

    private void AplicarModo()
    {
        AtualizarNome();
        if (_modo == Modo.Comp) Server.ExecuteCommand("exec modojogo/comp.cfg");
    }

    private void AtualizarNome()
    {
        if (string.IsNullOrEmpty(_nomeBase)) return;
        var sufixo = _modo == Modo.Comp ? "5x5" : "Retake";
        Server.ExecuteCommand($"hostname \"{_nomeBase} {sufixo}\"");
    }

    // ---------- troca de modo ----------
    private void TrocarModo(Modo novo)
    {
        if (_trocando || novo == _modo) return;
        _trocando = true;
        _modo = novo;
        var mapa = Server.MapName;

        if (novo == Modo.Comp)
        {
            Avisar($"Trocando para {ChatColors.Gold}Competitivo 5x5{ChatColors.Default}. O mapa vai recarregar...");
            foreach (var plugin in PluginsRetake)
                Server.ExecuteCommand($"css_plugins unload {plugin}");
        }
        else
        {
            Avisar($"Trocando para {ChatColors.Gold}Retake{ChatColors.Default}. O mapa vai recarregar...");
            Server.ExecuteCommand("exec modojogo/retake.cfg");
            foreach (var plugin in PluginsRetake.Reverse())
                Server.ExecuteCommand($"css_plugins load {plugin}");
        }
        // Servidor vazio hiberna e os timers param: nesse caso troca o mapa na hora.
        if (Humanos().Count == 0)
            Server.ExecuteCommand($"changelevel {mapa}");
        else
            AddTimer(4.0f, () => Server.ExecuteCommand($"changelevel {mapa}"));
    }

    private static List<CCSPlayerController> Humanos() =>
        Utilities.GetPlayers()
            .Where(p => p.IsValid && !p.IsBot && !p.IsHLTV && (int)p.Connected == 0 /* conectado de fato */)
            .ToList();

    private void Votar(CCSPlayerController? player, Modo alvo)
    {
        if (player == null || !player.IsValid) return;
        var nome = alvo == Modo.Comp ? "Competitivo 5x5" : "Retake";
        if (_modo == alvo) { Responder(player, $"O servidor já está no modo {nome}."); return; }
        if (_trocando) return;

        var votos = alvo == Modo.Comp ? _votosComp : _votosRetake;
        if (!votos.Add(player.SteamID)) { Responder(player, "Você já votou."); return; }

        var total = Humanos().Count;
        var necessarios = Math.Max(1, (int)Math.Ceiling(total * PorcentagemVoto));
        var comando = alvo == Modo.Comp ? "!comp" : "!retake";
        Avisar($"{player.PlayerName} quer {ChatColors.Gold}{nome}{ChatColors.Default} ({votos.Count}/{necessarios}). Digite {ChatColors.Lime}{comando}{ChatColors.Default} para votar.");
        if (votos.Count >= necessarios) TrocarModo(alvo);
    }

    [ConsoleCommand("css_comp", "Vota para trocar para o Competitivo 5x5")]
    [ConsoleCommand("css_competitivo", "Vota para trocar para o Competitivo 5x5")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void CmdComp(CCSPlayerController? player, CommandInfo info) => Votar(player, Modo.Comp);

    [ConsoleCommand("css_retake", "Vota para trocar para o Retake")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void CmdRetake(CCSPlayerController? player, CommandInfo info) => Votar(player, Modo.Retake);

    [ConsoleCommand("css_modo", "Admin: troca o modo na hora (comp ou retake)")]
    [CommandHelper(minArgs: 1, usage: "<comp|retake>", whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    [RequiresPermissions("@css/root")]
    public void CmdModo(CCSPlayerController? player, CommandInfo info)
    {
        var arg = info.GetArg(1).ToLowerInvariant();
        Modo? alvo = arg switch
        {
            "comp" or "competitivo" or "5x5" => Modo.Comp,
            "retake" or "retakes" => Modo.Retake,
            _ => null,
        };
        if (alvo == null) { info.ReplyToCommand("Uso: !modo comp | !modo retake"); return; }
        if (alvo == _modo) { info.ReplyToCommand($"Já está no modo {arg}."); return; }
        TrocarModo(alvo.Value);
    }

    // ---------- aquecimento e !ready (so no competitivo) ----------
    private static bool EmAquecimento() =>
        Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules")
            .FirstOrDefault()?.GameRules?.WarmupPeriod ?? false;

    private static List<CCSPlayerController> NosTimes() =>
        Humanos().Where(p => p.Team is CsTeam.Terrorist or CsTeam.CounterTerrorist).ToList();

    private bool PodeUsarReady(CCSPlayerController? player)
    {
        if (player == null || !player.IsValid) return false;
        if (_modo != Modo.Comp) { Responder(player, "Esse comando só funciona no modo Competitivo."); return false; }
        if (!EmAquecimento()) { Responder(player, "A partida já começou."); return false; }
        return true;
    }

    [ConsoleCommand("css_ready", "Marca que você está pronto")]
    [ConsoleCommand("css_pronto", "Marca que você está pronto")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void CmdReady(CCSPlayerController? player, CommandInfo info)
    {
        if (!PodeUsarReady(player)) return;
        if (player!.Team is not (CsTeam.Terrorist or CsTeam.CounterTerrorist)) { Responder(player, "Entre em um time primeiro."); return; }
        if (!_prontos.Add(player.SteamID)) { Responder(player, "Você já está pronto."); return; }
        var times = NosTimes();
        Avisar($"{player.PlayerName} está {ChatColors.Lime}pronto{ChatColors.Default} ({times.Count(p => _prontos.Contains(p.SteamID))}/{times.Count}).");
        VerificarProntos();
    }

    [ConsoleCommand("css_unready", "Desmarca o pronto")]
    [ConsoleCommand("css_naopronto", "Desmarca o pronto")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_ONLY)]
    public void CmdUnready(CCSPlayerController? player, CommandInfo info)
    {
        if (!PodeUsarReady(player)) return;
        if (_prontos.Remove(player!.SteamID))
            Avisar($"{player.PlayerName} {ChatColors.Red}não está mais pronto{ChatColors.Default}.");
    }

    // ---------- !mapa (admin): troca de mapa na hora, sem votacao ----------
    private static readonly string[] MapasPadrao = { "de_dust2", "de_mirage", "de_inferno", "de_nuke", "de_ancient", "de_anubis" };

    // Usa a mesma lista do RockTheVote (plugins/RockTheVote/maplist.txt); se nao achar, usa a lista padrao.
    private string[] Mapas()
    {
        try
        {
            var arquivo = Path.Combine(ModuleDirectory, "..", "RockTheVote", "maplist.txt");
            var mapas = File.ReadAllLines(arquivo)
                .Select(l => l.Split(':')[0].Trim())
                .Where(l => l.Length > 0 && !l.StartsWith("//"))
                .ToArray();
            if (mapas.Length > 0) return mapas;
        }
        catch { }
        return MapasPadrao;
    }

    [ConsoleCommand("css_mapa", "Admin: troca de mapa na hora")]
    [ConsoleCommand("css_map", "Admin: troca de mapa na hora")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    [RequiresPermissions("@css/root")]
    public void CmdMapa(CCSPlayerController? player, CommandInfo info)
    {
        var mapas = Mapas();
        var lista = string.Join(", ", mapas.Select(m => m.Replace("de_", "")));
        if (info.ArgCount < 2) { info.ReplyToCommand($"Uso: !mapa <nome>. Mapas: {lista}"); return; }

        var busca = info.GetArg(1).ToLowerInvariant();
        // aceita "mirage", "de_mirage" ou so o comeco ("mir"); dust2 tambem aceita "dust"
        var achados = mapas.Where(m => m.Equals(busca, StringComparison.OrdinalIgnoreCase)
                                    || m.Equals("de_" + busca, StringComparison.OrdinalIgnoreCase)).ToList();
        if (achados.Count == 0)
            achados = mapas.Where(m => m.Replace("de_", "").StartsWith(busca, StringComparison.OrdinalIgnoreCase)).ToList();
        if (achados.Count != 1)
        {
            info.ReplyToCommand(achados.Count == 0
                ? $"Mapa \"{busca}\" não encontrado. Mapas: {lista}"
                : $"Mais de um mapa combina com \"{busca}\": {string.Join(", ", achados)}");
            return;
        }

        var mapa = achados[0];
        Avisar($"O admin trocou o mapa para {ChatColors.Gold}{mapa}{ChatColors.Default}.");
        if (Humanos().Count == 0)
            Server.ExecuteCommand($"changelevel {mapa}");
        else
            AddTimer(3.0f, () => Server.ExecuteCommand($"changelevel {mapa}"));
    }

    [ConsoleCommand("css_start", "Admin: começa a partida agora")]
    [CommandHelper(whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    [RequiresPermissions("@css/root")]
    public void CmdStart(CCSPlayerController? player, CommandInfo info)
    {
        if (_modo != Modo.Comp || !EmAquecimento()) { info.ReplyToCommand("Só funciona no aquecimento do Competitivo."); return; }
        ComecarPartida("O admin começou a partida.");
    }

    private void VerificarProntos()
    {
        if (_modo != Modo.Comp || _trocando || !EmAquecimento()) return;
        var times = NosTimes();
        if (times.Count < MinimoProntos) return;
        if (times.All(p => _prontos.Contains(p.SteamID)))
            ComecarPartida("Todos prontos!");
    }

    private void ComecarPartida(string motivo)
    {
        _prontos.Clear();
        Avisar($"{ChatColors.Gold}{motivo}{ChatColors.Default} A partida começa em instantes. Boa sorte!");
        Server.ExecuteCommand("mp_warmup_pausetimer 0");
        Server.ExecuteCommand("mp_warmup_end");
    }

    private void LembrarReady()
    {
        if (_modo != Modo.Comp || !EmAquecimento()) return;
        var times = NosTimes();
        var faltam = times.Where(p => !_prontos.Contains(p.SteamID)).Select(p => p.PlayerName).ToList();
        if (faltam.Count == 0) return;
        Avisar($"Aquecimento: digite {ChatColors.Lime}!ready{ChatColors.Default}. Faltam: {string.Join(", ", faltam)}");
    }
}

// Armas do !guns no aquecimento (modo Retake).
//
// O RetakesAllocator so entrega as armas no inicio de cada round de retake; no aquecimento
// nao tem round, entao a escolha do !guns nunca chega na mao. Aqui, so durante o aquecimento
// do modo Retake:
//  - ao renascer, o jogador recebe a primaria e a pistola salvas no !guns;
//  - a cada 1 s le o banco do Allocator (somente leitura) e, se alguem trocou a escolha,
//    troca a arma na hora.
// AWP: quem marcou AWP (as vezes/sempre) no !guns recebe a AWP no lugar da primaria.
// O banco guarda o INDICE da arma nas listas do RetakesAllocator.json, entao a config e lida
// do mesmo arquivo (relida quando muda).

using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace ModoJogo;

public partial class ModoJogoPlugin
{
    // Awp: 0 = Never, 1 = Sometimes, 2 = Always (enum GiveAwp do Allocator). No aquecimento, qualquer valor > 0 = AWP no lugar da primaria.
    private record Escolha(int TPri, int CtPri, int TSec, int CtSec, int Awp);
    private static readonly Escolha SemEscolha = new(-1, -1, -1, -1, -1);

    private readonly Dictionary<string, Escolha> _escolhasVistas = new();
    private Dictionary<string, List<string>> _listasArmas = new();
    private DateTime _cfgArmasMtime = DateTime.MinValue;
    private bool _erroArmasLogado;

    private string CssDir => Path.GetFullPath(Path.Combine(ModuleDirectory, "..", ".."));
    private string AllocDbPath => Path.Combine(CssDir, "plugins", "RetakesAllocator", "weapons.db");
    private string AllocCfgPath => Path.Combine(CssDir, "configs", "plugins", "RetakesAllocator", "RetakesAllocator.json");

    private void IniciarArmasAquecimento()
    {
        AddTimer(1.0f, VerificarTrocasArmas, TimerFlags.REPEAT);
        RegisterEventHandler<EventPlayerSpawn>((ev, _) =>
        {
            var p = ev.Userid;
            if (p == null || !p.IsValid || p.IsBot) return HookResult.Continue;
            var steamId = p.SteamID;
            AddTimer(0.3f, () =>
            {
                var pl = Utilities.GetPlayerFromSteamId(steamId);
                if (pl == null || !ArmasAquecimentoAtivas() || !Vivo(pl)) return;
                var banco = LerEscolhas();
                if (banco == null) return;
                var auth = SteamId2(pl);
                if (!banco.TryGetValue(auth, out var e)) return;
                _escolhasVistas[auth] = e;
                EntregarEscolha(pl, e, primaria: true, pistola: true);
            });
            return HookResult.Continue;
        });
    }

    private bool ArmasAquecimentoAtivas()
    {
        if (_modo != Modo.Retake) return false;
        var regras = Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules").FirstOrDefault()?.GameRules;
        return regras != null && regras.WarmupPeriod;
    }

    private static bool Vivo(CCSPlayerController p) =>
        p.IsValid && p.PawnIsAlive && (p.Team == CsTeam.Terrorist || p.Team == CsTeam.CounterTerrorist);

    private static string SteamId2(CCSPlayerController p)
    {
        var conta = (uint)(p.SteamID & 0xFFFFFFFF);
        return $"STEAM_0:{conta & 1}:{conta >> 1}";
    }

    private void VerificarTrocasArmas()
    {
        if (!ArmasAquecimentoAtivas()) return;
        var jogadores = Utilities.GetPlayers().Where(p => !p.IsBot && Vivo(p)).ToList();
        if (jogadores.Count == 0) return;
        var banco = LerEscolhas();
        if (banco == null) return;

        foreach (var p in jogadores)
        {
            var auth = SteamId2(p);
            var atual = banco.GetValueOrDefault(auth, SemEscolha);
            if (!_escolhasVistas.TryGetValue(auth, out var antes))
            {
                // Primeira vez que vemos: so registra (o spawn ja entregou).
                _escolhasVistas[auth] = atual;
                continue;
            }
            if (antes == atual) continue;
            _escolhasVistas[auth] = atual;

            var t = p.Team == CsTeam.Terrorist;
            var mudouPri = (t ? antes.TPri != atual.TPri : antes.CtPri != atual.CtPri) || (antes.Awp > 0) != (atual.Awp > 0);
            var mudouSec = t ? antes.TSec != atual.TSec : antes.CtSec != atual.CtSec;
            if (mudouPri || mudouSec) EntregarEscolha(p, atual, mudouPri, mudouSec);
        }
    }

    private void EntregarEscolha(CCSPlayerController p, Escolha e, bool primaria, bool pistola)
    {
        if (!CarregarListasArmas()) return;
        var t = p.Team == CsTeam.Terrorist;
        if (primaria)
            Trocar(p, e.Awp > 0 ? "weapon_awp" : Arma(t ? "PrimaryT" : "PrimaryCt", t ? e.TPri : e.CtPri), gear_slot_t.GEAR_SLOT_RIFLE);
        if (pistola)
            Trocar(p, Arma(t ? "PistolsT" : "PistolsCt", t ? e.TSec : e.CtSec), gear_slot_t.GEAR_SLOT_PISTOL);
    }

    private string? Arma(string lista, int indice) =>
        _listasArmas.TryGetValue(lista, out var l) && indice >= 0 && indice < l.Count ? l[indice] : null;

    private static void Trocar(CCSPlayerController p, string? item, gear_slot_t slot)
    {
        if (item == null || !Vivo(p)) return;
        p.RemoveItemBySlot(slot);
        p.GiveNamedItem(item);
    }

    // Le as listas de armas do RetakesAllocator.json (indice -> weapon_x). Relida quando o arquivo muda.
    private bool CarregarListasArmas()
    {
        try
        {
            var mtime = File.GetLastWriteTimeUtc(AllocCfgPath);
            if (mtime == _cfgArmasMtime && _listasArmas.Count > 0) return true;
            var opcoes = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            using var doc = JsonDocument.Parse(File.ReadAllText(AllocCfgPath), opcoes);
            var armas = doc.RootElement.GetProperty("Weapons");
            var novo = new Dictionary<string, List<string>>();
            foreach (var nome in new[] { "PrimaryT", "PrimaryCt", "PistolsT", "PistolsCt" })
                novo[nome] = armas.GetProperty(nome).EnumerateArray().Select(a => a.GetProperty("Item").GetString() ?? "").ToList();
            _listasArmas = novo;
            _cfgArmasMtime = mtime;
            return true;
        }
        catch (Exception ex)
        {
            LogarErroArmas("config do RetakesAllocator", ex);
            return false;
        }
    }

    private Dictionary<string, Escolha>? LerEscolhas()
    {
        try
        {
            if (!File.Exists(AllocDbPath)) return null;
            using var con = new SqliteConnection($"Data Source={AllocDbPath};Mode=ReadOnly;Pooling=False");
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT auth, t_primary, ct_primary, t_secondary, ct_secondary, give_awp FROM weapons";
            using var r = cmd.ExecuteReader();
            var res = new Dictionary<string, Escolha>();
            while (r.Read())
                res[r.GetString(0)] = new Escolha(r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5));
            _erroArmasLogado = false;
            return res;
        }
        catch (Exception ex)
        {
            // Banco ocupado por um instante (Allocator gravando) e normal; so loga uma vez.
            LogarErroArmas("banco do RetakesAllocator", ex);
            return null;
        }
    }

    private void LogarErroArmas(string onde, Exception ex)
    {
        if (_erroArmasLogado) return;
        _erroArmasLogado = true;
        Logger.LogWarning("[ArmasAquecimento] Falha ao ler {Onde}: {Msg}", onde, ex.Message);
    }
}

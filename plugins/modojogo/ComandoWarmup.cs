// !warmup (admin): controla o aquecimento.
//   !warmup 60     aquecimento de 60 minutos (comeca na hora; se ja estiver em aquecimento, reinicia o tempo)
//   !warmup        mostra quanto tempo falta
//   !warmup 0      encerra o aquecimento agora (tambem aceita off/fim)
// O tempo vale so para o mapa atual: na troca de mapa o mp_warmuptime volta ao valor anterior.
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Attributes.Registration;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Utils;

namespace ModoJogo;

public partial class ModoJogoPlugin
{
    private const int WarmupMaxMinutos = 180;
    private float? _warmuptimeOriginal;

    private void IniciarComandoWarmup()
    {
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            if (_warmuptimeOriginal is not float original) return;
            _warmuptimeOriginal = null;
            Server.NextFrame(() => Server.ExecuteCommand($"mp_warmuptime {original}"));
        });
    }

    private static CCSGameRules? Regras() =>
        Utilities.FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules").FirstOrDefault()?.GameRules;

    private static string Duracao(float segundos)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, segundos));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}h{t.Minutes:00}min" : t.Minutes > 0 ? $"{t.Minutes}min{t.Seconds:00}s" : $"{t.Seconds}s";
    }

    [ConsoleCommand("css_warmup", "Admin: aquecimento de N minutos (0 encerra)")]
    [ConsoleCommand("css_aquecimento", "Admin: aquecimento de N minutos (0 encerra)")]
    [CommandHelper(usage: "[minutos]", whoCanExecute: CommandUsage.CLIENT_AND_SERVER)]
    [RequiresPermissions("@css/root")]
    public void CmdWarmup(CCSPlayerController? player, CommandInfo info)
    {
        var regras = Regras();
        if (info.ArgCount < 2)
        {
            if (regras == null || !regras.WarmupPeriod) { info.ReplyToCommand("Não está em aquecimento. Uso: !warmup <minutos> (0 encerra)."); return; }
            var tempo = ConVar.Find("mp_warmuptime")?.GetPrimitiveValue<float>() ?? 0;
            var pausado = (ConVar.Find("mp_warmup_pausetimer")?.GetPrimitiveValue<int>() ?? 0) != 0;
            info.ReplyToCommand(pausado
                ? "Aquecimento sem tempo (esperando !ready)."
                : $"Aquecimento: faltam {Duracao(regras.WarmupPeriodStart + tempo - Server.CurrentTime)}.");
            return;
        }

        var arg = info.GetArg(1).ToLowerInvariant();
        if (arg is "off" or "fim" or "sair") arg = "0";
        if (!int.TryParse(arg, out var minutos) || minutos < 0 || minutos > WarmupMaxMinutos)
        {
            info.ReplyToCommand($"Uso: !warmup <minutos>, de 1 a {WarmupMaxMinutos}. !warmup 0 encerra o aquecimento.");
            return;
        }

        if (minutos == 0)
        {
            if (regras == null || !regras.WarmupPeriod) { info.ReplyToCommand("Não está em aquecimento."); return; }
            _prontos.Clear();
            Avisar($"O admin {ChatColors.Gold}encerrou o aquecimento{ChatColors.Default}. Valendo!");
            Server.ExecuteCommand("mp_warmup_pausetimer 0");
            Server.ExecuteCommand("mp_warmup_end");
            return;
        }

        var cvar = ConVar.Find("mp_warmuptime");
        _warmuptimeOriginal ??= cvar?.GetPrimitiveValue<float>();
        Server.ExecuteCommand("mp_warmup_pausetimer 0");
        Server.ExecuteCommand($"mp_warmuptime {minutos * 60}");
        Server.ExecuteCommand("mp_warmup_start");
        Avisar($"Aquecimento de {ChatColors.Gold}{minutos} min{ChatColors.Default} iniciado pelo admin.");
    }
}

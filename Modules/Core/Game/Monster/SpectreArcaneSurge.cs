using GameServer.Core.Protocol.Instance;

public static partial class Game
{
    sealed class AllyArcaneSurge(uint source)
    {
        public uint Source { get; } = source;
        public readonly Dictionary<(int CastSpeed, int ManaRegen), double> Instances = [];
        public (int CastSpeed, int ManaRegen, double Until) Shown;
    }

    static readonly RuleTable<object, AllyArcaneSurge> AllyArcaneSurges = new();

    static void GrantSpectreArcaneSurgeLocked(Player player, double now)
    {
        if (player.Summons.Fighters.Count == 0 || StatSourceValues(player).GetValueOrDefault(Stat.SpectresGainArcaneSurgeWhenYouDo) == 0)
            return;
        foreach (var fighter in player.Summons.Fighters.Values)
        {
            if (fighter.Definition.Kind != "Spectre" || fighter.Monster.SummonerId is not null
                || fighter.Monster.Dead || fighter.Monster.Life == 0) continue;
            GrantAllyArcaneSurgeLocked(player, fighter.Monster, fighter.Id, now, ArcaneSurgeCastSpeed, ArcaneSurgeManaRegen);
            player.Summons.RefreshAt = 0;
        }
    }

    static void GrantAllyArcaneSurgeLocked(Player player, object ally, uint id, double now, int castSpeed, int manaRegen)
    {
        var surge = AllyArcaneSurges.GetValue(ally, _ => new(player.Id));
        RememberArcaneSurge(surge.Instances, now, now + ArcaneSurgeSeconds, castSpeed, manaRegen);
        AllyArcaneSurgeAt(player, ally, id, now);
    }

    static (int CastSpeed, int ManaRegen, double Until) AllyArcaneSurgeAt(Player player, object ally, uint id, double now)
    {
        if (!AllyArcaneSurges.TryGetValue(ally, out var surge)) return (0, 0, double.NegativeInfinity);
        var active = StrongestArcaneSurge(surge.Instances, now);
        if (active.Until <= now)
            ClearAllyArcaneSurgeLocked(player, ally, id);
        else if (surge.Shown.Until <= now || surge.Shown.CastSpeed != active.CastSpeed
            || surge.Shown.ManaRegen != active.ManaRegen || active.Until - surge.Shown.Until >= ArcaneSurgeRepresentSeconds)
        {
            player.Area.Buffs.Set(id, new(ArcaneSurgeBuffRow, surge.Source, U68: Buff.Seconds(active.Until - now)));
            surge.Shown = active;
        }
        return active;
    }

    static void ClearAllyArcaneSurgeLocked(Player player, object ally, uint id)
    {
        if (AllyArcaneSurges.TryGetValue(ally, out var surge) && AllyArcaneSurges.Remove(ally))
            player.Area.Buffs.Clear(id, ArcaneSurgeBuffRow, surge.Source);
    }
}

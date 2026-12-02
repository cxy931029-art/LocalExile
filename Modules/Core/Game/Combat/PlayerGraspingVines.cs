public static partial class Game
{
    const ushort PlayerGraspingVinesBuffRow = 981;
    // ReminderTextGraspingVines: at most ten vines and 8% less movement speed per vine.
    const int PlayerGraspingVineLimit = 10;
    const int PlayerGraspingVineSlowPct = 8;

    sealed class PlayerGraspingVines(Player player, double now)
    {
        public readonly GameArea Area = player.Area;
        public readonly int Epoch = player.IncomingHitEpoch;
        public int Stacks;
        double observedMovement = player.Walk.ObserveTravel(now).Moving;
        double carriedMovement;

        public bool Current(Player player) =>
            ReferenceEquals(Area, player.Area) && Epoch == player.IncomingHitEpoch && player.PlayerLife > 0;

        public void Advance(Player player, double now)
        {
            double moving = Math.Max(observedMovement, player.Walk.ObserveTravel(now).Moving);
            carriedMovement += moving - observedMovement;
            observedMovement = moving;
            // The player reminder does not give an interval. Use the same walking cadence as monster vines.
            int broken = (int)Math.Min(Stacks, carriedMovement / GraspingVineBreakSeconds);
            Stacks -= broken;
            carriedMovement = Stacks > 0 ? carriedMovement - broken * GraspingVineBreakSeconds : 0;
        }
    }

    static readonly RuleTable<Player, PlayerGraspingVines> PlayerVines = new();

    static int PlayerGraspingVinesMovementPct(Player player) =>
        PlayerVines.TryGetValue(player, out var vines) && vines.Current(player) ? -vines.Stacks * PlayerGraspingVineSlowPct : 0;

    static void GainPlayerGraspingVinesLocked(Player player, double now)
    {
        if (player.PlayerLife == 0) return;
        int amount = PlayerStatValues(player).GetValueOrDefault(Stat.GainXGraspingVinesWhenYouTakeACriticalStrike);
        if (amount <= 0) return;
        if (!PlayerVines.TryGetValue(player, out var vines) || !vines.Current(player))
        {
            PlayerVines.AddOrUpdate(player, vines = new(player, now));
            EveryFrameAsPlayer(player, () => PlayerVines.TryGetValue(player, out var active) && ReferenceEquals(active, vines), _ =>
            {
                StepPlayerGraspingVinesLocked(player, vines);
                return Task.CompletedTask;
            });
        }
        int previous = vines.Stacks;
        vines.Advance(player, now);
        vines.Stacks = (int)Math.Min(PlayerGraspingVineLimit, (long)vines.Stacks + amount);
        if (vines.Stacks != previous) PublishPlayerGraspingVinesLocked(player, vines);
    }

    static void StepPlayerGraspingVinesLocked(Player player, PlayerGraspingVines vines)
    {
        if (!vines.Current(player))
        {
            PlayerVines.Remove(player);
            if (ReferenceEquals(vines.Area, player.Area))
            {
                player.Area.Buffs.Clear(player.Id, PlayerGraspingVinesBuffRow, player.Id);
                RecomputePoolsAndSpeed(player);
            }
            return;
        }
        int previous = vines.Stacks;
        vines.Advance(player, AreaTime(player));
        if (vines.Stacks == 0) PlayerVines.Remove(player);
        if (vines.Stacks != previous) PublishPlayerGraspingVinesLocked(player, vines);
    }

    static void PublishPlayerGraspingVinesLocked(Player player, PlayerGraspingVines vines)
    {
        if (vines.Stacks == 0) player.Area.Buffs.Clear(player.Id, PlayerGraspingVinesBuffRow, player.Id);
        else
        {
            var stats = new Dictionary<uint, int>
            {
                [Stat.GraspingVinesMovementSpeedPlusPctFinal] = -vines.Stacks * PlayerGraspingVineSlowPct,
            };
            player.Area.Buffs.Set(player.Id, BuffRows.Spec(PlayerGraspingVinesBuffRow, player.Id, stats)
                with { Stacks = (ushort)vines.Stacks });
        }
        RecomputePoolsAndSpeed(player);
    }
}

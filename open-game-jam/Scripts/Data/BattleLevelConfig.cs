using System.Collections.Generic;
using Godot;

/// <summary>Editable battle design. This resource does not spawn enemies.</summary>
[GlobalClass]
public partial class BattleLevelConfig : Resource
{
    [Export] public string LevelId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public int RulesVersion { get; set; }
    [Export(PropertyHint.Range, "1,7,1")]
    public int ChapterNumber { get; set; } = 1;
    [Export(PropertyHint.Range, "1,8,1")]
    public int MaxConcurrentRoutes { get; set; } = 4;
    [Export] public Godot.Collections.Array<AttackRouteConfig> Routes { get; set; } = new();
    [Export] public Godot.Collections.Array<BattleWaveConfig> Waves { get; set; } = new();
    [Export] public int StartingArmyPay { get; set; }
    [Export] public int GateMaxHealth { get; set; }
    [Export] public int MainWallHighSlots { get; set; }
    [Export] public int EastWaterHighSlots { get; set; }
    [Export] public int WestWaterHighSlots { get; set; }
    [Export] public int GroundSlots { get; set; }
    [Export] public int HeartTowerSlots { get; set; }
    [Export] public float BreachCorridorSeconds { get; set; } = 6f;
    [Export] public int BridgeMaxHealth { get; set; }
    [Export] public float BridgeCrossingSeconds { get; set; }
    [Export] public bool BridgeStartsBuilt { get; set; }
    [Export] public bool BridgeOnlyCannonDamage { get; set; }
    [Export] public bool BridgeCollapseKillsCrossers { get; set; }
    [Export] public bool RemoveRamsOnGateBreak { get; set; }

    public int TotalEnemyCount
    {
        get
        {
            int count = 0;
            foreach (BattleWaveConfig wave in Waves)
                count += wave?.EnemyCount ?? 0;
            return count;
        }
    }

    public bool Validate(out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(LevelId) || Waves.Count == 0 || MaxConcurrentRoutes < 1 ||
            ChapterNumber < 1 || ChapterNumber > 7)
        {
            error = "Level identity, chapter 1-7, waves and a positive route limit are required.";
            return false;
        }

        if (RulesVersion >= 56 &&
            (StartingArmyPay < 0 || GateMaxHealth <= 0 ||
             MainWallHighSlots < 0 || EastWaterHighSlots < 0 || WestWaterHighSlots < 0 ||
             GroundSlots < 0 || HeartTowerSlots < 0 || BreachCorridorSeconds <= 0f ||
             BridgeMaxHealth < 0 || BridgeCrossingSeconds < 0f ||
             BridgeMaxHealth > 0 && BridgeCrossingSeconds <= 0f))
        {
            error = "V5.6 needs nonnegative economy/slots and positive gate/corridor/bridge timing.";
            return false;
        }

        var routeIds = new HashSet<string>();
        foreach (AttackRouteConfig route in Routes)
        {
            if (route == null || string.IsNullOrWhiteSpace(route.RouteId) ||
                route.MovementSpeedMultiplier <= 0f ||
                !routeIds.Add(route.RouteId))
            {
                error = "Every route needs a unique RouteId and positive movement speed scale.";
                return false;
            }
        }

        for (int waveIndex = 0; waveIndex < Waves.Count; waveIndex++)
        {
            BattleWaveConfig wave = Waves[waveIndex];
            if (wave == null || wave.Groups.Count == 0 || wave.RestAfterSeconds < 0f ||
                wave.ArmyPayOnClear < 0 ||
                waveIndex == Waves.Count - 1 && wave.ArmyPayOnClear != 0)
            {
                error = $"Wave {waveIndex + 1} needs groups; only nonfinal waves may grant nonnegative army pay.";
                return false;
            }

            var activeRoutes = new HashSet<string>();
            bool hasMainDirection = false;
            foreach (WaveEnemyGroupConfig group in wave.Groups)
            {
                if (group?.EnemyType == null || string.IsNullOrWhiteSpace(group.EnemyType.EnemyId) ||
                    RulesVersion >= 56 && !group.EnemyType.HasCompleteV56Data() ||
                    group.Route == null || !routeIds.Contains(group.Route.RouteId) ||
                    group.Count < 1 || group.StartDelaySeconds < 0f || group.SpawnIntervalSeconds <= 0f ||
                    group.EnemyType.RequiresWaterRoute && group.Route.Kind != AttackRouteKind.WaterGate ||
                    group.RequiresBuiltBridge && group.Route.Kind != AttackRouteKind.WaterGate ||
                    RulesVersion >= 56 && group.Route.Kind == AttackRouteKind.BridgeCrossing && BridgeMaxHealth <= 0)
                {
                    error = $"Wave {waveIndex + 1} has an invalid enemy group or route.";
                    return false;
                }
                activeRoutes.Add(group.Route.RouteId);
                hasMainDirection |= !group.IsFeint && group.Route.Direction == wave.MainDirection;
            }
            if (activeRoutes.Count > MaxConcurrentRoutes || !hasMainDirection)
            {
                error = $"Wave {waveIndex + 1} exceeds the route limit or lacks its main direction.";
                return false;
            }
        }
        return true;
    }
}

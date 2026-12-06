using Godot;

/// <summary>One enemy type entering through one route in a wave.</summary>
[GlobalClass]
public partial class WaveEnemyGroupConfig : Resource
{
    [Export] public EnemyTypeConfig EnemyType { get; set; }
    [Export] public AttackRouteConfig Route { get; set; }
    [Export(PropertyHint.Range, "1,200,1")]
    public int Count { get; set; } = 1;
    [Export] public float StartDelaySeconds { get; set; }
    [Export] public float SpawnIntervalSeconds { get; set; } = 1f;
    // V5.6 specifies group counts, but not precise spawn timing on the current map.
    [Export] public bool SpawnTimingConfirmed { get; set; }
    [Export] public bool IsFeint { get; set; }
    [Export] public bool RequiresBuiltBridge { get; set; }
    [Export] public bool RetreatIfBridgeBuilderDies { get; set; }
}

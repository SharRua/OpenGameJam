using Godot;

/// <summary>A wave's enemy groups, main direction, and rest time before the next wave.</summary>
[GlobalClass]
public partial class BattleWaveConfig : Resource
{
    [Export] public string DisplayName { get; set; } = "";
    [Export] public AttackDirection MainDirection { get; set; }
    [Export] public Godot.Collections.Array<WaveEnemyGroupConfig> Groups { get; set; } = new();
    [Export] public float RestAfterSeconds { get; set; } = 25f;
    [Export] public bool AllowEarlyCall { get; set; } = true;
    [Export] public int ArmyPayOnClear { get; set; }

    public int EnemyCount
    {
        get
        {
            int count = 0;
            foreach (WaveEnemyGroupConfig group in Groups)
                count += group?.Count ?? 0;
            return count;
        }
    }
}

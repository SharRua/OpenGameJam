using Godot;

/// <summary>Enemy identity, design table key, stats and scene used by wave data.</summary>
[GlobalClass]
public partial class EnemyTypeConfig : Resource
{
    [Export] public string EnemyId { get; set; } = "";
    [Export] public string TableKey { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public PackedScene EnemyScene { get; set; }
    [Export] public EnemyData Stats { get; set; }
    [Export] public bool RequiresWaterRoute { get; set; }

    public bool HasCompleteV56Data() =>
        !string.IsNullOrWhiteSpace(EnemyId) &&
        !string.IsNullOrWhiteSpace(TableKey) &&
        EnemyScene != null && Stats != null &&
        Stats.MaxHealth > 0 && Stats.MoveSpeed > 0f &&
        (Stats.AttackDamage == 0f
            ? Stats.AttackInterval == 0f && Stats.AttackRange == 0f && !Stats.IsRanged
            : Stats.AttackDamage > 0f && Stats.AttackInterval > 0f && Stats.AttackRange > 0f) &&
        Stats.Armor >= 0 && Stats.GateDamage >= 0 &&
        Stats.GunDamageMultiplier > 0f &&
        (Stats.GateDamage == 0
            ? Stats.GateAttackInterval == 0f
            : Stats.GateAttackInterval > 0f);
}

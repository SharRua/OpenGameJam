using Godot;

[GlobalClass]
public partial class EnemyData : Resource
{
    [Export] public string EnemyName { get; set; }
    [Export] public int MaxHealth { get; set; } = 100;
    [Export] public float MoveSpeed { get; set; } = 100f;
    [Export] public float AttackDamage { get; set; } = 10f;
    [Export] public float AttackInterval { get; set; } = 1f;
    [Export] public float AttackRange { get; set; } = 150f;
    [Export] public bool IsRanged { get; set; }
    [Export] public int Armor { get; set; }
    [Export] public int GateDamage { get; set; }
    [Export] public float GateAttackInterval { get; set; } = 1f;
    [Export] public bool CanWade { get; set; }
    [Export] public bool BuildsBridge { get; set; }
    [Export] public bool IgnoresUnits { get; set; }
    [Export] public bool IsIronArmored { get; set; }
    [Export(PropertyHint.Range, "0.1,10,0.1")]
    public float GunDamageMultiplier { get; set; } = 1f;
}

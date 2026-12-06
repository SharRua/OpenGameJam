using Godot;

[GlobalClass]
public partial class TowerData : BuildingData
{
    [Export] public int MilitaryPay { get; set; } = 20;
    [Export] public float Damage { get; set; } = 10f;
    [Export] public float AttackInterval { get; set; } = 1f;
    [Export] public float AttackRangeRadius { get; set; } = 150f;
    [Export] public float AttackAreaRadius { get; set; } = 50f;
    [Export] public float AttackRangeDesignUnits { get; set; }
    [Export] public float SplashRadiusDesignUnits { get; set; }
    [Export] public bool AutoTargetInRange { get; set; }
    [Export] public int Armor { get; set; }
    [Export] public CombatDamageType DamageType { get; set; }
}

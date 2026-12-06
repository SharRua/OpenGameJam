using Godot;

/// <summary>Base combat values shared by units the player can command.</summary>
[GlobalClass]
public partial class Military : Resource
{
    [Export] public float AttackInterval { get; set; } = 1f;
    [Export] public float AttackDamage { get; set; } = 10f;
    [Export] public float AttackRange { get; set; } = 150f;
    [Export] public float AttackRangeDesignUnits { get; set; }
    public float AttackRangeWorldPixels => AttackRangeDesignUnits > 0f
        ? AttackRangeDesignUnits * CombatDamage.DesignUnitWorldPixels
        : AttackRange;
    [Export] public float SplashRadiusDesignUnits { get; set; }
    [Export] public int Armor { get; set; }
    [Export] public float IncomingRangedDamageMultiplier { get; set; } = 1f;
    [Export] public float SlowAuraFraction { get; set; }
    [Export] public float SlowAuraRadiusDesignUnits { get; set; }
    [Export] public float OnHitSlowFraction { get; set; }
    [Export] public float OnHitSlowSeconds { get; set; }
    [Export] public float MoveSpeed { get; set; } = 160f;
    [Export] public float MoveRange { get; set; } = 450f;
    [Export] public int MaxHealth { get; set; } = 100;
    [Export] public int MilitaryPay { get; set; } = 10;
}

using Godot;

/// <summary>Shield effects are configuration only until combat rules are added.</summary>
[GlobalClass]
public partial class ShieldInfantryData : Military
{
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float RangedBlockChance { get; set; } = 0.35f;
    [Export] public float FirearmDamageMultiplier { get; set; } = 1.5f;
}

using Godot;

/// <summary>Armor penetration is configuration only until combat rules are added.</summary>
[GlobalClass]
public partial class BirdGunData : TowerData
{
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float ArmorPenetration { get; set; } = 0.6f;
}

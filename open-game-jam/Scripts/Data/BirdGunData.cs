using Godot;

/// <summary>Bird gun armor penetration against non-iron targets.</summary>
[GlobalClass]
public partial class BirdGunData : TowerData
{
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float ArmorPenetration { get; set; } = 0.8f;
}

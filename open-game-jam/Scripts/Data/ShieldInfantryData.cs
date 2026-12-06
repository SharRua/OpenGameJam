using Godot;

/// <summary>Shield soldier's chance to block an incoming attack.</summary>
[GlobalClass]
public partial class ShieldInfantryData : Military
{
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float BlockChance { get; set; } = 0.5f;
}

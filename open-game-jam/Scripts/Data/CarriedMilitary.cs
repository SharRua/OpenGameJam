using Godot;

/// <summary>One unit type brought into a battle; remaining count is tracked by the HUD.</summary>
[GlobalClass]
public partial class CarriedMilitary : Resource
{
    [Export] public string DisplayName { get; set; } = "";
    [Export] public Texture2D Icon { get; set; }
    [Export] public PackedScene UnitScene { get; set; }
    [Export] public int Quantity { get; set; } = 1;
}

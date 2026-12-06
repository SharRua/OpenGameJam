using Godot;

public enum DeploymentKind
{
    Military,
    Tower
}

/// <summary>One unit type available in the battle deployment bar.</summary>
[GlobalClass]
public partial class CarriedMilitary : Resource
{
    [Export] public string DisplayName { get; set; } = "";
    [Export] public Texture2D Icon { get; set; }
    [Export] public PackedScene UnitScene { get; set; }
    [Export] public DeploymentKind Kind { get; set; } = DeploymentKind.Military;
    [Export] public bool AllowGroundTower { get; set; }
}

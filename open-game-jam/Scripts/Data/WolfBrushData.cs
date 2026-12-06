using Godot;

/// <summary>Maximum enemies this soldier can hold in its melee lane.</summary>
[GlobalClass]
public partial class WolfBrushData : Military
{
    [Export] public int BlockCapacity { get; set; } = 2;
}

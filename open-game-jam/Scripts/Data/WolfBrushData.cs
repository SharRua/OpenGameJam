using Godot;

/// <summary>Enemy blocking is configuration only until combat rules are added.</summary>
[GlobalClass]
public partial class WolfBrushData : Military
{
    [Export] public int BlockCapacity { get; set; } = 2;
}

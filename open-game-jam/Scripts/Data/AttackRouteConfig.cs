using Godot;

public enum AttackDirection
{
    North,
    East,
    South,
    West
}

public enum AttackRouteKind
{
    LandGate,
    WaterGate,
    WallBreach,
    BridgeCrossing
}

/// <summary>A named approach with optional authored map coordinates.</summary>
[GlobalClass]
public partial class AttackRouteConfig : Resource
{
    [Export] public string RouteId { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public AttackDirection Direction { get; set; }
    [Export] public AttackRouteKind Kind { get; set; }
    // False means the route name is designed, but map coordinates are still pending.
    [Export] public bool HasAuthoredPath { get; set; }
    // Map-specific travel pacing; unit MoveSpeed stays equal to the design table.
    [Export] public float MovementSpeedMultiplier { get; set; } = 1f;
    [Export] public Vector2 SpawnWorldPosition { get; set; }
    [Export] public Godot.Collections.Array<Vector2> WorldWaypoints { get; set; } = new();
}

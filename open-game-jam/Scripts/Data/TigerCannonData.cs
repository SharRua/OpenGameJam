using Godot;

/// <summary>Bridge damage and ammunition for the Tiger Cannon.</summary>
[GlobalClass]
public partial class TigerCannonData : TowerData
{
    [Export] public float BridgeShipDamageMultiplier { get; set; } = 3f;
    [Export] public int ShotsPerBattle { get; set; } = 3;
}

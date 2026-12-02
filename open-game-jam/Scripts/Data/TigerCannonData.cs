using Godot;

/// <summary>Special target and ammunition values are configuration only.</summary>
[GlobalClass]
public partial class TigerCannonData : TowerData
{
    [Export] public float BridgeShipDamageMultiplier { get; set; } = 3f;
    [Export] public int ShotsPerBattle { get; set; } = 3;
}

using Godot;

// Starting army pay is configuration; current balances live on Headquarters.
[GlobalClass]
public partial class HeadquartersData : BuildingData
{
    [Export] public int StartingArmyPay { get; set; } = 100;
}

using System.Collections.Generic;
using Godot;

public partial class BuildManager : Node
{
    [Export] public BuildGrid Grid { get; set; }
    [Export] public Node2D BuildingsRoot { get; set; }
    [Export] public Headquarters Headquarters { get; set; }
    [Export] public YongchangFortressMap FortressMap { get; set; }

    private static readonly Vector2I ArcherFootprint = new(1, 1);
    private readonly Dictionary<Vector2I, Tower> _towersByCell = new();
    private readonly Dictionary<Tower, Vector2I> _cellsByTower = new();
    private Tower _editingTower;

    public override void _Ready()
    {
        Grid ??= GetNodeOrNull<BuildGrid>("../BuildGrid");
        BuildingsRoot ??= GetNodeOrNull<Node2D>("../Buildings");
        Headquarters ??= GetNodeOrNull<Headquarters>("../Buildings/Headquarters");
        FortressMap ??= GetNodeOrNull<YongchangFortressMap>("../YongchangFortressMap");
        if (Grid == null || BuildingsRoot == null || Headquarters == null ||
            FortressMap == null)
            GD.PushError("BuildManager needs BuildGrid, Buildings, Headquarters, and YongchangFortressMap.");
    }

    public override void _Process(double delta)
    {
        if (GodotObject.IsInstanceValid(_editingTower))
            _editingTower.PreviewAttackArea(ToWorld(GetViewport().GetMousePosition()));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GetNodeOrNull<BattleDeploymentHud>("../BattleDeploymentHud")?.IsRepositioning == true)
            return;
        if (MobileTouchInput.ShouldIgnoreWorldClick &&
            @event is InputEventMouseButton { ButtonIndex: MouseButton.Left })
            return;
        if (GetNodeOrNull<BattleCommandHud>("../BattleCommandHud")?.IsTargeting == true)
            return;
        if (@event is InputEventMouseMotion motion && _editingTower != null)
        {
            _editingTower.PreviewAttackArea(ToWorld(motion.Position));
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is not InputEventMouseButton button)
            return;

        if (Grid == null || BuildingsRoot == null || Headquarters == null ||
            FortressMap == null)
            return;

        if (_editingTower != null)
        {
            if (button.ButtonIndex == MouseButton.Right)
            {
                _editingTower.CancelAttackAreaSetting();
                GD.Print("Cancelled AttackArea setting.");
                _editingTower = null;
                GetViewport().SetInputAsHandled();
            }
            else if (button.ButtonIndex == MouseButton.Left && !button.Pressed)
            {
                _editingTower.PreviewAttackArea(ToWorld(button.Position));
                _editingTower.ApplyAttackAreaSetting();
                GD.Print($"Saved AttackArea position: {_editingTower.SavedAttackAreaPosition}");
                _editingTower = null;
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (button.ButtonIndex != MouseButton.Left || button.Pressed ||
            GetNodeOrNull<BattleDeploymentHud>("../BattleDeploymentHud")?.SelectedIndex >= 0)
            return;

        Vector2 worldPosition = ToWorld(button.Position);
        Vector2I cell = Grid.WorldToCell(worldPosition);

        if (_towersByCell.TryGetValue(cell, out Tower tower) &&
            GodotObject.IsInstanceValid(tower))
        {
            if (tower.BeginAttackAreaSetting())
            {
                _editingTower = tower;
                tower.PreviewAttackArea(worldPosition);
                GD.Print($"Setting AttackArea for tower in cell {cell}");
            }
            GetViewport().SetInputAsHandled();
            return;
        }
    }

    public void CancelAttackAreaEditing()
    {
        if (GodotObject.IsInstanceValid(_editingTower))
            _editingTower.CancelAttackAreaSetting();
        _editingTower = null;
    }

    public void ClearDeployedTowers()
    {
        CancelAttackAreaEditing();
        foreach (Tower tower in new List<Tower>(_towersByCell.Values))
            if (GodotObject.IsInstanceValid(tower))
                tower.Free();
    }

    public Tower FindTowerAt(Vector2 worldPosition)
    {
        Vector2I cell = Grid.WorldToCell(worldPosition);
        return _towersByCell.TryGetValue(cell, out Tower tower) &&
            GodotObject.IsInstanceValid(tower) ? tower : null;
    }

    public bool TryRelocateTower(Tower tower, Vector2 worldPosition)
    {
        if (GetNodeOrNull<SouthGateAssault>("../SouthGateAssault")?.IsDeploymentOpen != true ||
            !GodotObject.IsInstanceValid(tower) ||
            !_cellsByTower.TryGetValue(tower, out Vector2I oldCell) ||
            !FortressMap.IsTowerPositionAvailable(worldPosition, tower,
                tower.TowerStats is TigerCannonData))
            return false;
        Vector2I newCell = Grid.WorldToCell(worldPosition);
        if (newCell == oldCell || !Grid.TryOccupy(newCell, ArcherFootprint))
            return false;
        Grid.Release(oldCell, ArcherFootprint);
        _towersByCell.Remove(oldCell);
        _towersByCell[newCell] = tower;
        _cellsByTower[tower] = newCell;
        tower.GlobalPosition = Grid.CellToWorldCenter(newCell);
        return true;
    }

    private Vector2 ToWorld(Vector2 viewportPosition) =>
        GetViewport().GetCanvasTransform().AffineInverse() * viewportPosition;

    public bool CanUseTowerSlot(Vector2 worldPosition, Tower moving = null)
    {
        BattleLevelConfig config = GetNodeOrNull<BattleLevelDefinition>("../BattleLevel")?.Config;
        if (config?.ChapterNumber != 5)
            return true;
        TowerPlacementLane lane = FortressMap.GetTowerPlacementLane(worldPosition);
        int limit = lane switch
        {
            TowerPlacementLane.Main => config.MainWallHighSlots,
            TowerPlacementLane.East => config.EastWaterHighSlots,
            TowerPlacementLane.Heart => config.HeartTowerSlots,
            TowerPlacementLane.Ground => config.GroundSlots,
            _ => 0
        };
        if (limit <= 0)
            return false;
        int used = 0;
        foreach (Tower tower in _cellsByTower.Keys)
            if (tower != moving && GodotObject.IsInstanceValid(tower) &&
                FortressMap.GetTowerPlacementLane(tower.GlobalPosition) == lane)
                used++;
        return used < limit;
    }

    public bool TryBuildTower(PackedScene towerScene, Vector2I cell)
    {
        if (GetNodeOrNull<SouthGateAssault>("../SouthGateAssault")?.IsDeploymentOpen != true)
            return false;
        if (Grid == null || BuildingsRoot == null ||
            !GodotObject.IsInstanceValid(Headquarters) || FortressMap == null ||
            towerScene == null)
            return false;

        Vector2 targetPosition = Grid.CellToWorldCenter(cell);
        if (!Grid.CanPlace(cell, ArcherFootprint))
        {
            GD.Print($"Cannot build tower in cell {cell}: outside grid or occupied.");
            return false;
        }

        Node instance = towerScene.Instantiate();
        if (instance is not Tower tower)
        {
            instance?.Free();
            GD.PushError("The selected tower scene must have a Tower root node.");
            return false;
        }

        if (tower.TowerStats is not TowerData stats || stats.MilitaryPay < 0)
        {
            tower.Free();
            GD.PushError("The selected tower needs TowerData with nonnegative MilitaryPay.");
            return false;
        }

        if (!FortressMap.CanDeployTower(targetPosition, stats is TigerCannonData) ||
            !CanUseTowerSlot(targetPosition))
        {
            tower.Free();
            GD.Print($"Cannot build tower in cell {cell}: this unit cannot use that position.");
            return false;
        }

        if (!Grid.TryOccupy(cell, ArcherFootprint))
        {
            tower.Free();
            return false;
        }

        if (!Headquarters.TrySpendArmyPay(stats.MilitaryPay))
        {
            Grid.Release(cell, ArcherFootprint);
            tower.Free();
            GD.Print($"Cannot build {stats.DisplayName}: need {stats.MilitaryPay} army pay; have {Headquarters.ArmyPay} army pay.");
            return false;
        }

        BuildingsRoot.AddChild(tower);
        tower.GlobalPosition = Grid.CellToWorldCenter(cell);
        _towersByCell[cell] = tower;
        _cellsByTower[tower] = cell;

        tower.TreeExited += () =>
        {
            if (_editingTower == tower)
                _editingTower = null;
            if (!_cellsByTower.Remove(tower, out Vector2I reserved))
                return;
            _towersByCell.Remove(reserved);
            if (GodotObject.IsInstanceValid(Grid))
                Grid.Release(reserved, ArcherFootprint);
        };

        tower.OnPlaced();
        GD.Print($"Built {stats.DisplayName} in cell {cell} at {tower.GlobalPosition} for {stats.MilitaryPay} army pay.");
        return true;
    }
}

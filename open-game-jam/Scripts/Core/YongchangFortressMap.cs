using System.Collections.Generic;
using Godot;

public enum TowerPlacementLane { None, Main, East, West, Heart, Ground }

/// <summary>Soldier deployment and navigation on the fortress map.</summary>
public partial class YongchangFortressMap : Node2D
{
    [Export] public TileMapLayer MapTiles { get; set; }
    [Export(PropertyHint.Range, "1,6,1")]
    public int MilitaryWallDistanceCells { get; set; } = 2;
    private const float Tile = 256f;
    private const float Step = 64f;
    private static readonly Vector2[] HeartTowerPositions =
    {
        new(-512f, 256f), new(512f, 256f)
    };
    private static readonly Vector2I FirstCell = new(-5, -8);
    private static readonly Vector2I[] Neighbors =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
    };
    private readonly HashSet<Vector2I> _occupiedSoldierCells = new();
    private readonly HashSet<Vector2I> _wallCells = new();
    private readonly HashSet<Vector2I> _openedGateCells = new();
    private readonly Dictionary<MilitaryUnit, Vector2I> _soldierCells = new();
    private Rect2I _navigationGridRect;
    private CollisionShape2D _headquartersObstacle;
    private BuildGrid _buildGrid;
    private bool _showDeploymentSlots;
    private DeploymentKind _previewKind;
    private bool _previewAllowGroundTower;

    public override void _Ready()
    {
        MapTiles ??= GetNodeOrNull<TileMapLayer>("MapTiles");
        if (MapTiles != null)
        {
            Rect2I used = MapTiles.GetUsedRect();
            _navigationGridRect = new Rect2I(
                (used.Position - FirstCell) * 4, used.Size * 4);
            foreach (Vector2I cell in MapTiles.GetUsedCells())
            {
                TileData tile = MapTiles.GetCellTileData(cell);
                if (tile != null && tile.GetCustomData("IsWallPlatform").AsBool())
                    _wallCells.Add(cell);
            }
        }
        _headquartersObstacle = GetNodeOrNull<CollisionShape2D>(
            "../Buildings/Headquarters/LiveObstacle/CollisionShape2D");
        _buildGrid = GetNodeOrNull<BuildGrid>("../BuildGrid");
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged += OnGameStateChanged;
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnGameStateChanged;
    }

    private void OnGameStateChanged(GameState previousState, GameState currentState) =>
        QueueRedraw();

    public Vector2I WorldToCell(Vector2 worldPosition) =>
        MapTiles.LocalToMap(MapTiles.ToLocal(worldPosition));

    public Vector2 CellToWorldCenter(Vector2I cell) =>
        MapTiles.ToGlobal(MapTiles.MapToLocal(cell));

    private Vector2 WorldToAtlas(Vector2 worldPosition) =>
        MapTiles.ToLocal(worldPosition) - (MapTiles.MapToLocal(FirstCell) - Vector2.One * Tile / 2f);

    private Vector2 AtlasToWorld(Vector2 atlasPosition) =>
        MapTiles.ToGlobal(MapTiles.MapToLocal(FirstCell) - Vector2.One * Tile / 2f + atlasPosition);

    public bool CanDeployTower(Vector2 worldPosition, bool allowGround = false)
    {
        if (MapTiles == null)
            return false;
        BattleLevelConfig config = GetNodeOrNull<BattleLevelDefinition>("../BattleLevel")?.Config;
        if (config?.ChapterNumber == 5)
            return GetTowerPlacementLane(worldPosition) switch
            {
                TowerPlacementLane.Main => config.MainWallHighSlots > 0,
                TowerPlacementLane.East => config.EastWaterHighSlots > 0,
                TowerPlacementLane.Heart => config.HeartTowerSlots > 0,
                TowerPlacementLane.Ground => allowGround &&
                    IsSoldierPositionAvailable(worldPosition),
                _ => false
            };
        Vector2I cell = WorldToCell(worldPosition);
        TileData tile = MapTiles.GetCellTileData(cell);
        return _wallCells.Contains(cell) && tile != null &&
               tile.GetCustomData("CanDeploySoldier").AsBool();
    }

    public TowerPlacementLane GetTowerPlacementLane(Vector2 worldPosition)
    {
        if (MapTiles == null)
            return TowerPlacementLane.None;
        Vector2I cell = WorldToCell(worldPosition);
        foreach (Vector2 heart in HeartTowerPositions)
            if (cell == WorldToCell(heart))
                return TowerPlacementLane.Heart;
        TileData tile = MapTiles.GetCellTileData(cell);
        if (_wallCells.Contains(cell) && tile != null &&
            tile.GetCustomData("CanDeploySoldier").AsBool())
        {
            if (worldPosition.Y >= 750f && Mathf.Abs(worldPosition.X) < 1500f)
                return TowerPlacementLane.Main;
            if (worldPosition.X >= 1500f && Mathf.Abs(worldPosition.Y) < 800f)
                return TowerPlacementLane.East;
            if (worldPosition.X <= -1500f && Mathf.Abs(worldPosition.Y) < 800f)
                return TowerPlacementLane.West;
            return TowerPlacementLane.None;
        }
        if (CanDeploySoldier(worldPosition))
            return TowerPlacementLane.Ground;
        return TowerPlacementLane.None;
    }

    public bool CanDeploySoldier(Vector2 worldPosition)
    {
        if (MapTiles == null || !CanDeploySoldier(WorldToCell(worldPosition)))
            return false;
        return IsWorldWalkable(worldPosition) &&
               !FortressObstacles.BlocksAt(MapTiles, worldPosition, includeWalls: true);
    }

    public bool CanDeploySoldier(Vector2I cell)
    {
        if (MapTiles == null || MapTiles.GetCellSourceId(cell) != 0 ||
            _wallCells.Contains(cell) || !IsNearWall(cell))
            return false;
        TileData tile = MapTiles.GetCellTileData(cell);
        Vector2 center = CellToWorldCenter(cell);
        return tile != null && !tile.GetCustomData("IsWallPlatform").AsBool() &&
               IsWorldWalkable(center) &&
               !FortressObstacles.BlocksAt(MapTiles, center, includeWalls: true);
    }

    private bool IsNearWall(Vector2I cell)
    {
        for (int y = -MilitaryWallDistanceCells; y <= MilitaryWallDistanceCells; y++)
        for (int x = -MilitaryWallDistanceCells; x <= MilitaryWallDistanceCells; x++)
        {
            if (_wallCells.Contains(cell + new Vector2I(x, y)))
                return true;
        }
        return false;
    }

    public bool IsSoldierCellAvailable(Vector2I cell) =>
        CanDeploySoldier(cell) && !_occupiedSoldierCells.Contains(cell) &&
        (_buildGrid == null || !_buildGrid.IsOccupied(
            _buildGrid.WorldToCell(CellToWorldCenter(cell))));

    public bool IsSoldierPositionAvailable(Vector2 worldPosition) =>
        IsSoldierCellAvailable(WorldToCell(worldPosition));

    public bool IsTowerPositionAvailable(Vector2 worldPosition, Tower moving = null,
        bool allowGround = false) =>
        _buildGrid != null && CanDeployTower(worldPosition, allowGround) &&
        _buildGrid.CanPlace(_buildGrid.WorldToCell(worldPosition), Vector2I.One) &&
        GetNodeOrNull<BuildManager>("../BuildManager")?.CanUseTowerSlot(worldPosition, moving) == true;

    /// <summary>Soldiers can use gate openings and bridges, but cannot cross walls or other obstacles.</summary>
    public bool IsWorldWalkable(Vector2 worldPosition)
    {
        if (MapTiles == null)
            return false;
        Vector2I cell = WorldToCell(worldPosition);
        if (MapTiles.GetCellSourceId(cell) != 0 ||
            !_openedGateCells.Contains(cell) &&
            FortressObstacles.BlocksAt(MapTiles, worldPosition, includeWalls: true))
            return false;
        if (_headquartersObstacle?.Shape is RectangleShape2D rectangle)
        {
            Vector2 local = _headquartersObstacle.ToLocal(worldPosition);
            Vector2 half = rectangle.Size / 2f;
            if (Mathf.Abs(local.X) <= half.X && Mathf.Abs(local.Y) <= half.Y)
                return false;
        }
        return true;
    }

    public void SetGateOpen(Vector2 worldPosition, bool open)
    {
        if (MapTiles == null)
            return;
        Vector2I cell = WorldToCell(worldPosition);
        if (open)
            _openedGateCells.Add(cell);
        else
            _openedGateCells.Remove(cell);
        GetNodeOrNull<FortressObstacles>("MapTiles/LiveObstacles")?.SetGateCellOpen(cell, open);
    }

    public void SetDeploymentPreview(bool visible,
        DeploymentKind kind = DeploymentKind.Military, bool allowGroundTower = false)
    {
        _showDeploymentSlots = visible;
        _previewKind = kind;
        _previewAllowGroundTower = allowGroundTower;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (GameManager.Instance?.CurrentState == GameState.FightLayer &&
            GetNodeOrNull<BattleLevelDefinition>("../BattleLevel")?.Config?.ChapterNumber == 5)
            foreach (Vector2 worldPosition in HeartTowerPositions)
            {
                Vector2 center = ToLocal(worldPosition);
                DrawCircle(center, 78f, new Color(0.64f, 0.50f, 0.27f, 0.26f));
                DrawArc(center, 78f, 0f, Mathf.Tau, 48,
                    new Color(0.95f, 0.80f, 0.47f, 0.8f), 5f, true);
            }
        if (!_showDeploymentSlots || MapTiles?.TileSet == null)
            return;
        foreach (Vector2I cell in MapTiles.GetUsedCells())
        {
            Vector2 worldCenter = CellToWorldCenter(cell);
            if (_previewKind == DeploymentKind.Tower
                ? !IsTowerPositionAvailable(worldCenter,
                    allowGround: _previewAllowGroundTower)
                : !IsSoldierCellAvailable(cell))
                continue;
            Vector2 center = ToLocal(worldCenter);
            Rect2 rect = new(center - Vector2.One * 42f, Vector2.One * 84f);
            DrawRect(rect, new Color(0.18f, 0.85f, 0.52f, 0.2f), true);
            DrawRect(rect, new Color(0.26f, 1f, 0.57f, 0.8f), false, 5f);
        }
    }

    public MilitaryUnit TryDeploySoldier(PackedScene soldierScene, Vector2 worldPosition)
    {
        if (GetNodeOrNull<SouthGateAssault>("../SouthGateAssault")?.IsDeploymentOpen != true)
            return null;
        if (soldierScene == null || MapTiles == null)
            return null;
        Vector2I cell = WorldToCell(worldPosition);
        if (!IsSoldierPositionAvailable(worldPosition))
            return null;
        Node instance = soldierScene.Instantiate();
        if (instance is not MilitaryUnit soldier)
        {
            instance?.Free();
            GD.PushError("Soldier scene must have a MilitaryUnit root.");
            return null;
        }
        Headquarters headquarters = GetNodeOrNull<Headquarters>("../Buildings/Headquarters");
        if (soldier.Stats == null || soldier.Stats.MilitaryPay < 0 ||
            headquarters == null || !headquarters.TrySpendArmyPay(soldier.Stats.MilitaryPay))
        {
            soldier.Free();
            return null;
        }
        Node2D soldiersRoot = GetNodeOrNull<Node2D>("Soldiers") ?? this;
        soldiersRoot.AddChild(soldier);
        soldier.GlobalPosition = CellToWorldCenter(cell);
        soldier.GlobalRotation = 0f;
        soldier.FortressMap = this;
        _soldierCells.Add(soldier, cell);
        _occupiedSoldierCells.Add(cell);
        soldier.TreeExited += () =>
        {
            if (_soldierCells.Remove(soldier, out Vector2I reserved))
                _occupiedSoldierCells.Remove(reserved);
            if (IsInsideTree())
                QueueRedraw();
        };
        QueueRedraw();
        return soldier;
    }

    public void ClearDeployedSoldiers()
    {
        Node soldiersRoot = GetNodeOrNull("Soldiers");
        if (soldiersRoot == null)
            return;
        foreach (Node child in soldiersRoot.GetChildren())
            if (child is MilitaryUnit)
                child.Free();
    }

    public bool TryRelocateSoldier(MilitaryUnit soldier, Vector2 worldPosition)
    {
        if (GetNodeOrNull<SouthGateAssault>("../SouthGateAssault")?.IsDeploymentOpen != true ||
            !GodotObject.IsInstanceValid(soldier) ||
            !_soldierCells.TryGetValue(soldier, out Vector2I oldCell) ||
            !IsSoldierPositionAvailable(worldPosition))
            return false;
        Vector2I newCell = WorldToCell(worldPosition);
        if (newCell == oldCell)
            return false;
        _occupiedSoldierCells.Remove(oldCell);
        _occupiedSoldierCells.Add(newCell);
        _soldierCells[soldier] = newCell;
        soldier.TeleportForDeployment(CellToWorldCenter(newCell));
        QueueRedraw();
        return true;
    }

    /// <summary>Finds a route through bridges and reserves the destination cell.</summary>
    public bool TryPlanMove(MilitaryUnit soldier, Vector2 destination, out List<Vector2> path)
    {
        path = new List<Vector2>();
        if (soldier == null || !_soldierCells.TryGetValue(soldier, out Vector2I reserved) ||
            !IsWorldWalkable(destination))
            return false;
        Vector2I targetCell = WorldToCell(destination);
        if (targetCell != reserved && _occupiedSoldierCells.Contains(targetCell))
            return false;
        Vector2I start = GridId(WorldToAtlas(soldier.GlobalPosition));
        Vector2I goal = GridId(WorldToAtlas(destination));
        var queue = new Queue<Vector2I>();
        var previous = new Dictionary<Vector2I, Vector2I>();
        queue.Enqueue(start);
        previous[start] = start;
        while (queue.Count > 0 && !previous.ContainsKey(goal))
        {
            Vector2I current = queue.Dequeue();
            foreach (Vector2I offset in Neighbors)
            {
                Vector2I next = current + offset;
                if (previous.ContainsKey(next) || !IsGridWalkable(next))
                    continue;
                if (offset.X != 0 && offset.Y != 0 &&
                    (!IsGridWalkable(current + new Vector2I(offset.X, 0)) ||
                     !IsGridWalkable(current + new Vector2I(0, offset.Y))))
                    continue;
                previous[next] = current;
                queue.Enqueue(next);
            }
        }
        if (!previous.ContainsKey(goal))
            return false;
        var reverse = new List<Vector2>();
        for (Vector2I at = goal; at != start; at = previous[at])
            reverse.Add(AtlasToWorld((Vector2)at * Step + Vector2.One * Step / 2f));
        reverse.Reverse();
        reverse.Add(destination);
        Vector2 anchor = soldier.GlobalPosition;
        for (int i = 0; i < reverse.Count;)
        {
            int furthest = i;
            while (furthest + 1 < reverse.Count && HasClearPath(anchor, reverse[furthest + 1]))
                furthest++;
            path.Add(reverse[furthest]);
            anchor = reverse[furthest];
            i = furthest + 1;
        }
        float length = 0f;
        anchor = soldier.GlobalPosition;
        foreach (Vector2 point in path)
        {
            length += anchor.DistanceTo(point);
            anchor = point;
        }
        if (length > soldier.Stats.MoveRange + 0.01f)
        {
            path.Clear();
            return false;
        }
        _occupiedSoldierCells.Remove(reserved);
        _occupiedSoldierCells.Add(targetCell);
        _soldierCells[soldier] = targetCell;
        QueueRedraw();
        return true;
    }

    public void StopSoldierMovement(MilitaryUnit soldier)
    {
        if (soldier == null || !_soldierCells.TryGetValue(soldier, out Vector2I reserved))
            return;
        Vector2I actual = WorldToCell(soldier.GlobalPosition);
        _occupiedSoldierCells.Remove(reserved);
        _occupiedSoldierCells.Add(actual);
        _soldierCells[soldier] = actual;
        QueueRedraw();
    }

    private static Vector2I GridId(Vector2 atlas) => new(
        Mathf.FloorToInt(atlas.X / Step), Mathf.FloorToInt(atlas.Y / Step));

    private bool IsGridWalkable(Vector2I id) =>
        _navigationGridRect.HasPoint(id) &&
        IsWorldWalkable(AtlasToWorld((Vector2)id * Step + Vector2.One * Step / 2f));

    public bool HasClearPath(Vector2 from, Vector2 to)
    {
        int samples = Mathf.Max(1, Mathf.CeilToInt(from.DistanceTo(to) / 20f));
        for (int i = 1; i <= samples; i++)
            if (!IsWorldWalkable(from.Lerp(to, i / (float)samples)))
                return false;
        return true;
    }
}

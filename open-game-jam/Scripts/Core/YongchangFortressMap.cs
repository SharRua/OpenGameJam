using System.Collections.Generic;
using Godot;

/// <summary>Soldier deployment and navigation on the fortress map.</summary>
public partial class YongchangFortressMap : Node2D
{
    [Export] public TileMapLayer MapTiles { get; set; }
    private const float Tile = 256f;
    private const float Step = 64f;
    private static readonly Vector2I FirstCell = new(-5, -8);
    private static readonly Vector2I[] Neighbors =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
    };
    private static readonly (float x, float y)[] Houses =
    {
        (665, 920), (1120, 910), (1700, 920), (2140, 920),
        (665, 1430), (1130, 1480), (1690, 1480), (2140, 1430),
        (665, 2870), (1120, 2860), (1700, 2860), (2140, 2870),
        (665, 3390), (1130, 3370), (1690, 3370), (2140, 3390)
    };
    private readonly HashSet<Vector2I> _occupiedSoldierCells = new();
    private readonly Dictionary<MilitaryUnit, Vector2I> _soldierCells = new();
    private Rect2I _navigationGridRect;
    private CollisionShape2D _headquartersObstacle;
    private bool _showDeploymentSlots;

    public override void _Ready()
    {
        MapTiles ??= GetNodeOrNull<TileMapLayer>("MapTiles");
        if (MapTiles != null)
        {
            Rect2I used = MapTiles.GetUsedRect();
            _navigationGridRect = new Rect2I(
                (used.Position - FirstCell) * 4, used.Size * 4);
        }
        _headquartersObstacle = GetNodeOrNull<CollisionShape2D>(
            "../Buildings/Headquarters/LiveObstacle/CollisionShape2D");
    }

    public Vector2I WorldToCell(Vector2 worldPosition) =>
        MapTiles.LocalToMap(MapTiles.ToLocal(worldPosition));

    public Vector2 CellToWorldCenter(Vector2I cell) =>
        MapTiles.ToGlobal(MapTiles.MapToLocal(cell));

    private Vector2 WorldToAtlas(Vector2 worldPosition) =>
        MapTiles.ToLocal(worldPosition) - (MapTiles.MapToLocal(FirstCell) - Vector2.One * Tile / 2f);

    private Vector2 AtlasToWorld(Vector2 atlasPosition) =>
        MapTiles.ToGlobal(MapTiles.MapToLocal(FirstCell) - Vector2.One * Tile / 2f + atlasPosition);

    public bool CanDeploySoldier(Vector2 worldPosition) => CanDeploySoldier(WorldToCell(worldPosition));
    public bool CanDeploySoldier(Vector2I cell) =>
        MapTiles != null && MapTiles.GetCellSourceId(cell) >= 0 &&
        IsWorldWalkable(CellToWorldCenter(cell));

    public bool IsSoldierCellAvailable(Vector2I cell) =>
        CanDeploySoldier(cell) && !_occupiedSoldierCells.Contains(cell);

    /// <summary>Soldiers can stand on walls, but not in water, houses or the headquarters.</summary>
    public bool IsWorldWalkable(Vector2 worldPosition)
    {
        if (MapTiles == null || MapTiles.GetCellSourceId(WorldToCell(worldPosition)) < 0)
            return false;
        Vector2 p = WorldToAtlas(worldPosition);
        float x = p.X;
        float y = p.Y;
        if (x < 0 || x >= 11 * Tile || y < 0 || y >= 17 * Tile)
            return MapTiles.GetCellAtlasCoords(WorldToCell(worldPosition)) == new Vector2I(6, 7);
        // The four approaches to the fortress are the only crossings of the moat.
        if ((y < Tile || y >= 16 * Tile) && (x < 1298 || x > 1518))
            return false;
        if (x < Tile && y >= Tile && y < 16 * Tile && (y < 2066 || y > 2286))
            return false;
        if (x >= 10 * Tile && y >= Tile && y < 16 * Tile && (y < 2106 || y > 2246))
            return false;
        // Three bridges cross each of the two inner canals.
        if (y >= 2 * Tile && y < 15 * Tile &&
            (Mathf.Abs(x - 896f) < 47f || Mathf.Abs(x - 1920f) < 47f) &&
            Mathf.Abs(y - 1152f) > 70f && Mathf.Abs(y - 2176f) > 70f &&
            Mathf.Abs(y - 3200f) > 70f)
            return false;
        foreach ((float hx, float hy) in Houses)
        {
            float halfWidth = hx is 665 or 2140 ? 72.5f : 92.5f;
            if (x >= hx - halfWidth && x <= hx + halfWidth && y >= hy - 60f && y <= hy + 72f)
                return false;
        }
        if (_headquartersObstacle?.Shape is RectangleShape2D rectangle)
        {
            Vector2 local = _headquartersObstacle.ToLocal(worldPosition);
            Vector2 half = rectangle.Size / 2f;
            if (Mathf.Abs(local.X) <= half.X && Mathf.Abs(local.Y) <= half.Y)
                return false;
        }
        return true;
    }

    public void SetDeploymentPreview(bool visible)
    {
        _showDeploymentSlots = visible;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_showDeploymentSlots || MapTiles?.TileSet == null)
            return;
        Vector2 tileSize = MapTiles.TileSet.TileSize;
        foreach (Vector2I cell in MapTiles.GetUsedCells())
        {
            if (!IsSoldierCellAvailable(cell))
                continue;
            Vector2 center = ToLocal(CellToWorldCenter(cell));
            Rect2 rect = new(center - tileSize / 2f, tileSize);
            DrawRect(rect, new Color(0.18f, 0.85f, 0.52f, 0.2f), true);
            DrawRect(rect, new Color(0.26f, 1f, 0.57f, 0.8f), false, 5f);
        }
    }

    public MilitaryUnit TryDeploySoldier(PackedScene soldierScene, Vector2 worldPosition)
    {
        if (soldierScene == null || MapTiles == null)
            return null;
        Vector2I cell = WorldToCell(worldPosition);
        if (!IsSoldierCellAvailable(cell))
            return null;
        Node instance = soldierScene.Instantiate();
        if (instance is not MilitaryUnit soldier)
        {
            instance?.Free();
            GD.PushError("Soldier scene must have a MilitaryUnit root.");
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

    private static Vector2I GridId(Vector2 atlas) => new(
        Mathf.FloorToInt(atlas.X / Step), Mathf.FloorToInt(atlas.Y / Step));

    private bool IsGridWalkable(Vector2I id) =>
        _navigationGridRect.HasPoint(id) &&
        IsWorldWalkable(AtlasToWorld((Vector2)id * Step + Vector2.One * Step / 2f));

    private bool HasClearPath(Vector2 from, Vector2 to)
    {
        int samples = Mathf.Max(1, Mathf.CeilToInt(from.DistanceTo(to) / 20f));
        for (int i = 1; i <= samples; i++)
            if (!IsWorldWalkable(from.Lerp(to, i / (float)samples)))
                return false;
        return true;
    }
}

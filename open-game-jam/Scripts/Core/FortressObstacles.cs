using System.Collections.Generic;
using Godot;

/// <summary>Builds collision from the atlas tile actually painted in each map cell.</summary>
public partial class FortressObstacles : StaticBody2D
{
    private const float Tile = 256f;
    private const float MapWidth = 11f * Tile;
    private const float MapHeight = 17f * Tile;
    private const int FlipH = 4096;
    private const int FlipV = 8192;
    private const int Transpose = 16384;
    private static readonly List<SourceObstacle> Obstacles = CreateSourceObstacles();

    private readonly struct SourceObstacle
    {
        public readonly string Name;
        public readonly Rect2 Rect;
        public readonly bool BlocksMilitary;

        public SourceObstacle(string name, Rect2 rect, bool blocksMilitary)
        {
            Name = name;
            Rect = rect;
            BlocksMilitary = blocksMilitary;
        }
    }

    public override void _Ready()
    {
        CollisionLayer = 1u << 1;
        CollisionMask = 0;
        if (GetParent() is not TileMapLayer map)
        {
            GD.PushError("FortressObstacles must be a child of MapTiles.");
            return;
        }

        foreach (Vector2I cell in map.GetUsedCells())
        {
            if (map.GetCellSourceId(cell) != 0)
                continue;
            Vector2I atlas = map.GetCellAtlasCoords(cell);
            Rect2 sourceTile = new((Vector2)atlas * Tile, Vector2.One * Tile);
            int alternative = map.GetCellAlternativeTile(cell);
            foreach (SourceObstacle obstacle in Obstacles)
            {
                Rect2 piece = sourceTile.Intersection(obstacle.Rect);
                if (!piece.HasArea())
                    continue;

                Vector2 offset = piece.GetCenter() - sourceTile.GetCenter();
                Vector2 size = piece.Size;
                TransformTile(ref offset, ref size, alternative);
                AddChild(new CollisionShape2D
                {
                    Name = $"{obstacle.Name}_{cell.X}_{cell.Y}",
                    Position = map.MapToLocal(cell) + offset,
                    Shape = new RectangleShape2D { Size = size }
                });
            }
        }
    }

    /// <summary>Uses the same source geometry as the physical collision shapes.</summary>
    public static bool BlocksAt(TileMapLayer map, Vector2 worldPosition, bool includeWalls)
    {
        if (map == null)
            return false;
        Vector2I cell = map.LocalToMap(map.ToLocal(worldPosition));
        if (map.GetCellSourceId(cell) != 0)
            return false;

        int alternative = map.GetCellAlternativeTile(cell);
        Vector2 offset = map.ToLocal(worldPosition) - map.MapToLocal(cell);
        if ((alternative & FlipH) != 0)
            offset.X = -offset.X;
        if ((alternative & FlipV) != 0)
            offset.Y = -offset.Y;
        if ((alternative & Transpose) != 0)
            offset = new Vector2(offset.Y, offset.X);
        Vector2 sourcePoint = (Vector2)map.GetCellAtlasCoords(cell) * Tile +
                              Vector2.One * Tile / 2f + offset;
        foreach (SourceObstacle obstacle in Obstacles)
        {
            if ((includeWalls || obstacle.BlocksMilitary) && obstacle.Rect.HasPoint(sourcePoint))
                return true;
        }
        return false;
    }

    public void SetGateCellOpen(Vector2I cell, bool open)
    {
        string suffix = $"_{cell.X}_{cell.Y}";
        foreach (Node child in GetChildren())
            if (child is CollisionShape2D shape && shape.Name.ToString().EndsWith(suffix))
                shape.SetDeferred(CollisionShape2D.PropertyName.Disabled, open);
    }

    private static void TransformTile(ref Vector2 offset, ref Vector2 size, int alternative)
    {
        if ((alternative & Transpose) != 0)
        {
            offset = new Vector2(offset.Y, offset.X);
            size = new Vector2(size.Y, size.X);
        }
        if ((alternative & FlipH) != 0)
            offset.X = -offset.X;
        if ((alternative & FlipV) != 0)
            offset.Y = -offset.Y;
    }

    private static List<SourceObstacle> CreateSourceObstacles()
    {
        var obstacles = new List<SourceObstacle>();
        void Add(string name, float left, float top, float right, float bottom, bool blocksMilitary = true) =>
            obstacles.Add(new SourceObstacle(name,
                new Rect2(left, top, right - left, bottom - top), blocksMilitary));
        void Horizontal(string name, float top, float bottom, float center, float halfGap,
            float left, float right, bool blocksMilitary = true)
        {
            Add(name + "Left", left, top, center - halfGap, bottom, blocksMilitary);
            Add(name + "Right", center + halfGap, top, right, bottom, blocksMilitary);
        }
        void Vertical(string name, float left, float right, float center, float halfGap,
            float top, float bottom, bool blocksMilitary = true)
        {
            Add(name + "Top", left, top, right, center - halfGap, blocksMilitary);
            Add(name + "Bottom", left, center + halfGap, right, bottom, blocksMilitary);
        }

        // Moat and its gate approaches.
        Horizontal("NorthMoat", 0, Tile, 1408, 110, 0, MapWidth);
        Horizontal("SouthMoat", MapHeight - Tile, MapHeight, 1408, 110, 0, MapWidth);
        Vertical("WestMoat", 0, Tile, 2176, 110, Tile, MapHeight - Tile);
        Vertical("EastMoat", MapWidth - Tile, MapWidth, 2176, 70, Tile, MapHeight - Tile);

        // The wall collision leaves gate openings; soldier navigation also checks these shapes.
        Horizontal("NorthWall", Tile, 2 * Tile, 1408, 110, Tile, MapWidth - Tile, false);
        Horizontal("SouthWall", MapHeight - 2 * Tile, MapHeight - Tile,
            1408, 110, Tile, MapWidth - Tile, false);
        Vertical("WestWall", Tile, 2 * Tile, 2176, 110,
            2 * Tile, MapHeight - 2 * Tile, false);
        Vertical("EastWall", MapWidth - 2 * Tile, MapWidth - Tile, 2176, 110,
            2 * Tile, MapHeight - 2 * Tile, false);

        // Canal banks remain open at the three stone bridges.
        foreach (float canalX in new[] { 896f, 1920f })
        {
            float top = 2 * Tile;
            foreach (float bridgeY in new[] { 1152f, 2176f, 3200f })
            {
                Add($"Canal_{canalX}_{top}", canalX - 47, top,
                    canalX + 47, bridgeY - 70);
                top = bridgeY + 70;
            }
            Add($"Canal_{canalX}_{top}", canalX - 47, top,
                canalX + 47, MapHeight - 2 * Tile);
        }

        (float x, float y)[] houses =
        {
            (665, 920), (1120, 910), (1700, 920), (2140, 920),
            (665, 1430), (1130, 1480), (1690, 1480), (2140, 1430),
            (665, 2870), (1120, 2860), (1700, 2860), (2140, 2870),
            (665, 3390), (1130, 3370), (1690, 3370), (2140, 3390)
        };
        for (int i = 0; i < houses.Length; i++)
        {
            (float x, float y) = houses[i];
            float width = x is 665 or 2140 ? 145 : 185;
            Add($"House_{i + 1}", x - width / 2f, y - 60,
                x + width / 2f, y + 72);
        }
        return obstacles;
    }
}

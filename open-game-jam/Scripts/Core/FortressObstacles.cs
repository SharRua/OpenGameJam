using Godot;

/// <summary>Physical blockers aligned to the authored 11x17, 256px fortress atlas.</summary>
public partial class FortressObstacles : StaticBody2D
{
    private const float Tile = 256f;
    private const float MapWidth = 11f * Tile;
    private const float MapHeight = 17f * Tile;
    private static readonly Vector2I FirstCell = new(-5, -8);

    public override void _Ready()
    {
        CollisionLayer = 1u << 1; // World obstacles, separate from the player layer.
        CollisionMask = 0;

        if (GetParent() is not TileMapLayer map)
        {
            GD.PushError("FortressObstacles must be a child of MapTiles.");
            return;
        }

        Vector2 atlasOrigin = map.MapToLocal(FirstCell) - new Vector2(Tile, Tile) / 2f;

        // The moat surrounds the map; four bridge approaches remain open.
        AddSplitHorizontal("NorthMoat", atlasOrigin, 0, Tile, 1408, 110, 0, MapWidth);
        AddSplitHorizontal("SouthMoat", atlasOrigin, MapHeight - Tile, MapHeight, 1408, 110, 0, MapWidth);
        AddSplitVertical("WestMoat", atlasOrigin, 0, Tile, 2176, 110, Tile, MapHeight - Tile);
        AddSplitVertical("EastMoat", atlasOrigin, MapWidth - Tile, MapWidth, 2176, 70, Tile, MapHeight - Tile);

        // The raised wall platform blocks the player, with passages at each gate.
        AddSplitHorizontal("NorthWall", atlasOrigin, Tile, 2 * Tile, 1408, 110, Tile, MapWidth - Tile);
        AddSplitHorizontal("SouthWall", atlasOrigin, MapHeight - 2 * Tile, MapHeight - Tile,
            1408, 110, Tile, MapWidth - Tile);
        AddSplitVertical("WestWall", atlasOrigin, Tile, 2 * Tile, 2176, 110,
            2 * Tile, MapHeight - 2 * Tile);
        AddSplitVertical("EastWall", atlasOrigin, MapWidth - 2 * Tile, MapWidth - Tile,
            2176, 110, 2 * Tile, MapHeight - 2 * Tile);

        // Two inner canals have three stone bridges each.
        foreach (float canalX in new[] { 896f, 1920f })
        {
            float top = 2 * Tile;
            foreach (float bridgeY in new[] { 1152f, 2176f, 3200f })
            {
                AddRect($"Canal_{canalX}_{top}", atlasOrigin,
                    canalX - 47, top, canalX + 47, bridgeY - 70);
                top = bridgeY + 70;
            }
            AddRect($"Canal_{canalX}_{top}", atlasOrigin,
                canalX - 47, top, canalX + 47, MapHeight - 2 * Tile);
        }

        // Houses are painted into the atlas rather than separate scene nodes.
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
            AddRect($"House_{i + 1}", atlasOrigin,
                x - width / 2f, y - 60, x + width / 2f, y + 72);
        }
    }

    private void AddSplitHorizontal(string name, Vector2 origin, float top, float bottom,
        float gapCenter, float gapHalfWidth, float left, float right)
    {
        AddRect(name + "Left", origin, left, top, gapCenter - gapHalfWidth, bottom);
        AddRect(name + "Right", origin, gapCenter + gapHalfWidth, top, right, bottom);
    }

    private void AddSplitVertical(string name, Vector2 origin, float left, float right,
        float gapCenter, float gapHalfWidth, float top, float bottom)
    {
        AddRect(name + "Top", origin, left, top, right, gapCenter - gapHalfWidth);
        AddRect(name + "Bottom", origin, left, gapCenter + gapHalfWidth, right, bottom);
    }

    private void AddRect(string name, Vector2 origin, float left, float top, float right, float bottom)
    {
        var shape = new RectangleShape2D { Size = new Vector2(right - left, bottom - top) };
        AddChild(new CollisionShape2D
        {
            Name = name,
            Position = origin + new Vector2((left + right) / 2f, (top + bottom) / 2f),
            Shape = shape
        });
    }
}

using Godot;

/// <summary>Battle-local makeshift bridge state shared by all enemies on one water route.</summary>
public partial class WaterCrossing : Node2D
{
    public AttackRouteConfig Route { get; set; }
    public int MaxHealth { get; set; }
    public int Health { get; private set; }
    public bool IsBuilt { get; private set; }
    public bool IsDestroyed { get; private set; }
    public bool BuilderLost { get; private set; }

    public void Build()
    {
        if (IsBuilt || IsDestroyed)
            return;
        IsBuilt = true;
        Health = MaxHealth;
        BuilderLost = false;
        QueueRedraw();
    }

    public bool TakeCannonHit(float damage)
    {
        if (Route?.Kind != AttackRouteKind.BridgeCrossing || !IsBuilt ||
            IsDestroyed || MaxHealth <= 0 || damage <= 0f)
            return false;
        Health = Mathf.Max(0, Health - Mathf.CeilToInt(damage));
        if (Health == 0)
        {
            IsBuilt = false;
            IsDestroyed = true;
        }
        QueueRedraw();
        return true;
    }

    public void MarkBuilderLost()
    {
        if (!IsBuilt)
            BuilderLost = true;
    }

    public override void _Draw()
    {
        if (!IsBuilt || Route?.WorldWaypoints == null || Route.WorldWaypoints.Count < 2)
            return;
        Vector2 from = ToLocal(Route.WorldWaypoints[0]);
        Vector2 to = ToLocal(Route.WorldWaypoints[1]);
        DrawLine(from, to, new Color(0.20f, 0.13f, 0.08f, 0.9f), 84f);
        DrawLine(from, to, new Color(0.55f, 0.38f, 0.20f, 0.95f), 72f);
        if (MaxHealth > 0)
        {
            Vector2 center = (from + to) / 2f;
            DrawRect(new Rect2(center + new Vector2(-90f, -85f), new Vector2(180f, 12f)),
                new Color(0.08f, 0.10f, 0.09f, 0.95f));
            DrawRect(new Rect2(center + new Vector2(-88f, -83f),
                new Vector2(176f * Health / MaxHealth, 8f)),
                new Color(0.85f, 0.25f, 0.18f));
        }
    }
}

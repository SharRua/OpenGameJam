using Godot;

/// <summary>Combat target for Military units and later enemy behavior.</summary>
public partial class Enemy : Node2D
{
    [Export] public EnemyData Data { get; set; }
    public int CurrentHealth { get; private set; }

    public override void _Ready()
    {
        CurrentHealth = Mathf.Max(1, Data?.MaxHealth ?? 100);
        AddToGroup("enemies");
    }

    public void TakeDamage(float damage)
    {
        if (damage <= 0 || CurrentHealth <= 0)
            return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.CeilToInt(damage));
        if (CurrentHealth == 0)
            QueueFree();
    }
}

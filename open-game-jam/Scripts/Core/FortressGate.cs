using Godot;

/// <summary>The destructible south gate; the painted map supplies its artwork.</summary>
public partial class FortressGate : Node2D
{
    [Signal] public delegate void GateDestroyedEventHandler();
    [Signal] public delegate void HealthChangedEventHandler(int health, int maxHealth);

    public int MaxHealth { get; private set; }
    public int Health { get; private set; }
    public bool IsDestroyed => Health <= 0;

    public override void _Ready()
    {
        ResetGate();
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged += OnStateChanged;
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
    }

    public void ResetGate()
    {
        BattleLevelConfig level = GetNodeOrNull<BattleLevelDefinition>("../BattleLevel")?.Config;
        MaxHealth = Mathf.Max(1, level?.GateMaxHealth ?? 1000);
        Health = MaxHealth;
        GetNodeOrNull<YongchangFortressMap>("../YongchangFortressMap")?.SetGateOpen(GlobalPosition, false);
        EmitSignal(SignalName.HealthChanged, Health, MaxHealth);
        QueueRedraw();
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0 || IsDestroyed)
            return;
        Health = Mathf.Max(0, Health - damage);
        EmitSignal(SignalName.HealthChanged, Health, MaxHealth);
        QueueRedraw();
        if (IsDestroyed)
        {
            GetNodeOrNull<YongchangFortressMap>("../YongchangFortressMap")?.SetGateOpen(GlobalPosition, true);
            EmitSignal(SignalName.GateDestroyed);
        }
    }

    public override void _Draw()
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer)
            return;

        var background = new Rect2(-88f, -157f, 176f, 16f);
        DrawRect(background, new Color(0.08f, 0.1f, 0.1f, 0.9f));
        if (!IsDestroyed)
        {
            float width = 172f * Health / MaxHealth;
            DrawRect(new Rect2(-86f, -155f, width, 12f),
                new Color(0.78f, 0.23f, 0.18f));
        }
        else
        {
            DrawLine(new Vector2(-55f, -55f), new Vector2(55f, 55f),
                new Color(0.95f, 0.35f, 0.25f), 7f);
            DrawLine(new Vector2(55f, -55f), new Vector2(-55f, 55f),
                new Color(0.95f, 0.35f, 0.25f), 7f);
        }
    }

    private void OnStateChanged(GameState previousState, GameState currentState) => QueueRedraw();
}

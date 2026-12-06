using Godot;

/// <summary>The main base, army-pay treasury, reputation, and battle defeat target.</summary>
public partial class Headquarters : Building
{
    [Signal]
    public delegate void ResourcesChangedEventHandler(int armyPay);

    [Signal]
    public delegate void ReputationChangedEventHandler(int reputationLevel);

    public int ArmyPay { get; private set; }
    public int ReputationLevel { get; private set; } = 1;

    private BuildGrid _grid;
    private Sprite2D _sprite;
    private Image _spriteImage;
    private Vector2I _reservedCell;
    private bool _hasReservedCell;

    public override void _Ready()
    {
        if (Data is not HeadquartersData config)
        {
            GD.PushError($"{Name} needs a HeadquartersData resource.");
            return;
        }

        base._Ready();
        BattleLevelConfig level = GetNodeOrNull<BattleLevelDefinition>("../../BattleLevel")?.Config;
        ArmyPay = Mathf.Max(0, level?.StartingArmyPay ?? config.StartingArmyPay);
        ReputationLevel = GameManager.Instance?.ReputationLevel ?? 1;
        _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
        _spriteImage = _sprite?.Texture?.GetImage();

        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged += OnGameStateChanged;

        _grid = GetNodeOrNull<BuildGrid>("../../BuildGrid");
        if (_grid != null)
        {
            _reservedCell = _grid.WorldToCell(GlobalPosition);
            _hasReservedCell = _grid.TryOccupy(_reservedCell, Vector2I.One);
            if (!_hasReservedCell)
                GD.PushWarning($"{Name} could not reserve grid cell {_reservedCell}.");
        }
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnGameStateChanged;
        if (_hasReservedCell && GodotObject.IsInstanceValid(_grid))
            _grid.Release(_reservedCell, Vector2I.One);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GameManager.Instance?.CurrentState != GameState.LiveLayer ||
            MobileTouchInput.ShouldIgnoreWorldClick ||
            @event is not InputEventMouseButton button || button.Pressed ||
            button.ButtonIndex != MouseButton.Left)
            return;

        Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() * button.Position;
        if (!IsArtworkAt(worldPosition))
            return;

        if (GameManager.Instance.EnterFightLayer())
            GetViewport().SetInputAsHandled();
    }

    private bool IsArtworkAt(Vector2 worldPosition)
    {
        if (_spriteImage == null || _sprite == null)
            return false;

        Rect2 rect = _sprite.GetRect();
        Vector2 local = _sprite.ToLocal(worldPosition);
        if (!rect.HasPoint(local))
            return false;

        Vector2 imagePosition = (local - rect.Position) / rect.Size * _spriteImage.GetSize();
        int x = Mathf.Clamp(Mathf.FloorToInt(imagePosition.X), 0, _spriteImage.GetWidth() - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt(imagePosition.Y), 0, _spriteImage.GetHeight() - 1);
        return _spriteImage.GetPixel(x, y).A > 0.1f;
    }

    public bool TrySpendArmyPay(int amount)
    {
        if (amount < 0 || amount > ArmyPay)
            return false;
        ArmyPay -= amount;
        EmitResourcesChanged();
        return true;
    }

    /// <summary>Chapter 1 raises reputation to 2, through chapter 7 raising it to 8.</summary>
    public bool CompleteChapter(int chapterNumber)
    {
        if (GameManager.Instance == null ||
            !GameManager.Instance.RecordCompletedChapter(chapterNumber))
            return false;

        int newLevel = GameManager.Instance.ReputationLevel;
        if (newLevel != ReputationLevel)
        {
            ReputationLevel = newLevel;
            EmitSignal(SignalName.ReputationChanged, ReputationLevel);
        }
        return true;
    }

    public void AddArmyPay(int amount)
    {
        if (amount <= 0)
            return;
        ArmyPay = (int)Mathf.Min(int.MaxValue, (long)ArmyPay + amount);
        EmitResourcesChanged();
    }

    public void ResetBattleArmyPay()
    {
        BattleLevelConfig level = GetNodeOrNull<BattleLevelDefinition>("../../BattleLevel")?.Config;
        ArmyPay = Mathf.Max(0, level?.StartingArmyPay ??
            (Data as HeadquartersData)?.StartingArmyPay ?? 0);
        EmitResourcesChanged();
    }

    public void EnemyReached()
    {
        if (GameManager.Instance?.CurrentState == GameState.FightLayer)
            GameManager.Instance.FailBattle();
    }

    protected override void OnDestroyed()
    {
        // Keep the base visible so a defeat screen can inspect it after combat stops.
        if (GameManager.Instance?.CurrentState == GameState.FightLayer)
            GameManager.Instance.FailBattle();
    }

    private void OnGameStateChanged(GameState previousState, GameState currentState)
    {
        if (currentState == GameState.FightLayer && Health <= 0)
            GameManager.Instance.FailBattle();
    }

    private void EmitResourcesChanged() =>
        EmitSignal(SignalName.ResourcesChanged, ArmyPay);
}

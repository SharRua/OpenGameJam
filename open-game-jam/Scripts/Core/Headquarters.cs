using Godot;

/// <summary>The main base, resource treasury, and battle defeat target.</summary>
public partial class Headquarters : Building
{
    [Signal]
    public delegate void ResourcesChangedEventHandler(int silver, int armyPay);

    public int Silver { get; private set; }
    public int ArmyPay { get; private set; }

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
        Silver = Mathf.Max(0, config.StartingSilver);
        ArmyPay = Mathf.Max(0, config.StartingArmyPay);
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
            @event is not InputEventMouseButton button || !button.Pressed ||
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

    public bool TrySpendSilver(int amount)
    {
        return TrySpendResources(amount, 0);
    }

    public bool TrySpendArmyPay(int amount)
    {
        return TrySpendResources(0, amount);
    }

    public bool TrySpendResources(int silver, int armyPay)
    {
        if (silver < 0 || armyPay < 0 || silver > Silver || armyPay > ArmyPay)
            return false;
        Silver -= silver;
        ArmyPay -= armyPay;
        EmitResourcesChanged();
        return true;
    }

    public void AddSilver(int amount)
    {
        if (amount <= 0)
            return;
        Silver = (int)Mathf.Min(int.MaxValue, (long)Silver + amount);
        EmitResourcesChanged();
    }

    public void AddArmyPay(int amount)
    {
        if (amount <= 0)
            return;
        ArmyPay = (int)Mathf.Min(int.MaxValue, (long)ArmyPay + amount);
        EmitResourcesChanged();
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
        EmitSignal(SignalName.ResourcesChanged, Silver, ArmyPay);
}

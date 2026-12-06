using Godot;

/// <summary>Scene-authored command buttons and drum-point targeting.</summary>
public partial class BattleCommandHud : CanvasLayer
{
    [Export] public bool SkillsEnabled { get; set; } = false;

    public bool IsTargeting { get; private set; }

    private BattleDrum _drum;
    private BattleDeploymentHud _deploymentHud;
    private Button _drumButton;
    private Label _drumStatus;
    private Button _cancelButton;
    private Control _panel;
    private Control _deploymentPanel;
    private float _feedbackSeconds;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Hide();
        _drum = GetNodeOrNull<BattleDrum>("../BattleDrum");
        _deploymentHud = GetNodeOrNull<BattleDeploymentHud>("../BattleDeploymentHud");
        _panel = GetNode<Control>("Root/Panel");
        _drumButton = GetNode<Button>("Root/Panel/Margin/Column/DrumButton");
        _drumStatus = GetNode<Label>("Root/Panel/Margin/Column/DrumStatus");
        _cancelButton = GetNode<Button>("Root/Panel/Margin/Column/CancelButton");
        _deploymentPanel = _deploymentHud?.GetNodeOrNull<Control>("Root/Panel");
        if (_drum == null || _deploymentHud == null)
        {
            GD.PushError("BattleCommandHud needs BattleDrum and BattleDeploymentHud.");
            Hide();
            return;
        }
        _drumButton.Pressed += OnDrumPressed;
        _cancelButton.Pressed += CancelAllSelections;
        GameManager.Instance.StateChanged += OnStateChanged;
        RefreshUi();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
        CancelTargeting();
    }

    public override void _Process(double delta)
    {
        if (_drum == null)
            return;
        _feedbackSeconds = Mathf.Max(0f, _feedbackSeconds - (float)delta);
        if (IsTargeting)
        {
            Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() *
                GetViewport().GetMousePosition();
            _drum.SetPreview(worldPosition, true);
        }
        RefreshUi();
    }

    public override void _Input(InputEvent @event)
    {
        if (!SkillsEnabled || !IsTargeting)
            return;

        if ((@event is InputEventKey key && key.Pressed && !key.Echo &&
             key.Keycode == Key.Escape) ||
            @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            CancelTargeting();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (MobileTouchInput.ShouldIgnoreWorldClick ||
            @event is not InputEventMouseButton button || button.Pressed ||
            button.ButtonIndex != MouseButton.Left ||
            _panel.GetGlobalRect().HasPoint(button.Position) ||
            _deploymentPanel?.GetGlobalRect().HasPoint(button.Position) == true)
            return;

        Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() * button.Position;
        if (_drum.TryActivate(worldPosition))
            CancelTargeting();
        else
            _feedbackSeconds = 2f;
        GetViewport().SetInputAsHandled();
    }

    public void CancelTargeting()
    {
        IsTargeting = false;
        _feedbackSeconds = 0f;
        if (GodotObject.IsInstanceValid(_drum))
            _drum.SetPreview(Vector2.Zero, false);
        RefreshUi();
    }

    private void CancelAllSelections()
    {
        CancelTargeting();
        _deploymentHud.CancelCurrentSelection();
        _deploymentHud.BuildManager.CancelAttackAreaEditing();
    }

    private void OnDrumPressed()
    {
        if (!SkillsEnabled || GameManager.Instance?.CurrentState != GameState.FightLayer ||
            _drum.IsActive || _drum.CooldownSecondsRemaining > 0f)
            return;
        if (IsTargeting)
            CancelTargeting();
        else
        {
            _deploymentHud.CancelCurrentSelection();
            IsTargeting = true;
            RefreshUi();
        }
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        if (currentState != GameState.FightLayer)
            CancelTargeting();
        RefreshUi();
    }

    private void RefreshUi()
    {
        if (!SkillsEnabled)
        {
            IsTargeting = false;
            _drum?.SetPreview(Vector2.Zero, false);
            Hide();
            return;
        }
        if (_drum == null || _drumButton == null)
            return;
        bool fighting = GameManager.Instance?.CurrentState == GameState.FightLayer;
        Visible = fighting || GameManager.Instance?.CurrentState == GameState.Pause &&
            GameManager.Instance.StateBeforePause == GameState.FightLayer;
        _drumButton.Disabled = !fighting || _drum.IsActive ||
            _drum.CooldownSecondsRemaining > 0f;
        _drumStatus.Text = IsTargeting && _feedbackSeconds > 0f ? "无法在该位置放置鼓点" :
            IsTargeting ? "点击地图放置鼓点 · 右键取消" :
            _drum.IsActive ? $"鼓点生效 {_drum.ActiveSecondsRemaining:0.0}s · {_drum.AffectedUnitCount} 队受益" :
            _drum.CooldownSecondsRemaining > 0f ? $"冷却 {Mathf.CeilToInt(_drum.CooldownSecondsRemaining)}s" :
            "冷却 40 秒 · 同时仅 1 个鼓点";
    }
}

using System.Collections.Generic;
using Godot;

/// <summary>Deploys carried units and handles selection and movement orders.</summary>
public partial class BattleDeploymentHud : CanvasLayer
{
    [Export] public Godot.Collections.Array<CarriedMilitary> CarriedUnits { get; set; } = new();
    [Export] public YongchangFortressMap FortressMap { get; set; }

    public int SelectedIndex { get; private set; } = -1;
    public MilitaryUnit SelectedSoldier { get; private set; }

    private readonly List<Button> _cards = new();
    private readonly List<int> _remaining = new();
    private HBoxContainer _slots;
    private Label _status;
    private Control _panel;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        FortressMap ??= GetNodeOrNull<YongchangFortressMap>("../YongchangFortressMap");
        _panel = GetNode<Control>("Root/Panel");
        _slots = GetNode<HBoxContainer>("Root/Panel/Margin/Column/Slots");
        _status = GetNode<Label>("Root/Panel/Margin/Column/Header/Status");
        if (CarriedUnits.Count == 0)
            CarriedUnits.Add(GD.Load<CarriedMilitary>("res://Resource/Military/ArcherCarried.tres"));

        if (FortressMap == null || GameManager.Instance == null)
        {
            GD.PushError("BattleDeploymentHud needs YongchangFortressMap and GameManager.");
            Hide();
            return;
        }

        for (int i = 0; i < CarriedUnits.Count; i++)
        {
            CarriedMilitary entry = CarriedUnits[i];
            _remaining.Add(Mathf.Max(0, entry?.Quantity ?? 0));
            var card = new Button
            {
                Name = $"Unit_{i + 1}",
                CustomMinimumSize = new Vector2(195, 75),
                FocusMode = Control.FocusModeEnum.None,
                Icon = entry?.Icon,
                ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Left,
                Alignment = HorizontalAlignment.Left
            };
            card.AddThemeFontSizeOverride("font_size", 22);
            card.AddThemeColorOverride("font_color", new Color(0.13f, 0.23f, 0.22f));
            int index = i;
            card.Pressed += () => SelectUnit(index);
            _slots.AddChild(card);
            _cards.Add(card);
        }

        GameManager.Instance.StateChanged += OnStateChanged;
        ApplyState(GameManager.Instance.CurrentState);
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
        if (GodotObject.IsInstanceValid(FortressMap))
            FortressMap.SetDeploymentPreview(false);
    }

    public int GetRemaining(int index) =>
        index >= 0 && index < _remaining.Count ? _remaining[index] : 0;

    public void SelectUnit(int index)
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer ||
            index < 0 || index >= CarriedUnits.Count ||
            CarriedUnits[index]?.UnitScene == null || _remaining[index] <= 0)
            return;

        SelectSoldier(null);
        SelectedIndex = SelectedIndex == index ? -1 : index;
        FortressMap.SetDeploymentPreview(SelectedIndex >= 0);
        RefreshCards();
        _status.Text = SelectedIndex >= 0
            ? $"已选 {CarriedUnits[index].DisplayName} · 点击绿色格部署（Esc 取消）"
            : "选择兵种后点击绿色格部署";
    }

    public bool TryDeploySelected(Vector2 worldPosition)
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer ||
            SelectedIndex < 0 || SelectedIndex >= CarriedUnits.Count ||
            _remaining[SelectedIndex] <= 0)
            return false;

        Vector2I cell = FortressMap.WorldToCell(worldPosition);
        if (!FortressMap.IsSoldierCellAvailable(cell))
        {
            _status.Text = "只能部署在未占用的绿色格";
            return false;
        }

        CarriedMilitary entry = CarriedUnits[SelectedIndex];
        if (entry?.UnitScene == null ||
            FortressMap.TryDeploySoldier(entry.UnitScene, worldPosition) == null)
            return false;

        _remaining[SelectedIndex]--;
        _status.Text = $"已部署 {entry.DisplayName} · 剩余 {_remaining[SelectedIndex]}";
        if (_remaining[SelectedIndex] == 0)
        {
            SelectedIndex = -1;
            FortressMap.SetDeploymentPreview(false);
        }
        RefreshCards();
        return true;
    }

    public override void _Input(InputEvent @event)
    {
        if (!GodotObject.IsInstanceValid(SelectedSoldier))
            SelectedSoldier = null;
        if ((SelectedIndex >= 0 || SelectedSoldier != null) && @event is InputEventKey key &&
            key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            SelectedIndex = -1;
            FortressMap.SetDeploymentPreview(false);
            SelectSoldier(null);
            RefreshCards();
            _status.Text = "选择兵种后点击绿色格部署";
            GetViewport().SetInputAsHandled();
            return;
        }

        if (GameManager.Instance?.CurrentState != GameState.FightLayer ||
            @event is not InputEventMouseButton button || !button.Pressed ||
            button.ButtonIndex != MouseButton.Left || _panel.GetGlobalRect().HasPoint(button.Position))
            return;

        Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() * button.Position;
        MilitaryUnit clicked = FindSoldierAt(worldPosition);
        if (clicked != null)
        {
            SelectedIndex = -1;
            FortressMap.SetDeploymentPreview(false);
            SelectSoldier(clicked);
            RefreshCards();
            _status.Text = "蓝圈：移动范围 · 红圈：攻击范围 · 点击蓝圈内地点移动";
            GetViewport().SetInputAsHandled();
            return;
        }
        if (SelectedSoldier == null)
            return;

        MilitaryUnit soldier = SelectedSoldier;
        if (!soldier.IsWithinMoveRange(worldPosition))
        {
            SelectSoldier(null);
            _status.Text = "已退出移动选择";
        }
        else if (soldier.CommandMove(worldPosition))
        {
            SelectSoldier(null);
            _status.Text = "士兵正在前往指定位置";
        }
        else
            _status.Text = "目标不可到达、路径超出移动范围，或目标格已被占用";
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer || SelectedIndex < 0 ||
            @event is not InputEventMouseButton button || !button.Pressed ||
            button.ButtonIndex != MouseButton.Left || _panel.GetGlobalRect().HasPoint(button.Position))
            return;

        Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() * button.Position;
        TryDeploySelected(worldPosition);
        GetViewport().SetInputAsHandled();
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        ApplyState(currentState);
    }

    private void ApplyState(GameState state)
    {
        Visible = state == GameState.FightLayer ||
            state == GameState.Pause && GameManager.Instance.StateBeforePause == GameState.FightLayer;
        SelectedIndex = -1;
        SelectSoldier(null);
        FortressMap.SetDeploymentPreview(false);
        _status.Text = state == GameState.FightLayer
            ? "选择兵种后点击绿色格部署；点击已部署士兵可指挥移动"
            : "战斗已暂停";
        RefreshCards();
    }

    private void RefreshCards()
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            CarriedMilitary entry = CarriedUnits[i];
            Button card = _cards[i];
            card.Text = $"{entry?.DisplayName ?? "兵种"}\n剩余 {_remaining[i]}";
            card.Disabled = _remaining[i] == 0 || entry?.UnitScene == null ||
                GameManager.Instance?.CurrentState != GameState.FightLayer;
            bool selected = i == SelectedIndex;
            card.AddThemeStyleboxOverride("normal", MakeCardStyle(selected));
            card.AddThemeStyleboxOverride("hover", MakeCardStyle(selected, true));
            card.AddThemeStyleboxOverride("pressed", MakeCardStyle(true));
            card.AddThemeStyleboxOverride("disabled", MakeCardStyle(false));
        }
    }

    private void SelectSoldier(MilitaryUnit soldier)
    {
        if (GodotObject.IsInstanceValid(SelectedSoldier))
            SelectedSoldier.SetSelected(false);
        SelectedSoldier = soldier;
        if (GodotObject.IsInstanceValid(SelectedSoldier))
            SelectedSoldier.SetSelected(true);
    }

    private MilitaryUnit FindSoldierAt(Vector2 worldPosition)
    {
        Node soldiersRoot = FortressMap?.GetNodeOrNull("Soldiers");
        if (soldiersRoot == null)
            return null;
        MilitaryUnit nearest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (Node child in soldiersRoot.GetChildren())
        {
            if (child is not MilitaryUnit soldier || !soldier.HitTest(worldPosition))
                continue;
            float distance = soldier.GlobalPosition.DistanceSquaredTo(worldPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearest = soldier;
            }
        }
        return nearest;
    }

    private static StyleBoxFlat MakeCardStyle(bool selected, bool hover = false) => new()
    {
        BgColor = selected ? new Color(0.94f, 0.82f, 0.60f) :
            hover ? new Color(0.94f, 0.91f, 0.79f) : new Color(0.91f, 0.88f, 0.76f),
        BorderColor = selected ? new Color(0.63f, 0.23f, 0.17f) : new Color(0.65f, 0.57f, 0.41f),
        BorderWidthLeft = 3,
        BorderWidthRight = 3,
        BorderWidthTop = 3,
        BorderWidthBottom = 3,
        CornerRadiusTopLeft = 7,
        CornerRadiusTopRight = 7,
        CornerRadiusBottomLeft = 7,
        CornerRadiusBottomRight = 7,
        ContentMarginLeft = 10,
        ContentMarginRight = 10,
        ContentMarginTop = 5,
        ContentMarginBottom = 5
    };
}

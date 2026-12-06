using System.Collections.Generic;
using Godot;

/// <summary>Deploys carried units and handles selection and movement orders.</summary>
public partial class BattleDeploymentHud : CanvasLayer
{
    [Export] public Godot.Collections.Array<CarriedMilitary> CarriedUnits { get; set; } = new();
    [Export] public YongchangFortressMap FortressMap { get; set; }
    [Export] public BuildManager BuildManager { get; set; }
    [Export] public Headquarters Headquarters { get; set; }

    public int SelectedIndex { get; private set; } = -1;
    public MilitaryUnit SelectedSoldier { get; private set; }
    public bool IsRepositioning => _repositionMode;

    private readonly List<Button> _cards = new();
    private readonly List<int> _militaryPayCosts = new();
    private HBoxContainer _slots;
    private Label _status;
    private Control _panel;
    private Control _wavePanel;
    private Label _waveStatus;
    private Label _armyPay;
    private Button _nextWave;
    private Button _repositionButton;
    private SouthGateAssault _assault;
    private bool _repositionMode;
    private Node2D _repositionUnit;
    private Color _repositionOriginalModulate;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        FortressMap ??= GetNodeOrNull<YongchangFortressMap>("../YongchangFortressMap");
        BuildManager ??= GetNodeOrNull<BuildManager>("../BuildManager");
        Headquarters ??= GetNodeOrNull<Headquarters>("../Buildings/Headquarters");
        _panel = GetNode<Control>("Root/Panel");
        _wavePanel = GetNode<Control>("Root/WavePanel");
        _waveStatus = GetNode<Label>("Root/WavePanel/Margin/Row/WaveStatus");
        _armyPay = GetNode<Label>("Root/WavePanel/Margin/Row/ArmyPay");
        _nextWave = GetNode<Button>("Root/WavePanel/Margin/Row/NextWave");
        _repositionButton = GetNode<Button>("Root/WavePanel/Margin/Row/Reposition");
        _assault = GetNodeOrNull<SouthGateAssault>("../SouthGateAssault");
        _slots = GetNode<HBoxContainer>("Root/Panel/Margin/Column/Slots");
        _status = GetNode<Label>("Root/Panel/Margin/Column/Header/Status");
        if (CarriedUnits.Count == 0)
            CarriedUnits.Add(GD.Load<CarriedMilitary>("res://Resource/Military/ArcherCarried.tres"));

        if (FortressMap == null || BuildManager == null || Headquarters == null ||
            _assault == null || GameManager.Instance == null)
        {
            GD.PushError("BattleDeploymentHud needs YongchangFortressMap, BuildManager, Headquarters and GameManager.");
            Hide();
            return;
        }

        for (int i = 0; i < CarriedUnits.Count; i++)
        {
            CarriedMilitary entry = CarriedUnits[i];
            _militaryPayCosts.Add(ReadMilitaryPayCost(entry));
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
            card.AddThemeColorOverride("font_disabled_color", new Color(0.39f, 0.41f, 0.39f));
            int index = i;
            card.Pressed += () => SelectUnit(index);
            _slots.AddChild(card);
            _cards.Add(card);
        }

        GameManager.Instance.StateChanged += OnStateChanged;
        GameManager.Instance.BattleFailed += OnBattleFailed;
        Headquarters.ResourcesChanged += OnResourcesChanged;
        _assault.BattlePhaseChanged += OnBattlePhaseChanged;
        _nextWave.Pressed += OnNextWavePressed;
        _repositionButton.Pressed += OnRepositionPressed;
        ApplyState(GameManager.Instance.CurrentState);
    }

    public override void _ExitTree()
    {
        CancelReposition();
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StateChanged -= OnStateChanged;
            GameManager.Instance.BattleFailed -= OnBattleFailed;
        }
        if (GodotObject.IsInstanceValid(Headquarters))
            Headquarters.ResourcesChanged -= OnResourcesChanged;
        if (GodotObject.IsInstanceValid(_assault))
            _assault.BattlePhaseChanged -= OnBattlePhaseChanged;
        if (GodotObject.IsInstanceValid(FortressMap))
            FortressMap.SetDeploymentPreview(false);
    }

    public void SelectUnit(int index)
    {
        if (_assault?.IsDeploymentOpen != true ||
            index < 0 || index >= CarriedUnits.Count ||
            CarriedUnits[index]?.UnitScene == null ||
            !CanAfford(index))
            return;

        GetNodeOrNull<BattleCommandHud>("../BattleCommandHud")?.CancelTargeting();
        CancelReposition();
        SelectSoldier(null);
        BuildManager.CancelAttackAreaEditing();
        SelectedIndex = SelectedIndex == index ? -1 : index;
        FortressMap.SetDeploymentPreview(SelectedIndex >= 0,
            SelectedIndex >= 0 ? CarriedUnits[SelectedIndex].Kind : DeploymentKind.Military,
            SelectedIndex >= 0 && CarriedUnits[SelectedIndex].AllowGroundTower);
        RefreshCards();
        _status.Text = SelectedIndex >= 0
            ? $"已选 {CarriedUnits[index].DisplayName} · 点击绿色格部署（右键或 Esc 取消）"
            : "选择兵种后点击绿色格部署";
    }

    public bool TryDeploySelected(Vector2 worldPosition)
    {
        if (_assault?.IsDeploymentOpen != true ||
            SelectedIndex < 0 || SelectedIndex >= CarriedUnits.Count)
            return false;

        CarriedMilitary entry = CarriedUnits[SelectedIndex];
        if (entry == null || entry.UnitScene == null)
            return false;
        int selectedIndex = SelectedIndex;
        if (!CanAfford(selectedIndex))
        {
            _status.Text = $"军饷不足：需要 {_militaryPayCosts[selectedIndex]}，当前 {Headquarters.ArmyPay}";
            SelectedIndex = -1;
            FortressMap.SetDeploymentPreview(false);
            RefreshCards();
            return false;
        }

        if (entry.Kind == DeploymentKind.Tower)
        {
            if (!FortressMap.IsTowerPositionAvailable(worldPosition,
                allowGround: entry.AllowGroundTower))
            {
                _status.Text = "该塔只能部署在绿色可用格，且不能占用已有单位";
                return false;
            }
        }
        else if (!FortressMap.IsSoldierPositionAvailable(worldPosition))
        {
            _status.Text = "只能部署在城墙两格内的绿色空地，不能占用城墙、河流或已有士兵的格子";
            return false;
        }

        bool placed = entry.Kind == DeploymentKind.Tower
            ? BuildManager.TryBuildTower(entry.UnitScene,
                BuildManager.Grid.WorldToCell(worldPosition))
            : FortressMap.TryDeploySoldier(entry.UnitScene, worldPosition) != null;
        if (!placed)
        {
            _status.Text = entry.Kind == DeploymentKind.Tower
                ? "建造失败：请检查军饷和城墙格占用情况"
                : "部署失败：请检查军饷和目标格是否可用";
            return false;
        }

        _status.Text = $"已部署 {entry.DisplayName} · 军饷 {Headquarters.ArmyPay}";
        if (!CanAfford(selectedIndex))
            SelectedIndex = -1;
        FortressMap.SetDeploymentPreview(SelectedIndex >= 0, entry.Kind,
            entry.AllowGroundTower);
        RefreshCards();
        return true;
    }

    public override void _Input(InputEvent @event)
    {
        if (GetNodeOrNull<BattleCommandHud>("../BattleCommandHud")?.IsTargeting == true)
            return;
        if (!GodotObject.IsInstanceValid(SelectedSoldier))
            SelectedSoldier = null;
        bool cancelKey = @event is InputEventKey key &&
            key.Pressed && !key.Echo && key.Keycode == Key.Escape;
        bool cancelClick = @event is InputEventMouseButton cancelButton &&
            cancelButton.Pressed && cancelButton.ButtonIndex == MouseButton.Right;
        if ((SelectedIndex >= 0 || SelectedSoldier != null || _repositionMode) &&
            (cancelKey || cancelClick))
        {
            CancelReposition();
            SelectedIndex = -1;
            FortressMap.SetDeploymentPreview(false);
            SelectSoldier(null);
            RefreshCards();
            _status.Text = "选择兵种后点击绿色格部署";
            GetViewport().SetInputAsHandled();
            return;
        }

        if (GameManager.Instance?.CurrentState != GameState.FightLayer ||
            MobileTouchInput.ShouldIgnoreWorldClick ||
            @event is not InputEventMouseButton button || button.Pressed ||
            button.ButtonIndex != MouseButton.Left || _panel.GetGlobalRect().HasPoint(button.Position) ||
            _wavePanel.GetGlobalRect().HasPoint(button.Position) ||
            IsInsideVisibleCommandPanel(button.Position))
            return;

        Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() * button.Position;
        if (_repositionMode)
        {
            HandleRepositionClick(worldPosition);
            GetViewport().SetInputAsHandled();
            return;
        }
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
        if (GetNodeOrNull<BattleCommandHud>("../BattleCommandHud")?.IsTargeting == true)
            return;
        if (_repositionMode || _assault?.IsDeploymentOpen != true || SelectedIndex < 0 ||
            MobileTouchInput.ShouldIgnoreWorldClick ||
            @event is not InputEventMouseButton button || button.Pressed ||
            button.ButtonIndex != MouseButton.Left || _panel.GetGlobalRect().HasPoint(button.Position))
            return;

        Vector2 worldPosition = GetViewport().GetCanvasTransform().AffineInverse() * button.Position;
        TryDeploySelected(worldPosition);
        GetViewport().SetInputAsHandled();
    }

    public void CancelCurrentSelection()
    {
        CancelReposition();
        SelectedIndex = -1;
        FortressMap.SetDeploymentPreview(false);
        SelectSoldier(null);
        RefreshCards();
        _status.Text = "选择兵种后点击绿色格部署";
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        ApplyState(currentState);
    }

    private void OnResourcesChanged(int armyPay)
    {
        if (SelectedIndex >= 0 && !CanAfford(SelectedIndex))
        {
            SelectedIndex = -1;
            FortressMap.SetDeploymentPreview(false);
            _status.Text = "军饷不足，当前兵种已取消选择";
        }
        RefreshCards();
        RefreshWaveHeader();
    }

    private void OnBattlePhaseChanged(int phase, int waveNumber, int waveCount)
    {
        CancelReposition();
        SelectedIndex = -1;
        FortressMap.SetDeploymentPreview(false);
        BuildManager.CancelAttackAreaEditing();
        RefreshCards();
        RefreshWaveHeader();
        _status.Text = _assault.IsDeploymentOpen
            ? "选择兵种后点击绿色格部署；右键取消选择"
            : "当前波出兵中，部署已锁定";
    }

    private void OnBattleFailed() => RefreshWaveHeader();

    private void OnNextWavePressed()
    {
        CancelReposition();
        if (GameManager.Instance?.BattleHasFailed == true)
            GameManager.Instance.EnterLiveLayer();
        else
            _assault.StartNextWave();
    }

    private void OnRepositionPressed()
    {
        if (_assault?.IsDeploymentOpen != true)
            return;
        if (_repositionMode)
        {
            CancelReposition();
            _status.Text = "已取消换位";
            return;
        }
        GetNodeOrNull<BattleCommandHud>("../BattleCommandHud")?.CancelTargeting();
        BuildManager.CancelAttackAreaEditing();
        SelectSoldier(null);
        SelectedIndex = -1;
        FortressMap.SetDeploymentPreview(false);
        RefreshCards();
        _repositionMode = true;
        _repositionButton.Text = "取消换位";
        _status.Text = "点击已有士兵或塔，再点击同类型绿色空格免费换位";
    }

    private void HandleRepositionClick(Vector2 worldPosition)
    {
        if (_assault?.IsDeploymentOpen != true)
        {
            CancelReposition();
            return;
        }
        if (_repositionUnit != null && !GodotObject.IsInstanceValid(_repositionUnit))
            _repositionUnit = null;
        if (_repositionUnit == null)
        {
            Node2D unit = FindSoldierAt(worldPosition) ??
                (Node2D)BuildManager.FindTowerAt(worldPosition);
            if (unit == null)
            {
                _status.Text = "请先点击已有士兵或塔";
                return;
            }
            _repositionUnit = unit;
            _repositionOriginalModulate = unit.Modulate;
            unit.Modulate = new Color(0.75f, 1f, 0.65f);
            FortressMap.SetDeploymentPreview(true,
                unit is Tower ? DeploymentKind.Tower : DeploymentKind.Military,
                unit is Tower { TowerStats: TigerCannonData });
            _status.Text = unit is Tower
                ? "点击绿色可用格换位，不消耗军饷"
                : "点击绿色空地格换位，不消耗军饷";
            return;
        }
        bool moved = _repositionUnit switch
        {
            Tower tower => BuildManager.TryRelocateTower(tower, worldPosition),
            MilitaryUnit soldier => FortressMap.TryRelocateSoldier(soldier, worldPosition),
            _ => false
        };
        if (!moved)
        {
            _status.Text = "换位失败：请选择同类型绿色空格";
            return;
        }
        CancelReposition();
        _status.Text = $"换位完成 · 军饷 {Headquarters.ArmyPay}";
    }

    private void CancelReposition()
    {
        if (GodotObject.IsInstanceValid(_repositionUnit))
            _repositionUnit.Modulate = _repositionOriginalModulate;
        _repositionUnit = null;
        _repositionMode = false;
        if (GodotObject.IsInstanceValid(_repositionButton))
            _repositionButton.Text = "换位";
        if (GodotObject.IsInstanceValid(FortressMap))
            FortressMap.SetDeploymentPreview(false);
    }

    private bool CanAfford(int index) =>
        index >= 0 && index < _militaryPayCosts.Count &&
        _militaryPayCosts[index] >= 0 && Headquarters.ArmyPay >= _militaryPayCosts[index];

    private static int ReadMilitaryPayCost(CarriedMilitary entry)
    {
        Node unit = entry?.UnitScene?.Instantiate();
        if (unit == null)
            return -1;
        int cost = entry.Kind == DeploymentKind.Tower && unit is Tower tower
            ? tower.TowerStats?.MilitaryPay ?? -1
            : entry.Kind == DeploymentKind.Military && unit is MilitaryUnit soldier
                ? soldier.Stats?.MilitaryPay ?? -1
                : -1;
        unit.Free();
        return cost;
    }

    private void ApplyState(GameState state)
    {
        CancelReposition();
        Visible = state == GameState.FightLayer ||
            state == GameState.Pause && GameManager.Instance.StateBeforePause == GameState.FightLayer;
        SelectedIndex = -1;
        SelectSoldier(null);
        FortressMap.SetDeploymentPreview(false);
        _status.Text = state == GameState.FightLayer
            ? "选择卡槽后点击绿色格部署；右键取消选择；点击已部署士兵可指挥移动"
            : "战斗已暂停";
        RefreshCards();
        RefreshWaveHeader();
    }

    private void RefreshWaveHeader()
    {
        _armyPay.Text = $"军饷 {Headquarters.ArmyPay}";
        if (GameManager.Instance?.BattleHasFailed == true)
        {
            _waveStatus.Text = "战斗失败：敌人抵达大本营";
            _repositionButton.Visible = false;
            _nextWave.Text = "返回生活层";
            _nextWave.Visible = true;
            return;
        }
        int current = _assault.CurrentWaveNumber;
        int total = _assault.TotalWaveCount;
        switch (_assault.Phase)
        {
            case BattlePhase.Preparation:
                _waveStatus.Text = $"第 {_assault.ChapterNumber} 关 · 第 {current}/{total} 波 · 战前布阵";
                _repositionButton.Visible = true;
                _nextWave.Text = "开始第 1 波";
                _nextWave.Visible = true;
                break;
            case BattlePhase.InterWave:
                _waveStatus.Text = $"第 {_assault.ChapterNumber} 关 · 第 {current}/{total} 波 · 波间整备";
                _repositionButton.Visible = true;
                _nextWave.Text = "开始下一波";
                _nextWave.Visible = true;
                break;
            case BattlePhase.WaveActive:
                _waveStatus.Text = $"第 {_assault.ChapterNumber} 关 · 第 {current}/{total} 波 · 敌军进攻中";
                _repositionButton.Visible = false;
                _nextWave.Visible = false;
                break;
            default:
                _waveStatus.Text = "";
                _repositionButton.Visible = false;
                _nextWave.Visible = false;
                break;
        }
    }

    private void RefreshCards()
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            CarriedMilitary entry = CarriedUnits[i];
            Button card = _cards[i];
            card.Text = $"{entry?.DisplayName ?? "兵种"}\n军饷 {_militaryPayCosts[i]}";
            card.Disabled = entry?.UnitScene == null ||
                !CanAfford(i) || _assault?.IsDeploymentOpen != true;
            bool selected = i == SelectedIndex;
            card.AddThemeStyleboxOverride("normal", MakeCardStyle(selected));
            card.AddThemeStyleboxOverride("hover", MakeCardStyle(selected, true));
            card.AddThemeStyleboxOverride("pressed", MakeCardStyle(true));
            card.AddThemeStyleboxOverride("disabled", MakeCardStyle(false, disabled: true));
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

    private bool IsInsideVisibleCommandPanel(Vector2 point)
    {
        Control commandPanel = GetNodeOrNull<Control>("../BattleCommandHud/Root/Panel");
        return commandPanel?.IsVisibleInTree() == true &&
            commandPanel.GetGlobalRect().HasPoint(point);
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

    private static StyleBoxFlat MakeCardStyle(bool selected, bool hover = false,
        bool disabled = false) => new()
    {
        BgColor = disabled ? new Color(0.83f, 0.83f, 0.79f) :
            selected ? new Color(0.94f, 0.82f, 0.60f) :
            hover ? new Color(0.94f, 0.91f, 0.79f) : new Color(0.91f, 0.88f, 0.76f),
        BorderColor = disabled ? new Color(0.63f, 0.64f, 0.61f) :
            selected ? new Color(0.63f, 0.23f, 0.17f) : new Color(0.65f, 0.57f, 0.41f),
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

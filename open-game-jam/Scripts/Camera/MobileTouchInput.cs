using Godot;

/// <summary>Separates a touchscreen tap from a map drag while Godot emulates mouse clicks.</summary>
public partial class MobileTouchInput : Node
{
    [Export] public float DragThresholdPixels { get; set; } = 18f;

    private static MobileTouchInput _instance;
    private CameraMoveFollow _cameraTarget;
    private Control _deploymentPanel;
    private Control _commandPanel;
    private Control _menuButton;
    private Control _menuOverlay;
    private Control _joystickBase;
    private DialogueController _dialogue;
    private int _touchIndex = -1;
    private Vector2 _touchStart;
    private bool _dragged;
    private bool _startedOverUi;
    private ulong _suppressWorldClickUntil;

    public static bool ShouldIgnoreWorldClick => _instance != null &&
        (_instance._dragged || Time.GetTicksMsec() < _instance._suppressWorldClickUntil);

    public override void _Ready()
    {
        _instance = this;
        _cameraTarget = GetNodeOrNull<CameraMoveFollow>("../FightCameraTarget");
        _deploymentPanel = GetNodeOrNull<Control>("../BattleDeploymentHud/Root/Panel");
        _commandPanel = GetNodeOrNull<Control>("../BattleCommandHud/Root/Panel");
        _menuButton = GetNodeOrNull<Control>("../InGameMenu/Root/MenuButton");
        _menuOverlay = GetNodeOrNull<Control>("../InGameMenu/Root/Overlay");
        _joystickBase = GetNodeOrNull<Control>("../MobileJoystick/Root/Base");
        _dialogue = GetNodeOrNull<DialogueController>("../DialogueUI");
    }

    public override void _ExitTree()
    {
        if (_instance == this)
            _instance = null;
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed && _touchIndex < 0)
            {
                _touchIndex = touch.Index;
                _touchStart = touch.Position;
                _dragged = false;
                _startedOverUi = IsOverUi(touch.Position);
            }
            else if (!touch.Pressed && touch.Index == _touchIndex)
            {
                if (_dragged || _startedOverUi &&
                    touch.Position.DistanceTo(_touchStart) >= DragThresholdPixels)
                    _suppressWorldClickUntil = Time.GetTicksMsec() + 250;
                _touchIndex = -1;
                _dragged = false;
            }
            return;
        }

        if (@event is not InputEventScreenDrag drag || drag.Index != _touchIndex ||
            _startedOverUi || _dialogue?.IsDialogueOpen == true ||
            GameManager.Instance?.CurrentState != GameState.FightLayer)
            return;

        if (!_dragged)
        {
            if (drag.Position.DistanceTo(_touchStart) < DragThresholdPixels)
                return;
            _dragged = true;
            _cameraTarget?.PanByViewportDelta(drag.Position - _touchStart);
        }
        else
            _cameraTarget?.PanByViewportDelta(drag.Relative);
    }

    private bool IsOverUi(Vector2 point) =>
        IsInsideVisibleControl(_deploymentPanel, point) ||
        IsInsideVisibleControl(_commandPanel, point) ||
        IsInsideVisibleControl(_menuButton, point) ||
        IsInsideVisibleControl(_menuOverlay, point) ||
        IsInsideVisibleControl(_joystickBase, point) ||
        _dialogue?.IsDialogueOpen == true;

    private static bool IsInsideVisibleControl(Control control, Vector2 point) =>
        control != null && control.IsVisibleInTree() && control.GetGlobalRect().HasPoint(point);
}

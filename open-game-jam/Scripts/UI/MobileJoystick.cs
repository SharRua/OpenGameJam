using Godot;

/// <summary>Touch joystick for moving the general in LiveLayer.</summary>
public partial class MobileJoystick : CanvasLayer
{
    public Vector2 Direction { get; private set; }
    public bool IsTouching => _touchIndex >= 0;

    private Control _base;
    private Control _knob;
    private int _touchIndex = -1;

    public override void _Ready()
    {
        _base = GetNode<Control>("Root/Base");
        _knob = GetNode<Control>("Root/Base/Knob");
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged += OnStateChanged;
        ApplyState();
        ResetKnob();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
    }

    public override void _Input(InputEvent @event)
    {
        if (GameManager.Instance?.CurrentState != GameState.LiveLayer)
            return;

        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed && _touchIndex < 0 && _base.GetGlobalRect().HasPoint(touch.Position))
            {
                _touchIndex = touch.Index;
                UpdateDirection(touch.Position);
            }
            else if (!touch.Pressed && touch.Index == _touchIndex)
            {
                _touchIndex = -1;
                Direction = Vector2.Zero;
                ResetKnob();
            }
        }
        else if (@event is InputEventScreenDrag drag && drag.Index == _touchIndex)
            UpdateDirection(drag.Position);
    }

    private void UpdateDirection(Vector2 screenPosition)
    {
        Vector2 center = _base.GetGlobalRect().GetCenter();
        float travel = Mathf.Max(1f, Mathf.Min(_base.Size.X, _base.Size.Y) * 0.34f);
        Direction = (screenPosition - center) / travel;
        Direction = Direction.LimitLength(1f);
        _knob.Position = _base.Size / 2f - _knob.Size / 2f + Direction * travel;
    }

    private void ResetKnob() =>
        _knob.Position = _base.Size / 2f - _knob.Size / 2f;

    private void OnStateChanged(GameState previousState, GameState currentState) => ApplyState();

    private void ApplyState()
    {
        Visible = GameManager.Instance?.CurrentState == GameState.LiveLayer;
        if (!Visible)
        {
            _touchIndex = -1;
            Direction = Vector2.Zero;
            ResetKnob();
        }
    }
}

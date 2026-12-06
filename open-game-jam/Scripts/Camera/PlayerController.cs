using Godot;
using PhantomCamera;

/// <summary>Moves the visible general in LiveLayer, independently of camera travel limits.</summary>
public partial class PlayerController : CharacterBody2D
{
    private static readonly StringName IdleAnimation = "Idle";
    private static readonly StringName WalkAnimation = "Walk";

    [Export] public float Speed { get; set; } = 400f;
    [Export] public AnimatedSprite2D CharacterSprite { get; set; }
    [Export] public CameraMoveFollow FightCameraTarget { get; set; }

    private PhantomCamera2D _phantomCamera;
    private MobileJoystick _mobileJoystick;

    public override void _Ready()
    {
        CharacterSprite ??= GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        FightCameraTarget ??= GetNodeOrNull<CameraMoveFollow>("../FightCameraTarget");
        _mobileJoystick = GetNodeOrNull<MobileJoystick>("../MobileJoystick");
        _phantomCamera = GetNodeOrNull<Node2D>("../PhantomCamera2D")?.AsPhantomCamera2D();

        if (CharacterSprite == null || FightCameraTarget == null || _phantomCamera == null)
        {
            GD.PushError($"{Name} needs an AnimatedSprite2D, FightCameraTarget, and PhantomCamera2D.");
            return;
        }

        if (GameManager.Instance == null)
        {
            GD.PushError($"{Name} needs the GameManager autoload.");
            CharacterSprite.Hide();
            return;
        }

        GameManager.Instance.StateChanged += OnStateChanged;
        ApplyState(GameManager.Instance.CurrentState);
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
    }

    public override void _PhysicsProcess(double delta)
    {
        GameState state = GameManager.Instance?.CurrentState ?? GameState.Start;
        if (state != GameState.LiveLayer)
        {
            Velocity = Vector2.Zero;
            return;
        }

        Vector2 direction = _mobileJoystick?.IsTouching == true
            ? _mobileJoystick.Direction
            : Input.GetVector("move_left", "move_right", "move_up", "move_down");
        Velocity = direction * Speed;
        MoveAndSlide();
        UpdateAnimation();
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        if (currentState == GameState.FightLayer && previousState != GameState.Pause)
            FightCameraTarget.GlobalPosition = GlobalPosition;

        ApplyState(currentState);
    }

    private void ApplyState(GameState state)
    {
        // Physical world blockers only constrain the visible general in LiveLayer.
        if (state != GameState.Pause)
            CollisionMask = state == GameState.LiveLayer ? 1u << 1 : 0u;

        if (state != GameState.Pause && _phantomCamera != null)
            _phantomCamera.FollowTarget = state == GameState.FightLayer ? FightCameraTarget : this;

        if (CharacterSprite == null)
            return;

        if (state == GameState.LiveLayer)
        {
            CharacterSprite.Show();
            UpdateAnimation();
        }
        else if (state == GameState.Pause)
        {
            CharacterSprite.Visible = GameManager.Instance?.StateBeforePause == GameState.LiveLayer;
        }
        else
        {
            CharacterSprite.Hide();
            CharacterSprite.Stop();
        }
    }

    private void UpdateAnimation()
    {
        if (Velocity.X < -0.01f)
            CharacterSprite.FlipH = true;
        else if (Velocity.X > 0.01f)
            CharacterSprite.FlipH = false;

        StringName animation = Velocity.LengthSquared() > 0.01f
            ? WalkAnimation
            : IdleAnimation;

        if (CharacterSprite.Animation != animation || !CharacterSprite.IsPlaying())
            CharacterSprite.Play(animation);
    }
}

using System.Collections.Generic;
using Godot;

/// <summary>Deployed soldier: player commanded movement and automatic nearest-target attacks.</summary>
public partial class MilitaryUnit : Node2D
{
    [Export] public Military Stats { get; set; }
    public int CurrentHealth { get; private set; }
    public YongchangFortressMap FortressMap { get; set; }
    public bool IsSelected { get; private set; }
    public bool IsMoving => _pathIndex < _path.Count;

    private readonly List<Vector2> _path = new();
    private int _pathIndex;
    private float _attackCooldown;
    private bool _playingAttack;
    private AnimatedSprite2D _sprite;

    public override void _Ready()
    {
        if (Stats == null)
        {
            GD.PushError($"{Name} needs a Military resource.");
            return;
        }
        CurrentHealth = Mathf.Max(1, Stats.MaxHealth);
        _sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        if (_sprite != null)
            _sprite.AnimationFinished += OnAnimationFinished;
        PlayMovementAnimation();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Stats == null || GameManager.Instance?.CurrentState != GameState.FightLayer)
            return;
        float dt = (float)delta;
        _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);
        AdvanceMovement(dt);
        if (_attackCooldown <= 0f)
        {
            Enemy target = FindNearestEnemy();
            if (target != null)
            {
                target.TakeDamage(Stats.AttackDamage);
                _attackCooldown = Mathf.Max(0.05f, Stats.AttackInterval);
                PlayAttackAnimation();
            }
        }
    }

    public bool HitTest(Vector2 worldPosition) =>
        GlobalPosition.DistanceSquaredTo(worldPosition) <= 70f * 70f;

    public bool IsWithinMoveRange(Vector2 worldPosition) =>
        Stats != null && GlobalPosition.DistanceSquaredTo(worldPosition) <=
        Stats.MoveRange * Stats.MoveRange;

    public bool CommandMove(Vector2 destination)
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer ||
            !IsWithinMoveRange(destination) || FortressMap == null ||
            !FortressMap.TryPlanMove(this, destination, out List<Vector2> path))
            return false;
        _path.Clear();
        _path.AddRange(path);
        _pathIndex = 0;
        PlayMovementAnimation();
        return true;
    }

    public void SetSelected(bool selected)
    {
        IsSelected = selected;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!IsSelected || Stats == null)
            return;
        DrawCircle(Vector2.Zero, Stats.MoveRange, new Color(0.22f, 0.76f, 0.91f, 0.08f));
        DrawArc(Vector2.Zero, Stats.MoveRange, 0, Mathf.Tau, 96,
            new Color(0.22f, 0.82f, 1f, 0.9f), 4f, true);
        DrawCircle(Vector2.Zero, Stats.AttackRange, new Color(0.95f, 0.29f, 0.24f, 0.12f));
        DrawArc(Vector2.Zero, Stats.AttackRange, 0, Mathf.Tau, 96,
            new Color(1f, 0.34f, 0.27f, 0.95f), 4f, true);
    }

    public void TakeDamage(float damage)
    {
        if (damage <= 0 || CurrentHealth <= 0)
            return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.CeilToInt(damage));
        if (CurrentHealth == 0)
            QueueFree();
    }

    private void AdvanceMovement(float dt)
    {
        if (!IsMoving)
            return;
        float remaining = Mathf.Max(0f, Stats.MoveSpeed) * dt;
        while (remaining > 0f && IsMoving)
        {
            Vector2 next = _path[_pathIndex];
            float horizontalDirection = next.X - GlobalPosition.X;
            if (_sprite != null && Mathf.Abs(horizontalDirection) > 0.01f)
                _sprite.FlipH = horizontalDirection < 0f;
            float distance = GlobalPosition.DistanceTo(next);
            Vector2 stepEnd = GlobalPosition.MoveToward(next, Mathf.Min(remaining, distance));
            if (FortressMap != null && !FortressMap.HasClearPath(GlobalPosition, stepEnd))
            {
                FortressMap.StopSoldierMovement(this);
                _path.Clear();
                _pathIndex = 0;
                PlayMovementAnimation();
                return;
            }
            if (distance <= remaining)
            {
                GlobalPosition = next;
                remaining -= distance;
                _pathIndex++;
            }
            else
            {
                GlobalPosition = GlobalPosition.MoveToward(next, remaining);
                remaining = 0f;
            }
        }
        PlayMovementAnimation();
    }

    private Enemy FindNearestEnemy()
    {
        Enemy nearest = null;
        float bestDistance = Stats.AttackRange * Stats.AttackRange;
        foreach (Node candidate in GetTree().GetNodesInGroup("enemies"))
        {
            if (candidate is not Enemy enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.CurrentHealth <= 0)
                continue;
            float distance = GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition);
            if (distance > bestDistance)
                continue;
            nearest = enemy;
            bestDistance = distance;
        }
        return nearest;
    }

    private void PlayAttackAnimation()
    {
        if (_sprite?.SpriteFrames?.HasAnimation("Attack") != true)
            return;
        _playingAttack = true;
        _sprite.Play("Attack");
    }

    private void OnAnimationFinished()
    {
        if (!_playingAttack)
            return;
        _playingAttack = false;
        PlayMovementAnimation();
    }

    private void PlayMovementAnimation()
    {
        if (_playingAttack || _sprite?.SpriteFrames == null)
            return;
        string animation = IsMoving && _sprite.SpriteFrames.HasAnimation("Move") ? "Move" : "Idle";
        if (_sprite.SpriteFrames.HasAnimation(animation) && _sprite.Animation != animation)
            _sprite.Play(animation);
    }
}

using Godot;

/// <summary>Combat target for Military units and later enemy behavior.</summary>
public partial class Enemy : Node2D
{
    [Export] public EnemyData Data { get; set; }
    public AttackRouteConfig Route { get; set; }
    public bool IsInsideFortress { get; set; }
    public bool IsOnBridge { get; set; }
    public MilitaryUnit BlockingSoldier { get; set; }
    public int CurrentHealth { get; private set; }
    private UnitHealthBar _healthBar;
    private AnimatedSprite2D _sprite;
    private string _locomotionAnimation = "Idle";
    private bool _playingAttack;
    private float _hitSlowFraction;
    private float _hitSlowRemaining;

    public float MovementSpeedMultiplier
    {
        get
        {
            float strongestSlow = _hitSlowRemaining > 0f ? _hitSlowFraction : 0f;
            foreach (Node node in GetTree().GetNodesInGroup("friendly_combat_units"))
            {
                if (node is not MilitaryUnit soldier || soldier.CurrentHealth <= 0 ||
                    soldier.Stats?.SlowAuraFraction <= 0f ||
                    soldier.GlobalPosition.DistanceSquaredTo(GlobalPosition) >
                    Mathf.Pow(soldier.Stats.SlowAuraRadiusDesignUnits *
                        CombatDamage.DesignUnitWorldPixels, 2f))
                    continue;
                strongestSlow = Mathf.Max(strongestSlow, soldier.Stats.SlowAuraFraction);
            }
            return 1f - Mathf.Clamp(strongestSlow, 0f, 0.95f);
        }
    }

    public void ApplySlow(float fraction, float seconds)
    {
        if (fraction <= 0f || seconds <= 0f)
            return;
        _hitSlowFraction = Mathf.Max(_hitSlowFraction, Mathf.Clamp(fraction, 0f, 0.95f));
        _hitSlowRemaining = Mathf.Max(_hitSlowRemaining, seconds);
    }

    public override void _PhysicsProcess(double delta)
    {
        _hitSlowRemaining = Mathf.Max(0f, _hitSlowRemaining - (float)delta);
        if (_hitSlowRemaining <= 0f)
            _hitSlowFraction = 0f;
    }

    public override void _Ready()
    {
        CurrentHealth = Mathf.Max(1, Data?.MaxHealth ?? 100);
        _healthBar = GetNodeOrNull<UnitHealthBar>("UnitHealthBar");
        _healthBar?.SetHealth(CurrentHealth, Data?.MaxHealth ?? 100);
        AddToGroup("enemies");
        _sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        if (_sprite == null)
            return;
        _sprite.AnimationFinished += OnAnimationFinished;
        if (_sprite.SpriteFrames?.HasAnimation("Idle") == true)
            _sprite.Play("Idle");
    }

    public void SetMovementVisual(bool moving, bool facingLeft)
    {
        _locomotionAnimation = moving ? "Move" : "Idle";
        if (_sprite == null)
            return;
        _sprite.FlipH = facingLeft;
        if (!_playingAttack && _sprite.SpriteFrames?.HasAnimation(_locomotionAnimation) == true)
            _sprite.Play(_locomotionAnimation);
    }

    public void PlayAttackVisual()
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
        if (_sprite?.SpriteFrames?.HasAnimation(_locomotionAnimation) == true)
            _sprite.Play(_locomotionAnimation);
    }

    public void TakeDamage(float damage)
    {
        if (damage <= 0 || CurrentHealth <= 0)
            return;
        CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.CeilToInt(damage));
        _healthBar?.SetHealth(CurrentHealth, Data?.MaxHealth ?? 100);
        if (CurrentHealth == 0)
            QueueFree();
    }

    public void TakeAttack(float attack, CombatDamageType type = CombatDamageType.Normal,
        bool secondaryTarget = false, float gunArmorPenetration = CombatDamage.DefaultGunArmorPenetration)
    {
        if (Data == null)
            return;
        float adjustedAttack = type == CombatDamageType.Gun
            ? attack * Data.GunDamageMultiplier : attack;
        TakeDamage(CombatDamage.Calculate(adjustedAttack, Data.Armor, Data.IsIronArmored,
            type, secondaryTarget, gunArmorPenetration: gunArmorPenetration));
    }
}

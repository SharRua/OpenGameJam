using System.Collections.Generic;
using Godot;

public partial class Tower : Building
{
    public TowerData TowerStats => Data as TowerData;
    public float BaseDamage => TowerStats?.Damage ?? 0f;
    public float AttackInterval => TowerStats?.AttackInterval ?? 0f;
    public float AttackRangeRadius => TowerStats == null ? 0f :
        TowerStats.AttackRangeDesignUnits > 0f
            ? TowerStats.AttackRangeDesignUnits * CombatDamage.DesignUnitWorldPixels
            : TowerStats.AttackRangeRadius;
    public float AttackAreaRadius => TowerStats == null ? 0f :
        TowerStats.SplashRadiusDesignUnits > 0f
            ? TowerStats.SplashRadiusDesignUnits * CombatDamage.DesignUnitWorldPixels
            : TowerStats.AttackAreaRadius;
    public bool IsAttacking { get; private set; }
    public int ShotsFired { get; private set; }

    private readonly List<Enemy> _targetsInArea = new();
    private AnimatedSprite2D _sprite;
    private UnitHealthBar _healthBar;
    private float _attackCooldown;
    private bool _playingAttackAnimation;
    private bool _hasManualAttackArea;
    private BattleLevelDefinition _level;
    private YongchangFortressMap _fortressMap;

    public void DealDamageTo(Enemy enemy, bool secondaryTarget = false)
    {
        if (TowerStats == null || !GodotObject.IsInstanceValid(enemy) || enemy.CurrentHealth <= 0)
            return;
        float armorPenetration = TowerStats is BirdGunData gun
            ? gun.ArmorPenetration : CombatDamage.DefaultGunArmorPenetration;
        enemy.TakeAttack(TowerStats.Damage, TowerStats.DamageType,
            secondaryTarget, armorPenetration);
    }

    public void TakeAttack(float attack, CombatDamageType type = CombatDamageType.Normal,
        bool secondaryTarget = false, bool ranged = false)
    {
        if (TowerStats == null)
            return;
        float damage = CombatDamage.Calculate(attack, TowerStats.Armor, false,
            type, secondaryTarget, ranged);
        TakeDamage(Mathf.CeilToInt(damage));
    }
    [Export] public CollisionShape2D AttackRange { get; set; }
    [Export] public CollisionShape2D AttackArea { get; set; }

    private bool _isSettingAttackArea;
    private Vector2 _positionBeforeSetting;

    public Vector2 SavedAttackAreaPosition { get; private set; }

    public override void _Ready()
    {
        if (TowerStats == null)
        {
            GD.PushError($"{Name} needs a TowerData resource.");
            return;
        }

        base._Ready();
        AddToGroup("friendly_combat_units");
        _healthBar = GetNodeOrNull<UnitHealthBar>("UnitHealthBar");
        _healthBar?.SetHealth(Health, MaxHealth);
        HealthChanged += OnHealthChanged;
        AttackRange ??= GetNodeOrNull<CollisionShape2D>("Range/Attack range");
        AttackArea ??= GetNodeOrNull<CollisionShape2D>("Range/Attack Area");
        UpdateAttackRange();

        if (AttackArea != null)
            SavedAttackAreaPosition = AttackArea.Position;

        _sprite = GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        if (_sprite != null)
            _sprite.AnimationFinished += OnAnimationFinished;
        _level = GetNodeOrNull<BattleLevelDefinition>("../../BattleLevel");
        _fortressMap = GetNodeOrNull<YongchangFortressMap>("../../YongchangFortressMap");
    }

    private void OnHealthChanged(int currentHealth, int maxHealth) =>
        _healthBar?.SetHealth(currentHealth, maxHealth);

    public override void _PhysicsProcess(double delta)
    {
        if (TowerStats == null || TowerStats.Damage <= 0f ||
            GameManager.Instance?.CurrentState != GameState.FightLayer)
        {
            StopAttacking();
            return;
        }

        if (TowerStats is TigerCannonData cannon &&
            ShotsFired >= cannon.ShotsPerBattle)
        {
            StopAttacking();
            return;
        }

        if (TryAttackBridge((float)delta))
            return;

        Enemy primaryTarget = TowerStats.AutoTargetInRange && !_hasManualAttackArea
            ? FindTargetsInRange()
            : FindTargetsInAttackArea();
        if (primaryTarget == null)
        {
            StopAttacking();
            return;
        }

        IsAttacking = true;
        _attackCooldown = Mathf.Max(0f, _attackCooldown - (float)delta);
        if (_attackCooldown > 0f)
            return;

        foreach (Enemy enemy in _targetsInArea)
            DealDamageTo(enemy, secondaryTarget: enemy != primaryTarget);

        if (TowerStats is TigerCannonData)
            ShotsFired++;
        _attackCooldown = Mathf.Max(0.05f, AttackInterval);
        PlayAttackAnimation();
    }

    private bool TryAttackBridge(float delta)
    {
        if (TowerStats is not TigerCannonData cannon ||
            _level?.Config?.ChapterNumber != 5 ||
            _fortressMap?.GetTowerPlacementLane(GlobalPosition) != TowerPlacementLane.East)
            return false;
        WaterCrossing bridge = GetNodeOrNull<WaterCrossing>("../../WaterCrossings/EastBridge");
        if (bridge == null || !bridge.IsBuilt || bridge.IsDestroyed ||
            bridge.Route?.WorldWaypoints.Count < 2)
            return false;
        Vector2 bridgeCenter = (bridge.Route.WorldWaypoints[0] +
                                bridge.Route.WorldWaypoints[1]) / 2f;
        if (GlobalPosition.DistanceSquaredTo(bridgeCenter) >
            AttackRangeRadius * AttackRangeRadius)
            return false;
        IsAttacking = true;
        _attackCooldown = Mathf.Max(0f, _attackCooldown - delta);
        if (_attackCooldown <= 0f &&
            bridge.TakeCannonHit(cannon.Damage * cannon.BridgeShipDamageMultiplier))
        {
            ShotsFired++;
            _attackCooldown = Mathf.Max(0.05f, AttackInterval);
            PlayAttackAnimation();
        }
        return true;
    }

    private Enemy FindTargetsInAttackArea()
    {
        _targetsInArea.Clear();
        if (AttackArea?.Shape is not CircleShape2D circle || AttackArea.Disabled)
            return null;

        Node2D areaParent = AttackArea.GetParent() as Node2D;
        if (areaParent == null)
            return null;

        // The preview shape follows the mouse; combat keeps using its last applied position.
        Vector2 center = areaParent.ToGlobal(SavedAttackAreaPosition);
        Vector2 previewOffset = AttackArea.GlobalPosition - center;
        float radiusSquared = circle.Radius * circle.Radius;
        float nearestDistance = float.PositiveInfinity;
        int bestPriority = -1;
        Enemy primary = null;
        foreach (Node candidate in GetTree().GetNodesInGroup("enemies"))
        {
            if (candidate is not Enemy enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.CurrentHealth <= 0 ||
                !CanTargetEnemy(enemy) ||
                AttackArea.ToLocal(enemy.GlobalPosition + previewOffset).LengthSquared() > radiusSquared)
                continue;

            _targetsInArea.Add(enemy);
            float distance = center.DistanceSquaredTo(enemy.GlobalPosition);
            int priority = TargetPriority(enemy);
            if (priority < bestPriority ||
                priority == bestPriority && distance >= nearestDistance)
                continue;
            bestPriority = priority;
            nearestDistance = distance;
            primary = enemy;
        }
        return primary;
    }

    private Enemy FindTargetsInRange()
    {
        _targetsInArea.Clear();
        if (AttackRange?.Shape is not CircleShape2D circle || AttackRange.Disabled)
            return null;

        float rangeSquared = circle.Radius * circle.Radius;
        float nearestDistance = float.PositiveInfinity;
        int bestPriority = -1;
        Enemy primary = null;
        foreach (Node candidate in GetTree().GetNodesInGroup("enemies"))
        {
            if (candidate is not Enemy enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.CurrentHealth <= 0 ||
                !CanTargetEnemy(enemy) ||
                AttackRange.ToLocal(enemy.GlobalPosition).LengthSquared() > rangeSquared)
                continue;
            float distance = GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition);
            int priority = TargetPriority(enemy);
            if (priority < bestPriority ||
                priority == bestPriority && distance >= nearestDistance)
                continue;
            bestPriority = priority;
            nearestDistance = distance;
            primary = enemy;
        }
        if (primary == null)
            return null;

        float splashSquared = AttackAreaRadius * AttackAreaRadius;
        foreach (Node candidate in GetTree().GetNodesInGroup("enemies"))
            if (candidate is Enemy enemy && GodotObject.IsInstanceValid(enemy) &&
                enemy.CurrentHealth > 0 && CanTargetEnemy(enemy) &&
                enemy.GlobalPosition.DistanceSquaredTo(primary.GlobalPosition) <= splashSquared)
                _targetsInArea.Add(enemy);
        return primary;
    }

    private bool CanTargetEnemy(Enemy enemy)
    {
        if (_level?.Config?.ChapterNumber != 5)
            return true;
        TowerPlacementLane lane = _fortressMap?.GetTowerPlacementLane(GlobalPosition)
            ?? TowerPlacementLane.None;
        if (enemy.IsOnBridge)
            return false;
        return lane switch
        {
            TowerPlacementLane.Main => !enemy.IsInsideFortress &&
                enemy.Route?.Direction == AttackDirection.South,
            TowerPlacementLane.East => !enemy.IsInsideFortress &&
                enemy.Route?.Direction == AttackDirection.East,
            TowerPlacementLane.Heart => enemy.IsInsideFortress,
            TowerPlacementLane.Ground => true,
            _ => false
        };
    }

    private int TargetPriority(Enemy enemy) =>
        TowerStats is BirdGunData &&
        (enemy.Data?.IgnoresUnits == true || enemy.Data?.IsIronArmored == true) ? 1 : 0;

    private void StopAttacking()
    {
        IsAttacking = false;
        _attackCooldown = 0f;
        _targetsInArea.Clear();
    }

    private void PlayAttackAnimation()
    {
        if (_sprite?.SpriteFrames?.HasAnimation("Attack") != true)
            return;
        _playingAttackAnimation = true;
        _sprite.Play("Attack");
    }

    private void OnAnimationFinished()
    {
        if (!_playingAttackAnimation)
            return;
        _playingAttackAnimation = false;
        if (_sprite?.SpriteFrames?.HasAnimation("Idle") == true)
            _sprite.Play("Idle");
    }

    private void UpdateAttackRange()
    {
        if (AttackRange == null || AttackArea == null)
        {
            GD.PushWarning($"{Name} needs both attack collision shapes.");
            return;
        }

        if (AttackRange.Shape is not CircleShape2D rangeCircle ||
            AttackArea.Shape is not CircleShape2D areaCircle)
        {
            GD.PushWarning($"{Name} needs two CircleShape2D resources.");
            return;
        }

        // Give each tower its own shape resource so later upgrades do not alter other towers.
        var rangeCopy = (CircleShape2D)rangeCircle.Duplicate();
        rangeCopy.Radius = Mathf.Max(1f, AttackRangeRadius);
        AttackRange.Shape = rangeCopy;
        AttackRange.Scale = Vector2.One;

        var areaCopy = (CircleShape2D)areaCircle.Duplicate();
        areaCopy.Radius = Mathf.Max(1f, AttackAreaRadius);
        AttackArea.Shape = areaCopy;
        AttackArea.Scale = Vector2.One;
    }

    public bool BeginAttackAreaSetting()
    {
        if (AttackRange?.Shape is not CircleShape2D ||
            AttackArea?.Shape is not CircleShape2D)
            return false;

        _positionBeforeSetting = AttackArea.Position;
        _isSettingAttackArea = true;
        QueueRedraw();
        return true;
    }

    public void PreviewAttackArea(Vector2 mouseWorldPosition)
    {
        if (!_isSettingAttackArea || AttackRange?.Shape is not CircleShape2D circle)
            return;

        Node2D rangeNode = AttackRange.GetParent() as Node2D;
        if (rangeNode == null)
            return;

        Vector2 mouseInRange = rangeNode.ToLocal(mouseWorldPosition);
        Vector2 offset = mouseInRange - AttackRange.Position;
        float maxDistance = circle.Radius * Mathf.Abs(AttackRange.Scale.X);
        AttackArea.Position = AttackRange.Position + offset.LimitLength(maxDistance);
        QueueRedraw();
    }

    public void ApplyAttackAreaSetting()
    {
        if (!_isSettingAttackArea)
            return;

        SavedAttackAreaPosition = AttackArea.Position;
        _hasManualAttackArea = true;
        _isSettingAttackArea = false;
        QueueRedraw();
    }

    public void UseAutomaticTargeting()
    {
        _hasManualAttackArea = false;
        _isSettingAttackArea = false;
        QueueRedraw();
    }

    public void CancelAttackAreaSetting()
    {
        if (!_isSettingAttackArea)
            return;

        AttackArea.Position = _positionBeforeSetting;
        _isSettingAttackArea = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_isSettingAttackArea ||
            AttackRange?.Shape is not CircleShape2D ||
            AttackArea?.Shape is not CircleShape2D)
            return;

        Vector2 rangeCenter = ToLocal(AttackRange.GlobalPosition);
        float rangeRadius = GetDrawRadius(AttackRange);
        Vector2 areaCenter = ToLocal(AttackArea.GlobalPosition);
        float areaRadius = GetDrawRadius(AttackArea);

        DrawArc(rangeCenter, rangeRadius, 0f, Mathf.Tau, 96,
            new Color(0.2f, 0.9f, 0.3f, 0.95f), 3f, true);
        DrawCircle(areaCenter, areaRadius,
            new Color(1f, 0.6f, 0.1f, 0.18f));
        DrawArc(areaCenter, areaRadius, 0f, Mathf.Tau, 64,
            new Color(1f, 0.6f, 0.1f, 0.95f), 2f, true);
    }

    private float GetDrawRadius(CollisionShape2D collisionShape)
    {
        var circle = (CircleShape2D)collisionShape.Shape;
        Vector2 center = ToLocal(collisionShape.GlobalPosition);
        Vector2 edge = ToLocal(collisionShape.ToGlobal(new Vector2(circle.Radius, 0f)));
        return center.DistanceTo(edge);
    }
}

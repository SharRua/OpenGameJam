using Godot;

/// <summary>Water-route enemies wait at the bank unless they can wade or a builder completes the bridge.</summary>
public partial class WaterRouteAI : Node
{
    public AttackRouteConfig Route { get; set; }
    public WaterCrossing Crossing { get; set; }
    public Headquarters Headquarters { get; set; }
    public Node2D SoldiersRoot { get; set; }
    public float LaneOffsetY { get; set; }
    public bool RetreatIfBuilderDies { get; set; }
    public float BridgeBuildSeconds { get; set; } = 3f;
    public float BridgeCrossingSeconds { get; set; }
    public bool CollapseKillsCrossers { get; set; }

    private Enemy _enemy;
    private int _waypointIndex;
    private float _attackCooldown;
    private float _bridgeBuildElapsed;
    private const float ArrivalDistance = 12f;
    private const float BlockCorridorHalfWidth = 54f;

    public override void _Ready()
    {
        _enemy = GetParent() as Enemy;
        if (_enemy?.Data == null || Crossing == null || Headquarters == null ||
            SoldiersRoot == null || Route?.WorldWaypoints == null ||
            Route.WorldWaypoints.Count < 3)
            GD.PushError("WaterRouteAI needs an enemy, crossing, headquarters, soldiers and route waypoints.");
    }

    public override void _ExitTree()
    {
        if (_enemy?.Data?.BuildsBridge == true && GodotObject.IsInstanceValid(Crossing))
            Crossing.MarkBuilderLost();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_enemy?.Data == null || _enemy.CurrentHealth <= 0 ||
            GameManager.Instance?.CurrentState != GameState.FightLayer ||
            !GodotObject.IsInstanceValid(Crossing) || Headquarters == null ||
            SoldiersRoot == null || Route?.WorldWaypoints == null ||
            Route.WorldWaypoints.Count < 3)
            return;

        bool fixedBridge = Route.Kind == AttackRouteKind.BridgeCrossing;
        float bridgeStartX = fixedBridge ? Route.WorldWaypoints[0].X : 0f;
        float bridgeEndX = fixedBridge ? Route.WorldWaypoints[1].X : 0f;
        _enemy.IsOnBridge = fixedBridge && _waypointIndex == 1 &&
            _enemy.GlobalPosition.X < bridgeStartX - 30f &&
            _enemy.GlobalPosition.X > bridgeEndX + 30f;
        if (fixedBridge && Crossing.IsDestroyed && _waypointIndex <= 1)
        {
            _enemy.BlockingSoldier = null;
            if (_enemy.GlobalPosition.X <= bridgeEndX + 30f)
                _waypointIndex = 2;
            else if (_enemy.IsOnBridge && CollapseKillsCrossers)
                _enemy.QueueFree();
            else
                _enemy.SetMovementVisual(false, false);
            if (_waypointIndex <= 1)
                return;
        }
        if (_waypointIndex >= 2 &&
            (Route.Direction == AttackDirection.East && _enemy.GlobalPosition.X <= 1780f ||
             Route.Direction == AttackDirection.West && _enemy.GlobalPosition.X >= -1780f))
            _enemy.IsInsideFortress = true;

        _attackCooldown = Mathf.Max(0f, _attackCooldown - (float)delta);
        Vector2 destination = GetWaypoint(_waypointIndex);

        if (_enemy.Data.IsRanged && (!fixedBridge || _enemy.IsInsideFortress) &&
            TryAttackRangedUnit())
        {
            _enemy.BlockingSoldier = null;
            return;
        }

        MilitaryUnit blocker = FindBlockingSoldier(destination);
        _enemy.BlockingSoldier = blocker;
        if (blocker != null)
        {
            _enemy.SetMovementVisual(false, blocker.GlobalPosition.X < _enemy.GlobalPosition.X);
            if (_enemy.Data.AttackDamage > 0f && _attackCooldown <= 0f)
            {
                blocker.TakeAttack(_enemy.Data.AttackDamage);
                _attackCooldown = Mathf.Max(0.05f, _enemy.Data.AttackInterval);
                _enemy.PlayAttackVisual();
            }
            return;
        }

        if (_enemy.GlobalPosition.DistanceTo(destination) > ArrivalDistance)
        {
            Vector2 direction = destination - _enemy.GlobalPosition;
            _enemy.SetMovementVisual(true, direction.X < -0.01f);
            float speed = Mathf.Max(0f, _enemy.Data.MoveSpeed) *
                CombatDamage.DesignUnitWorldPixels *
                Mathf.Max(0f, Route.MovementSpeedMultiplier) * _enemy.MovementSpeedMultiplier;
            if (fixedBridge && _waypointIndex == 1 && BridgeCrossingSeconds > 0f)
                speed = Route.WorldWaypoints[0].DistanceTo(Route.WorldWaypoints[1]) /
                    BridgeCrossingSeconds * _enemy.MovementSpeedMultiplier;
            _enemy.GlobalPosition = _enemy.GlobalPosition.MoveToward(destination, speed * (float)delta);
            return;
        }

        _enemy.SetMovementVisual(false, false);
        if (_waypointIndex == 0)
        {
            if (_enemy.Data.BuildsBridge)
            {
                _bridgeBuildElapsed += (float)delta;
                if (_bridgeBuildElapsed >= BridgeBuildSeconds)
                {
                    Crossing.Build();
                    _enemy.QueueFree();
                }
            }
            else if (_enemy.Data.CanWade || Crossing.IsBuilt)
                _waypointIndex++;
            else if (RetreatIfBuilderDies && Crossing.BuilderLost)
                _enemy.QueueFree();
            return;
        }

        if (_waypointIndex < Route.WorldWaypoints.Count - 1)
        {
            _waypointIndex++;
            return;
        }

        Headquarters.EnemyReached();
    }

    private Vector2 GetWaypoint(int index) =>
        Route.WorldWaypoints[index] + new Vector2(0f, LaneOffsetY);

    private MilitaryUnit FindBlockingSoldier(Vector2 destination)
    {
        Vector2 path = destination - _enemy.GlobalPosition;
        Vector2 forward = path.LengthSquared() > 0.01f
            ? path.Normalized()
            : Route.Direction == AttackDirection.East ? Vector2.Left : Vector2.Right;
        float range = Mathf.Max(0f, _enemy.Data.AttackRange) *
            CombatDamage.DesignUnitWorldPixels;
        MilitaryUnit nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (Node child in SoldiersRoot.GetChildren())
        {
            if (child is not MilitaryUnit soldier || soldier.CurrentHealth <= 0 ||
                !GodotObject.IsInstanceValid(soldier) || !soldier.CanBlockEnemy(_enemy))
                continue;
            Vector2 offset = soldier.GlobalPosition - _enemy.GlobalPosition;
            float ahead = offset.Dot(forward);
            float distance = offset.LengthSquared();
            if (ahead < -12f || ahead > range ||
                Mathf.Abs(offset.Cross(forward)) > BlockCorridorHalfWidth ||
                distance > range * range || distance >= nearestDistance)
                continue;
            nearest = soldier;
            nearestDistance = distance;
        }
        return nearest;
    }

    private bool TryAttackRangedUnit()
    {
        float range = Mathf.Max(0f, _enemy.Data.AttackRange) *
            CombatDamage.DesignUnitWorldPixels;
        Node2D target = null;
        float frontmostX = float.PositiveInfinity;
        float nearestDistance = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("friendly_combat_units"))
        {
            if (node is not Node2D unit || !GodotObject.IsInstanceValid(unit) ||
                unit is MilitaryUnit soldier && soldier.CurrentHealth <= 0 ||
                unit is Tower tower && tower.Health <= 0)
                continue;
            float distance = unit.GlobalPosition.DistanceSquaredTo(_enemy.GlobalPosition);
            if (distance > range * range ||
                unit.GlobalPosition.X > frontmostX ||
                Mathf.IsEqualApprox(unit.GlobalPosition.X, frontmostX) &&
                distance >= nearestDistance)
                continue;
            target = unit;
            frontmostX = unit.GlobalPosition.X;
            nearestDistance = distance;
        }
        if (target == null)
            return false;
        _enemy.SetMovementVisual(false, target.GlobalPosition.X < _enemy.GlobalPosition.X);
        if (_attackCooldown <= 0f)
        {
            if (target is MilitaryUnit soldier)
                soldier.TakeAttack(_enemy.Data.AttackDamage, ranged: true);
            else if (target is Tower tower)
                tower.TakeAttack(_enemy.Data.AttackDamage, ranged: true);
            _attackCooldown = Mathf.Max(0.05f, _enemy.Data.AttackInterval);
            _enemy.PlayAttackVisual();
        }
        return true;
    }
}

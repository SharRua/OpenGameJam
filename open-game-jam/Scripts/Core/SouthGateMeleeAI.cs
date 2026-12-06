using Godot;

/// <summary>First enemy route: south approach, gate breach, bridge, then headquarters.</summary>
public partial class SouthGateMeleeAI : Node
{
    public AttackRouteConfig Route { get; set; }
    public FortressGate Gate { get; set; }
    public Headquarters Headquarters { get; set; }
    public Node2D SoldiersRoot { get; set; }
    public float LaneOffsetX { get; set; }

    private Enemy _enemy;
    private int _waypointIndex;
    private float _unitAttackCooldown;
    private float _structureAttackCooldown;
    private const float ArrivalDistance = 12f;
    private const float BlockCorridorHalfWidth = 54f;

    public override void _Ready()
    {
        _enemy = GetParent() as Enemy;
        if (_enemy?.Data == null || Gate == null || Headquarters == null ||
            SoldiersRoot == null || Route?.WorldWaypoints == null ||
            Route.WorldWaypoints.Count < 2)
            GD.PushError("SouthGateMeleeAI needs an enemy, gate, headquarters, soldiers and route waypoints.");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_enemy?.Data == null || _enemy.CurrentHealth <= 0 ||
            GameManager.Instance?.CurrentState != GameState.FightLayer ||
            Route?.WorldWaypoints == null || Route.WorldWaypoints.Count < 2 ||
            Gate == null || Headquarters == null || SoldiersRoot == null)
            return;

        float dt = (float)delta;
        _unitAttackCooldown = Mathf.Max(0f, _unitAttackCooldown - dt);
        _structureAttackCooldown = Mathf.Max(0f, _structureAttackCooldown - dt);

        if (!Gate.IsDestroyed)
            _waypointIndex = 0;
        else if (_waypointIndex == 0)
            _waypointIndex = 1;

        Vector2 destination = _waypointIndex < Route.WorldWaypoints.Count
            ? GetWaypoint(_waypointIndex)
            : GetHeadquartersAttackPoint();
        if (Gate.IsDestroyed && _enemy.GlobalPosition.Y <=
            Route.WorldWaypoints[0].Y - ArrivalDistance)
            _enemy.IsInsideFortress = true;

        if (Gate.IsDestroyed && _enemy.Data.IgnoresUnits &&
            GetNodeOrNull<BattleLevelDefinition>("../../../BattleLevel")?.Config?.RemoveRamsOnGateBreak == true)
        {
            _enemy.BlockingSoldier = null;
            _enemy.QueueFree();
            return;
        }

        if (_enemy.Data.IsRanged && TryAttackRangedUnit())
        {
            _enemy.BlockingSoldier = null;
            return;
        }

        MilitaryUnit blocker = _enemy.Data.IgnoresUnits ? null : FindBlockingSoldier(destination);
        _enemy.BlockingSoldier = blocker;
        if (blocker != null)
        {
            _enemy.SetMovementVisual(false, blocker.GlobalPosition.X < _enemy.GlobalPosition.X);
            if (_unitAttackCooldown <= 0f)
            {
                blocker.TakeAttack(_enemy.Data.AttackDamage);
                _unitAttackCooldown = Mathf.Max(0.05f, _enemy.Data.AttackInterval);
                _enemy.PlayAttackVisual();
            }
            return;
        }

        if (_enemy.GlobalPosition.DistanceTo(destination) > ArrivalDistance)
        {
            MoveToward(destination, dt);
            return;
        }

        _enemy.SetMovementVisual(false, false);
        if (!Gate.IsDestroyed)
        {
            if (_enemy.Data.GateDamage > 0 && _structureAttackCooldown <= 0f)
            {
                Gate.TakeDamage(_enemy.Data.GateDamage);
                _structureAttackCooldown = Mathf.Max(0.05f, _enemy.Data.GateAttackInterval);
                _enemy.PlayAttackVisual();
            }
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
        Route.WorldWaypoints[index] + new Vector2(LaneOffsetX, 0f);

    private Vector2 GetHeadquartersAttackPoint() =>
        GetWaypoint(Route.WorldWaypoints.Count - 1);

    private void MoveToward(Vector2 destination, float dt)
    {
        Vector2 direction = destination - _enemy.GlobalPosition;
        _enemy.SetMovementVisual(true, direction.X < -0.01f);
        float worldSpeed = Mathf.Max(0f, _enemy.Data.MoveSpeed) *
            CombatDamage.DesignUnitWorldPixels *
            Mathf.Max(0f, Route.MovementSpeedMultiplier) * _enemy.MovementSpeedMultiplier;
        BattleLevelConfig config = GetNodeOrNull<BattleLevelDefinition>(
            "../../../BattleLevel")?.Config;
        if (Gate.IsDestroyed && config?.ChapterNumber == 5 &&
            config.BreachCorridorSeconds > 0f &&
            _enemy.GlobalPosition.Y <= Route.WorldWaypoints[0].Y + ArrivalDistance)
        {
            float corridorDistance = 0f;
            for (int i = 1; i < Route.WorldWaypoints.Count; i++)
                corridorDistance += Route.WorldWaypoints[i - 1].DistanceTo(Route.WorldWaypoints[i]);
            worldSpeed = corridorDistance / config.BreachCorridorSeconds *
                _enemy.MovementSpeedMultiplier;
        }
        _enemy.GlobalPosition = _enemy.GlobalPosition.MoveToward(destination, worldSpeed * dt);
    }

    private bool TryAttackRangedUnit()
    {
        float range = Mathf.Max(0f, _enemy.Data.AttackRange) *
            CombatDamage.DesignUnitWorldPixels;
        Node2D target = null;
        float frontmostY = float.NegativeInfinity;
        float nearestDistance = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("friendly_combat_units"))
        {
            if (node is not Node2D unit || !GodotObject.IsInstanceValid(unit) ||
                unit is MilitaryUnit soldier && soldier.CurrentHealth <= 0 ||
                unit is Tower tower && tower.Health <= 0)
                continue;
            float distance = unit.GlobalPosition.DistanceSquaredTo(_enemy.GlobalPosition);
            if (distance > range * range ||
                unit.GlobalPosition.Y < frontmostY ||
                Mathf.IsEqualApprox(unit.GlobalPosition.Y, frontmostY) && distance >= nearestDistance)
                continue;
            target = unit;
            frontmostY = unit.GlobalPosition.Y;
            nearestDistance = distance;
        }
        if (target == null)
            return false;

        _enemy.SetMovementVisual(false, target.GlobalPosition.X < _enemy.GlobalPosition.X);
        if (_unitAttackCooldown <= 0f)
        {
            if (target is MilitaryUnit soldier)
                soldier.TakeAttack(_enemy.Data.AttackDamage, ranged: true);
            else if (target is Tower tower)
                tower.TakeAttack(_enemy.Data.AttackDamage, ranged: true);
            _unitAttackCooldown = Mathf.Max(0.05f, _enemy.Data.AttackInterval);
            _enemy.PlayAttackVisual();
        }
        return true;
    }

    private MilitaryUnit FindBlockingSoldier(Vector2 destination)
    {
        Vector2 path = destination - _enemy.GlobalPosition;
        Vector2 forward = path.LengthSquared() > 0.01f
            ? path.Normalized() : Vector2.Up;
        float attackRange = Mathf.Max(0f, _enemy.Data.AttackRange) *
            CombatDamage.DesignUnitWorldPixels;
        float nearestDistance = float.PositiveInfinity;
        MilitaryUnit nearest = null;
        foreach (Node child in SoldiersRoot.GetChildren())
        {
            if (child is not MilitaryUnit soldier || soldier.CurrentHealth <= 0 ||
                !GodotObject.IsInstanceValid(soldier) || !soldier.CanBlockEnemy(_enemy))
                continue;
            Vector2 offset = soldier.GlobalPosition - _enemy.GlobalPosition;
            float ahead = offset.Dot(forward);
            float lateral = Mathf.Abs(offset.Cross(forward));
            float distance = offset.LengthSquared();
            if (ahead < -12f || ahead > attackRange ||
                lateral > BlockCorridorHalfWidth ||
                distance > attackRange * attackRange || distance >= nearestDistance)
                continue;
            nearest = soldier;
            nearestDistance = distance;
        }
        return nearest;
    }
}

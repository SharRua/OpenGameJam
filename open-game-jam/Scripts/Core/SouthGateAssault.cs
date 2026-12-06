using System.Collections.Generic;
using Godot;

/// <summary>Runs supported south-gate and water-route groups from authored waves.</summary>
public partial class SouthGateAssault : Node
{
    [Signal]
    public delegate void BattlePhaseChangedEventHandler(int phase, int waveNumber, int waveCount);

    private sealed class GroupProgress
    {
        public WaveEnemyGroupConfig Config;
        public int Spawned;
        public float Elapsed;
        public float NextSpawn;
    }

    private readonly List<GroupProgress> _groups = new();
    private readonly List<Enemy> _alive = new();
    private readonly Dictionary<string, WaterCrossing> _crossings = new();
    private BattleLevelDefinition _level;
    private FortressGate _gate;
    private Headquarters _headquarters;
    private Node2D _enemiesRoot;
    private Node2D _crossingsRoot;
    private Node2D _soldiersRoot;
    private int _waveIndex;
    private int _spawnOrdinal;
    private bool _unsupportedGroups;
    private bool _waveHasUnsupportedGroups;

    public BattlePhase Phase { get; private set; } = BattlePhase.Inactive;
    public int CurrentWaveNumber => _waveIndex + 1;
    public int TotalWaveCount => _level?.Config?.Waves.Count ?? 0;
    public int ChapterNumber => _level?.Config?.ChapterNumber ?? 1;
    public int LastGateHealth { get; private set; }
    public int LastGateMaxHealth { get; private set; }
    public bool IsDeploymentOpen =>
        GameManager.Instance?.CurrentState == GameState.FightLayer &&
        (Phase == BattlePhase.Preparation || Phase == BattlePhase.InterWave);

    public override void _Ready()
    {
        _level = GetNodeOrNull<BattleLevelDefinition>("../BattleLevel");
        _gate = GetNodeOrNull<FortressGate>("../SouthGate");
        _headquarters = GetNodeOrNull<Headquarters>("../Buildings/Headquarters");
        _enemiesRoot = GetNodeOrNull<Node2D>("../Enemies");
        _crossingsRoot = GetNodeOrNull<Node2D>("../WaterCrossings");
        _soldiersRoot = GetNodeOrNull<Node2D>("../YongchangFortressMap/Soldiers");
        if (_level?.Config == null || _gate == null || _headquarters == null ||
            _enemiesRoot == null || _crossingsRoot == null || _soldiersRoot == null)
        {
            GD.PushError("SouthGateAssault needs a battle level, gate, headquarters, enemies, crossings and soldiers.");
            return;
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.StateChanged += OnStateChanged;
            if (GameManager.Instance.CurrentState == GameState.FightLayer)
                BeginBattle();
        }
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Phase != BattlePhase.WaveActive ||
            GameManager.Instance?.CurrentState != GameState.FightLayer)
            return;

        foreach (GroupProgress group in _groups)
        {
            if (group.Config.Route.Kind == AttackRouteKind.BridgeCrossing &&
                _crossings.TryGetValue(group.Config.Route.RouteId, out WaterCrossing crossing) &&
                crossing.IsDestroyed)
            {
                group.Spawned = group.Config.Count;
                continue;
            }
            group.Elapsed += (float)delta;
            while (group.Spawned < group.Config.Count && group.Elapsed >= group.NextSpawn)
            {
                Spawn(group.Config);
                group.Spawned++;
                group.NextSpawn += group.Config.SpawnIntervalSeconds;
            }
        }

        _alive.RemoveAll(enemy => !GodotObject.IsInstanceValid(enemy) || enemy.CurrentHealth <= 0);
        foreach (GroupProgress group in _groups)
            if (group.Spawned < group.Config.Count)
                return;
        if (_alive.Exists(enemy =>
            enemy.Route?.Kind != AttackRouteKind.BridgeCrossing ||
            !GodotObject.IsInstanceValid(enemy) ||
            !_crossings.TryGetValue(enemy.Route.RouteId, out WaterCrossing bridge) ||
            !bridge.IsDestroyed ||
            enemy.GlobalPosition.X < enemy.Route.WorldWaypoints[0].X - 30f))
            return;
        if (_waveHasUnsupportedGroups)
            return;

        BattleLevelConfig config = _level.Config;
        if (_waveIndex + 1 < config.Waves.Count)
        {
            int reward = Mathf.Max(0, config.Waves[_waveIndex].ArmyPayOnClear);
            _headquarters.AddArmyPay(reward);
            _waveIndex++;
            SetPhase(BattlePhase.InterWave);
            return;
        }

        SetPhase(BattlePhase.Completed);
        if (!_unsupportedGroups)
            GameManager.Instance.CompleteCurrentBattle();
    }

    public bool StartNextWave()
    {
        if (!IsDeploymentOpen || _waveIndex >= TotalWaveCount)
            return false;
        StartWave();
        return true;
    }

    private void BeginBattle()
    {
        ClearBattleUnits();
        _headquarters.ResetBattleArmyPay();
        foreach (AttackRouteConfig route in _level.Config.Routes)
        {
            if (route == null || route.Kind is not
                (AttackRouteKind.WaterGate or AttackRouteKind.BridgeCrossing) ||
                !route.HasAuthoredPath ||
                route.WorldWaypoints.Count < 3 || string.IsNullOrEmpty(route.RouteId))
                continue;
            var crossing = new WaterCrossing
            {
                Name = route.RouteId,
                Route = route,
                MaxHealth = route.Kind == AttackRouteKind.BridgeCrossing
                    ? _level.Config.BridgeMaxHealth : 0
            };
            _crossingsRoot.AddChild(crossing);
            _crossings[route.RouteId] = crossing;
        }
        _gate.ResetGate();
        LastGateHealth = _gate.Health;
        LastGateMaxHealth = _gate.MaxHealth;
        _waveIndex = 0;
        _spawnOrdinal = 0;
        _unsupportedGroups = false;
        SetPhase(_level.Config.Waves.Count > 0
            ? BattlePhase.Preparation : BattlePhase.Inactive);
    }

    private void StartWave()
    {
        _groups.Clear();
        _waveHasUnsupportedGroups = false;
        BattleWaveConfig wave = _level.Config.Waves[_waveIndex];
        if (_level.Config.BridgeStartsBuilt)
            foreach (WaveEnemyGroupConfig group in wave.Groups)
                if (group?.Route?.Kind == AttackRouteKind.BridgeCrossing &&
                    _crossings.TryGetValue(group.Route.RouteId, out WaterCrossing bridge))
                    bridge.Build();
        foreach (WaveEnemyGroupConfig group in wave.Groups)
        {
            if (group?.RequiresBuiltBridge == true &&
                group.Route != null && _crossings.TryGetValue(group.Route.RouteId, out WaterCrossing bridge) &&
                !bridge.IsBuilt)
                continue;
            if (!IsSupported(group))
            {
                _unsupportedGroups = true;
                _waveHasUnsupportedGroups = true;
                continue;
            }
            _groups.Add(new GroupProgress
            {
                Config = group,
                NextSpawn = Mathf.Max(0f, group.StartDelaySeconds)
            });
        }
        SetPhase(BattlePhase.WaveActive);
    }

    private bool IsSupported(WaveEnemyGroupConfig group)
    {
        if (group?.Route == null || !group.Route.HasAuthoredPath ||
            group.EnemyType?.EnemyScene == null || group.EnemyType.Stats == null)
            return false;
        EnemyData data = group.EnemyType.Stats;
        if (group.Route.Kind is AttackRouteKind.WaterGate or AttackRouteKind.BridgeCrossing)
            return group.Route.WorldWaypoints.Count >= 3 &&
                _crossings.ContainsKey(group.Route.RouteId) &&
                (group.Route.Kind != AttackRouteKind.BridgeCrossing ||
                    _level.Config.BridgeMaxHealth > 0) &&
                !data.IgnoresUnits && (data.BuildsBridge || data.AttackDamage > 0f);
        return group.Route.Direction == AttackDirection.South &&
            group.Route.Kind == AttackRouteKind.LandGate &&
            group.Route.WorldWaypoints.Count >= 2 &&
            !data.BuildsBridge && data.GateDamage > 0 &&
            (data.IgnoresUnits || data.AttackDamage > 0f);
    }

    private void Spawn(WaveEnemyGroupConfig group)
    {
        Node instance = group.EnemyType.EnemyScene.Instantiate();
        if (instance is not Enemy enemy)
        {
            instance?.Free();
            GD.PushError("Wave enemy scene must have an Enemy root.");
            return;
        }
        enemy.Data = group.EnemyType.Stats;
        enemy.Route = group.Route;
        _enemiesRoot.AddChild(enemy);
        if (group.Route.Kind is AttackRouteKind.WaterGate or AttackRouteKind.BridgeCrossing)
        {
            float laneOffset = (_spawnOrdinal++ % 3 - 1) * 20f;
            enemy.GlobalPosition = group.Route.SpawnWorldPosition + new Vector2(0f, laneOffset);
            enemy.AddChild(new WaterRouteAI
            {
                Route = group.Route,
                Crossing = _crossings[group.Route.RouteId],
                Headquarters = _headquarters,
                SoldiersRoot = _soldiersRoot,
                LaneOffsetY = laneOffset,
                RetreatIfBuilderDies = group.RetreatIfBridgeBuilderDies,
                BridgeCrossingSeconds = _level.Config.BridgeCrossingSeconds,
                CollapseKillsCrossers = _level.Config.BridgeCollapseKillsCrossers
            });
        }
        else
        {
            float laneOffset = (_spawnOrdinal++ % 3 - 1) * 44f;
            enemy.GlobalPosition = group.Route.SpawnWorldPosition + new Vector2(laneOffset, 0f);
            enemy.AddChild(new SouthGateMeleeAI
            {
                Route = group.Route,
                Gate = _gate,
                Headquarters = _headquarters,
                SoldiersRoot = _soldiersRoot,
                LaneOffsetX = laneOffset
            });
        }
        _alive.Add(enemy);
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        if (currentState == GameState.FightLayer && previousState != GameState.Pause)
            BeginBattle();
        else if (currentState != GameState.Pause && currentState != GameState.FightLayer)
            EndBattle();
    }

    private void EndBattle()
    {
        if (Phase == BattlePhase.Inactive)
            return;
        LastGateHealth = _gate.Health;
        LastGateMaxHealth = _gate.MaxHealth;
        ClearBattleUnits();
        _gate.ResetGate();
        SetPhase(BattlePhase.Inactive);
    }

    private void ClearBattleUnits()
    {
        foreach (Node child in _enemiesRoot.GetChildren())
            if (child is Enemy)
                child.Free();
        _alive.Clear();
        _groups.Clear();
        GetNodeOrNull<BuildManager>("../BuildManager")?.ClearDeployedTowers();
        GetNodeOrNull<YongchangFortressMap>("../YongchangFortressMap")?.ClearDeployedSoldiers();
        foreach (Node child in _crossingsRoot.GetChildren())
            child.Free();
        _crossings.Clear();
    }

    private void SetPhase(BattlePhase phase)
    {
        Phase = phase;
        EmitSignal(SignalName.BattlePhaseChanged, (int)phase,
            CurrentWaveNumber, TotalWaveCount);
    }
}

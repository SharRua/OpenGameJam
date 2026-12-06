using System.Collections.Generic;
using Godot;

/// <summary>A single placed drum point that buffs nearby friendly soldiers.</summary>
public partial class BattleDrum : Node2D
{
    [Export(PropertyHint.Range, "1,10,1")] public int RadiusCells { get; set; } = 3;
    [Export] public int MoraleBonus { get; set; } = 20;
    [Export] public float AttackSpeedBonus { get; set; } = 0.2f;
    [Export] public float DurationSeconds { get; set; } = 8f;
    [Export] public float CooldownSeconds { get; set; } = 40f;

    public float ActiveSecondsRemaining { get; private set; }
    public float CooldownSecondsRemaining { get; private set; }
    public bool IsActive => ActiveSecondsRemaining > 0f;
    public int AffectedUnitCount => _affected.Count;

    private readonly HashSet<MilitaryUnit> _affected = new();
    private BuildGrid _grid;
    private Node _soldiersRoot;
    private Vector2 _center;
    private Vector2 _previewCenter;
    private bool _showPreview;

    private float Radius => Mathf.Max(1, RadiusCells) * (_grid?.CellSize ?? 256);

    public override void _Ready()
    {
        _grid = GetNodeOrNull<BuildGrid>("../BuildGrid");
        _soldiersRoot = GetNodeOrNull("../YongchangFortressMap/Soldiers");
        if (_grid == null || _soldiersRoot == null)
            GD.PushError("BattleDrum needs BuildGrid and the Soldiers node.");
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged += OnStateChanged;
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
        ClearBuffs();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer)
            return;

        float dt = (float)delta;
        CooldownSecondsRemaining = Mathf.Max(0f, CooldownSecondsRemaining - dt);
        if (!IsActive)
            return;

        ActiveSecondsRemaining = Mathf.Max(0f, ActiveSecondsRemaining - dt);
        if (IsActive)
            RefreshBuffs();
        else
        {
            ClearBuffs();
            QueueRedraw();
        }
    }

    public bool CanPlace(Vector2 worldPosition) =>
        _grid != null && _grid.IsInside(_grid.WorldToCell(worldPosition));

    public bool TryActivate(Vector2 worldPosition)
    {
        if (GameManager.Instance?.CurrentState != GameState.FightLayer ||
            IsActive || CooldownSecondsRemaining > 0f || !CanPlace(worldPosition))
            return false;

        _center = _grid.CellToWorldCenter(_grid.WorldToCell(worldPosition));
        ActiveSecondsRemaining = Mathf.Max(0.01f, DurationSeconds);
        CooldownSecondsRemaining = Mathf.Max(0f, CooldownSeconds);
        _showPreview = false;
        RefreshBuffs();
        QueueRedraw();
        return true;
    }

    public void SetPreview(Vector2 worldPosition, bool visible)
    {
        Vector2 center = visible && CanPlace(worldPosition)
            ? _grid.CellToWorldCenter(_grid.WorldToCell(worldPosition))
            : Vector2.Zero;
        bool show = visible && CanPlace(worldPosition);
        if (_showPreview == show && (!show || _previewCenter == center))
            return;
        _showPreview = show;
        _previewCenter = center;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (IsActive)
            DrawDrumCircle(_center, new Color(0.79f, 0.28f, 0.19f, 0.13f),
                new Color(0.94f, 0.58f, 0.33f, 0.9f));
        if (_showPreview)
            DrawDrumCircle(_previewCenter, new Color(0.96f, 0.72f, 0.30f, 0.12f),
                new Color(1f, 0.83f, 0.43f, 0.9f));
    }

    private void DrawDrumCircle(Vector2 worldCenter, Color fill, Color outline)
    {
        Vector2 localCenter = ToLocal(worldCenter);
        DrawCircle(localCenter, Radius, fill);
        DrawArc(localCenter, Radius, 0f, Mathf.Tau, 96, outline, 4f, true);
        DrawCircle(localCenter, 10f, outline);
    }

    private void RefreshBuffs()
    {
        if (_soldiersRoot == null)
            return;
        var inside = new HashSet<MilitaryUnit>();
        float radiusSquared = Radius * Radius;
        foreach (Node child in _soldiersRoot.GetChildren())
        {
            if (child is not MilitaryUnit soldier || soldier.CurrentHealth <= 0 ||
                soldier.GlobalPosition.DistanceSquaredTo(_center) > radiusSquared)
                continue;
            inside.Add(soldier);
            soldier.SetDrumBuff(true, MoraleBonus, 1f + Mathf.Max(0f, AttackSpeedBonus));
        }

        foreach (MilitaryUnit soldier in _affected)
            if (!inside.Contains(soldier) && GodotObject.IsInstanceValid(soldier))
                soldier.SetDrumBuff(false);
        _affected.Clear();
        _affected.UnionWith(inside);
    }

    private void ClearBuffs()
    {
        foreach (MilitaryUnit soldier in _affected)
            if (GodotObject.IsInstanceValid(soldier))
                soldier.SetDrumBuff(false);
        _affected.Clear();
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        if (currentState == GameState.FightLayer || currentState == GameState.Pause)
            return;
        ActiveSecondsRemaining = 0f;
        CooldownSecondsRemaining = 0f;
        _showPreview = false;
        ClearBuffs();
        QueueRedraw();
    }
}

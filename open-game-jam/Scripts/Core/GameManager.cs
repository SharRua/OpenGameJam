using Godot;

/// <summary>Owns the game's phase and restores the previous phase after a pause.</summary>
public partial class GameManager : Node
{
    [Signal]
    public delegate void StateChangedEventHandler(GameState previousState, GameState currentState);

    [Signal]
    public delegate void BattleFailedEventHandler();

    [Signal]
    public delegate void BattleCompletedEventHandler(int chapterNumber, int reputationLevel);

    public static GameManager Instance { get; private set; }

    public GameState CurrentState { get; private set; } = GameState.Start;
    public GameState StateBeforePause { get; private set; } = GameState.Start;
    public bool BattleHasFailed { get; private set; }
    public int ReputationLevel { get; private set; } = 1;
    public int SelectedChapter { get; private set; } = 1;

    public bool SelectChapter(int chapter)
    {
        if (chapter < 1 || chapter > BattleLevelDefinition.LastPlayableChapter ||
            chapter > ReputationLevel)
            return false;
        SelectedChapter = chapter;
        return true;
    }

    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _ExitTree()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool ChangeState(GameState nextState)
    {
        if (nextState == GameState.FightLayer && BattleHasFailed)
            return false;

        if (CurrentState == nextState)
            return false;

        if (nextState == GameState.Start || nextState == GameState.LiveLayer)
            BattleHasFailed = false;

        GameState previousState = CurrentState;
        if (nextState == GameState.Pause)
            StateBeforePause = previousState;

        CurrentState = nextState;
        GetTree().Paused = nextState == GameState.Pause;
        EmitSignal(SignalName.StateChanged, (int)previousState, (int)nextState);
        return true;
    }

    public bool EnterLiveLayer() => ChangeState(GameState.LiveLayer);
    public bool EnterFightLayer() => ChangeState(GameState.FightLayer);
    public bool ReturnToStart() => ChangeState(GameState.Start);
    public bool PauseGame() => ChangeState(GameState.Pause);

    public bool ResumeGame()
    {
        if (CurrentState != GameState.Pause || BattleHasFailed)
            return false;

        return ChangeState(StateBeforePause);
    }

    public bool FailBattle()
    {
        if (CurrentState != GameState.FightLayer || BattleHasFailed)
            return false;

        BattleHasFailed = true;
        PauseGame();
        EmitSignal(SignalName.BattleFailed);
        return true;
    }

    // Keep progression when the game scene is reloaded during this session.
    internal bool RecordCompletedChapter(int chapterNumber)
    {
        if (chapterNumber < 1 || chapterNumber > 7)
            return false;
        ReputationLevel = Mathf.Max(ReputationLevel, chapterNumber + 1);
        if (chapterNumber == SelectedChapter &&
            chapterNumber < BattleLevelDefinition.LastPlayableChapter)
            SelectedChapter = chapterNumber + 1;
        return true;
    }

    /// <summary>Call once the current level's victory conditions are met.</summary>
    public bool CompleteCurrentBattle()
    {
        if (CurrentState != GameState.FightLayer || BattleHasFailed)
            return false;

        Node scene = GetTree().CurrentScene;
        BattleLevelConfig config = scene?.GetNodeOrNull<BattleLevelDefinition>("BattleLevel")?.Config;
        Headquarters headquarters = scene?.GetNodeOrNull<Headquarters>("Buildings/Headquarters");
        if (config == null || !GodotObject.IsInstanceValid(headquarters) ||
            !headquarters.CompleteChapter(config.ChapterNumber))
        {
            GD.PushError("Battle completion needs a chapter 1-7 configuration and Headquarters.");
            return false;
        }

        int chapterNumber = config.ChapterNumber;
        int reputationLevel = headquarters.ReputationLevel;
        EnterLiveLayer();
        EmitSignal(SignalName.BattleCompleted, chapterNumber, reputationLevel);
        return true;
    }
}

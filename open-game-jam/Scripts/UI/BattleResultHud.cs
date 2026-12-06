using Godot;

/// <summary>Editable battle result overlay with retry and return actions.</summary>
public partial class BattleResultHud : CanvasLayer
{
    public bool IsVictory { get; private set; }

    private SouthGateAssault _assault;
    private BattleLevelDefinition _level;
    private Label _title;
    private Label _details;
    private Button _retry;
    private Button _nextChapter;
    private Button _returnCity;
    private Button _mainMenu;
    private int _completedChapter;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _assault = GetNodeOrNull<SouthGateAssault>("../SouthGateAssault");
        _level = GetNodeOrNull<BattleLevelDefinition>("../BattleLevel");
        _title = GetNode<Label>("Root/Center/Panel/Margin/Column/Title");
        _details = GetNode<Label>("Root/Center/Panel/Margin/Column/Details");
        _retry = GetNode<Button>("Root/Center/Panel/Margin/Column/Buttons/Retry");
        _nextChapter = GetNode<Button>("Root/Center/Panel/Margin/Column/Buttons/NextChapter");
        _returnCity = GetNode<Button>("Root/Center/Panel/Margin/Column/Buttons/ReturnCity");
        _mainMenu = GetNode<Button>("Root/Center/Panel/Margin/Column/Buttons/MainMenu");
        if (_assault == null || _level == null || GameManager.Instance == null)
        {
            GD.PushError("BattleResultHud needs SouthGateAssault and GameManager.");
            Hide();
            return;
        }

        _retry.Pressed += RetryBattle;
        _nextChapter.Pressed += NextChapter;
        _returnCity.Pressed += ReturnToCity;
        _mainMenu.Pressed += ReturnToMenu;
        GameManager.Instance.BattleCompleted += OnBattleCompleted;
        GameManager.Instance.BattleFailed += OnBattleFailed;
        Hide();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance == null)
            return;
        GameManager.Instance.BattleCompleted -= OnBattleCompleted;
        GameManager.Instance.BattleFailed -= OnBattleFailed;
    }

    private void OnBattleCompleted(int chapterNumber, int reputationLevel)
    {
        IsVictory = true;
        _completedChapter = chapterNumber;
        _title.Text = $"第 {chapterNumber} 关守城成功";
        _details.Text = $"声望升至 {reputationLevel} 级。城门剩余 " +
            $"{_assault.LastGateHealth}/{_assault.LastGateMaxHealth}。" +
            (chapterNumber < BattleLevelDefinition.LastPlayableChapter
                ? $"\n下一关：第 {chapterNumber + 1} 关。" : "\n当前已完成开放的全部关卡。");
        _nextChapter.Visible = chapterNumber < BattleLevelDefinition.LastPlayableChapter;
        Show();
        if (_nextChapter.Visible)
            _nextChapter.GrabFocus();
        else
            _returnCity.GrabFocus();
        GameManager.Instance.PauseGame();
    }

    private void OnBattleFailed()
    {
        IsVictory = false;
        _completedChapter = 0;
        _title.Text = "守城失败";
        _details.Text = "敌人抵达大本营。可以重新布阵再试一次。";
        _nextChapter.Visible = false;
        Show();
        _retry.GrabFocus();
    }

    public void RetryBattle()
    {
        StartChapter(IsVictory ? _completedChapter : _level.Config.ChapterNumber);
    }

    public void NextChapter()
    {
        if (!IsVictory || _completedChapter >= BattleLevelDefinition.LastPlayableChapter)
            return;
        StartChapter(_completedChapter + 1);
    }

    private void StartChapter(int chapter)
    {
        Hide();
        if (GameManager.Instance == null)
            return;
        GameManager.Instance.EnterLiveLayer();
        if (!GameManager.Instance.SelectChapter(chapter) || !_level.TrySelectChapter(chapter))
        {
            GD.PushError($"Could not select chapter {chapter}.");
            return;
        }
        if (!GameManager.Instance.EnterFightLayer())
            GD.PushError("Could not restart the battle.");
    }

    public void ReturnToCity()
    {
        Hide();
        GameManager.Instance?.EnterLiveLayer();
        if (GameManager.Instance != null)
            _level.TrySelectChapter(GameManager.Instance.SelectedChapter);
    }

    public void ReturnToMenu()
    {
        Hide();
        GameManager.Instance?.ReturnToStart();
        Error result = GetTree().ChangeSceneToFile("res://Scene/UI/MainMenu.tscn");
        if (result != Error.Ok)
            GD.PushError($"Could not return to the main menu: {result}");
    }
}

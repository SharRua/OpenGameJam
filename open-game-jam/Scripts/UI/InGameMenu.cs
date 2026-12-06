using Godot;

/// <summary>Pause menu shared by the city and battle layers.</summary>
public partial class InGameMenu : CanvasLayer
{
    private const string MainMenuScene = "res://Scene/UI/MainMenu.tscn";

    private Button _menuButton;
    private Control _overlay;
    private BattleLevelDefinition _level;
    private bool _isOpen;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _menuButton = GetNode<Button>("Root/MenuButton");
        _overlay = GetNode<Control>("Root/Overlay");
        _level = GetNodeOrNull<BattleLevelDefinition>("../BattleLevel");

        _menuButton.Pressed += OpenMenu;
        GetNode<Button>("Root/Overlay/Center/Panel/Margin/Column/Continue").Pressed += CloseMenu;
        GetNode<Button>("Root/Overlay/Center/Panel/Margin/Column/Restart").Pressed += RestartChapter;
        GetNode<Button>("Root/Overlay/Center/Panel/Margin/Column/ReturnHeadquarters").Pressed += ReturnToHeadquarters;
        GetNode<Button>("Root/Overlay/Center/Panel/Margin/Column/ReturnMainMenu").Pressed += ReturnToMainMenu;

        _overlay.Hide();
        if (GameManager.Instance == null)
        {
            GD.PushError("InGameMenu needs the GameManager autoload.");
            _menuButton.Hide();
            return;
        }

        GameManager.Instance.StateChanged += OnStateChanged;
        RefreshMenuButton();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.StateChanged -= OnStateChanged;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo ||
            key.Keycode != Key.Escape)
            return;

        if (_isOpen)
            CloseMenu();
        else
            OpenMenu();

        if (_isOpen || GameManager.Instance?.CurrentState is GameState.LiveLayer or GameState.FightLayer)
            GetViewport().SetInputAsHandled();
    }

    private void OnStateChanged(GameState previousState, GameState currentState)
    {
        if (_isOpen && currentState != GameState.Pause)
        {
            _isOpen = false;
            _overlay.Hide();
        }
        RefreshMenuButton();
    }

    private void RefreshMenuButton()
    {
        GameState state = GameManager.Instance?.CurrentState ?? GameState.Start;
        _menuButton.Visible = !_isOpen && state is GameState.LiveLayer or GameState.FightLayer;
    }

    private void OpenMenu()
    {
        GameManager manager = GameManager.Instance;
        if (_isOpen || manager == null ||
            manager.CurrentState is not (GameState.LiveLayer or GameState.FightLayer))
            return;

        _isOpen = true;
        if (!manager.PauseGame())
        {
            _isOpen = false;
            return;
        }

        _overlay.Show();
        RefreshMenuButton();
        GetNode<Button>("Root/Overlay/Center/Panel/Margin/Column/Continue").GrabFocus();
    }

    private void CloseMenu()
    {
        if (!_isOpen)
            return;

        _isOpen = false;
        _overlay.Hide();
        if (GameManager.Instance?.ResumeGame() != true)
            GD.PushError("Could not resume the game from the pause menu.");
        RefreshMenuButton();
    }

    private void RestartChapter()
    {
        GameManager manager = GameManager.Instance;
        int chapter = _level?.Config?.ChapterNumber ?? 0;
        if (!_isOpen || manager == null || _level == null || chapter == 0)
            return;

        // Leaving FightLayer clears its units; re-entering creates a fresh preparation phase.
        if (!manager.EnterLiveLayer() ||
            !manager.SelectChapter(chapter) || !_level.TrySelectChapter(chapter) ||
            !manager.EnterFightLayer())
        {
            GD.PushError($"Could not restart chapter {chapter}.");
        }
    }

    private void ReturnToHeadquarters()
    {
        if (!_isOpen)
            return;
        if (GameManager.Instance?.EnterLiveLayer() != true)
            GD.PushError("Could not return to the headquarters.");
    }

    private void ReturnToMainMenu()
    {
        if (!_isOpen || GameManager.Instance?.ReturnToStart() != true)
            return;

        Error result = GetTree().ChangeSceneToFile(MainMenuScene);
        if (result != Error.Ok)
            GD.PushError($"Could not return to the main menu: {result}");
    }
}

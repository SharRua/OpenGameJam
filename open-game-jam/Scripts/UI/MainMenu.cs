using Godot;

/// <summary>The game's entry screen. Settings remains a visible placeholder.</summary>
public partial class MainMenu : Control
{
    private const string GameScenePath = "res://Scene/main.tscn";

    public override void _Ready()
    {
        GameManager.Instance?.ReturnToStart();

        Button start = GetNode<Button>("Frame/Margin/Content/Menu/Buttons/StartButton");
        if (GameManager.Instance?.SelectedChapter > 1)
            start.Text = $"继续游戏（第 {GameManager.Instance.SelectedChapter} 关）";
        Button quit = GetNode<Button>("Frame/Margin/Content/Menu/Buttons/QuitButton");
        start.Pressed += StartGame;
        quit.Pressed += () => GetTree().Quit();
        start.GrabFocus();
    }

    private void StartGame()
    {
        PackedScene gameScene = GD.Load<PackedScene>(GameScenePath);
        if (gameScene == null || GameManager.Instance == null)
        {
            GD.PushError("Main menu could not load the game scene or GameManager.");
            return;
        }

        GameManager.Instance.EnterLiveLayer();
        Error result = GetTree().ChangeSceneToPacked(gameScene);
        if (result != Error.Ok)
        {
            GameManager.Instance.ReturnToStart();
            GD.PushError($"Could not enter the game scene: {result}");
        }
    }
}

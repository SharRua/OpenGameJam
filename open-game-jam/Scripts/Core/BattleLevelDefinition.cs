using Godot;

/// <summary>Exposes the selected battle configuration in the active game scene.</summary>
public partial class BattleLevelDefinition : Node
{
    public const int LastPlayableChapter = 5;
    [Export] public BattleLevelConfig Config { get; set; }

    public override void _EnterTree()
    {
        int chapter = GameManager.Instance?.SelectedChapter ?? 1;
        TrySelectChapter(chapter);
    }

    public bool TrySelectChapter(int chapter)
    {
        if (chapter < 1 || chapter > LastPlayableChapter)
            return false;

        BattleLevelConfig selected = GD.Load<BattleLevelConfig>(
            $"res://Resource/Levels/V56/Level{chapter:00}.tres");
        if (selected == null || selected.ChapterNumber != chapter)
        {
            GD.PushError($"Chapter {chapter} configuration is missing or mismatched.");
            return false;
        }
        if (!selected.Validate(out string error))
        {
            GD.PushError($"Chapter {chapter} configuration is invalid: {error}");
            return false;
        }
        Config = selected;
        return true;
    }

    public override void _Ready()
    {
        if (Config == null)
        {
            GD.PushError("BattleLevel needs a BattleLevelConfig resource.");
            return;
        }
        if (!Config.Validate(out string error))
            GD.PushError($"BattleLevel configuration is invalid: {error}");
    }
}

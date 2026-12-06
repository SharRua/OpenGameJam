using System;
using System.Collections.Generic;
using Godot;

/// <summary>Reads speaker|content lines and reveals each line in the dialogue panel.</summary>
public partial class DialogueController : CanvasLayer
{
    [Signal] public delegate void DialogueStartedEventHandler();
    [Signal] public delegate void DialogueFinishedEventHandler();

    [Export] public Godot.Collections.Array<DialogueSpeakerData> Speakers { get; set; } = new();
    [Export] public float CharactersPerSecond { get; set; } = 28f;
    [Export(PropertyHint.File, "*.txt")] public string SampleDialoguePath { get; set; } = "res://Dialogue/intro.txt";
    [Export] public bool EnableSampleHotkey { get; set; } = true;

    public bool IsDialogueOpen { get; private set; }

    private readonly List<DialogueLine> _lines = new();
    private Label _speakerLabel;
    private Label _contentLabel;
    private TextureRect _portrait;
    private int _lineIndex;
    private int _visibleCharacters;
    private float _revealProgress;
    private bool _wasTreePaused;

    private readonly record struct DialogueLine(string Speaker, string Content);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _speakerLabel = GetNode<Label>("Root/Panel/Margin/Columns/TextColumn/SpeakerName");
        _contentLabel = GetNode<Label>("Root/Panel/Margin/Columns/TextColumn/Content");
        _portrait = GetNode<TextureRect>("Root/Panel/Margin/Columns/Portrait");
        if (Speakers.Count == 0)
        {
            Speakers.Add(GD.Load<DialogueSpeakerData>("res://Resource/Dialogue/General.tres"));
            Speakers.Add(GD.Load<DialogueSpeakerData>("res://Resource/Dialogue/Enemy.tres"));
        }
        Hide();
    }

    public bool StartDialogue(string filePath)
    {
        if (IsDialogueOpen || string.IsNullOrWhiteSpace(filePath))
            return false;

        if (!FileAccess.FileExists(filePath))
        {
            GD.PushWarning($"Dialogue file not found: {filePath}");
            return false;
        }

        using FileAccess file = FileAccess.Open(filePath, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushWarning($"Could not open dialogue file: {filePath}");
            return false;
        }

        _lines.Clear();
        string[] rows = file.GetAsText().Split('\n');
        for (int i = 0; i < rows.Length; i++)
        {
            string row = rows[i].Trim();
            if (row.Length == 0 || row.StartsWith('#'))
                continue;

            int separator = row.IndexOf('|');
            if (separator <= 0 || separator == row.Length - 1)
            {
                GD.PushWarning($"Invalid dialogue line {i + 1} in {filePath}: expected 说话者|内容.");
                continue;
            }

            string speaker = row[..separator].Trim();
            string content = row[(separator + 1)..].Trim();
            if (speaker.Length == 0 || content.Length == 0)
            {
                GD.PushWarning($"Empty speaker or content on dialogue line {i + 1} in {filePath}.");
                continue;
            }

            _lines.Add(new DialogueLine(speaker, content));
        }

        if (_lines.Count == 0)
        {
            GD.PushWarning($"Dialogue file has no valid lines: {filePath}");
            return false;
        }

        IsDialogueOpen = true;
        _lineIndex = 0;
        _wasTreePaused = GetTree().Paused;
        GetTree().Paused = true;
        Show();
        ShowLine();
        EmitSignal(SignalName.DialogueStarted);
        return true;
    }

    public override void _Process(double delta)
    {
        if (!IsDialogueOpen || _visibleCharacters >= _contentLabel.Text.Length)
            return;

        _revealProgress += (float)delta * Mathf.Max(1f, CharactersPerSecond);
        _visibleCharacters = Mathf.Min(_contentLabel.Text.Length, Mathf.FloorToInt(_revealProgress));
        _contentLabel.VisibleCharacters = _visibleCharacters;
    }

    public override void _Input(InputEvent @event)
    {
        if (IsDialogueOpen && @event is InputEventMouseButton
            { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            Advance();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;

        if (IsDialogueOpen && key.Keycode == Key.Space)
        {
            Advance();
            GetViewport().SetInputAsHandled();
        }
        else if (!IsDialogueOpen && EnableSampleHotkey && key.Keycode == Key.F)
        {
            if (StartDialogue(SampleDialoguePath))
                GetViewport().SetInputAsHandled();
        }
    }

    private void Advance()
    {
        if (_visibleCharacters < _contentLabel.Text.Length)
        {
            _visibleCharacters = _contentLabel.Text.Length;
            _contentLabel.VisibleCharacters = -1;
            return;
        }

        _lineIndex++;
        if (_lineIndex < _lines.Count)
        {
            ShowLine();
            return;
        }

        IsDialogueOpen = false;
        Hide();
        _lines.Clear();
        RestorePauseState();
        EmitSignal(SignalName.DialogueFinished);
    }

    public override void _ExitTree()
    {
        if (IsDialogueOpen)
            RestorePauseState();
    }

    private void RestorePauseState()
    {
        if (!_wasTreePaused && GameManager.Instance?.CurrentState != GameState.Pause)
            GetTree().Paused = false;
    }

    private void ShowLine()
    {
        DialogueLine line = _lines[_lineIndex];
        _speakerLabel.Text = line.Speaker;
        _contentLabel.Text = line.Content;
        _contentLabel.VisibleCharacters = 0;
        _visibleCharacters = 0;
        _revealProgress = 0f;

        _portrait.Texture = null;
        foreach (DialogueSpeakerData speaker in Speakers)
        {
            if (speaker != null && string.Equals(speaker.SpeakerName, line.Speaker, StringComparison.Ordinal))
            {
                _portrait.Texture = speaker.Portrait;
                break;
            }
        }
    }
}

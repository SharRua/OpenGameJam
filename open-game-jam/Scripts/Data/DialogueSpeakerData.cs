using Godot;

[GlobalClass]
public partial class DialogueSpeakerData : Resource
{
    [Export] public string SpeakerName { get; set; } = "";
    [Export] public Texture2D Portrait { get; set; }
}

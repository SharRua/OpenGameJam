using Godot;

/// <summary>A reusable, scene-authored health bar for combat units.</summary>
public partial class UnitHealthBar : Node2D
{
    private ProgressBar _bar;

    public override void _Ready()
    {
        _bar = GetNode<ProgressBar>("ProgressBar");
        Position = GetPositionAboveVisual();
    }

    public void SetHealth(int currentHealth, int maxHealth)
    {
        if (_bar == null)
            return;

        _bar.MaxValue = Mathf.Max(1, maxHealth);
        _bar.Value = Mathf.Clamp(currentHealth, 0, maxHealth);
    }

    private Vector2 GetPositionAboveVisual()
    {
        Node2D owner = GetParent() as Node2D;
        AnimatedSprite2D animated = owner?.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
        if (animated?.SpriteFrames != null)
        {
            StringName animation = animated.SpriteFrames.HasAnimation("Idle")
                ? "Idle" : animated.Animation;
            Texture2D frame = animated.SpriteFrames.GetFrameCount(animation) > 0
                ? animated.SpriteFrames.GetFrameTexture(animation, 0) : null;
            if (frame != null)
                return new Vector2(animated.Position.X,
                    animated.Position.Y - frame.GetHeight() * Mathf.Abs(animated.Scale.Y) / 2f - 12f);
        }

        Sprite2D sprite = owner?.GetNodeOrNull<Sprite2D>("Sprite2D");
        if (sprite?.Texture != null)
            return new Vector2(sprite.Position.X,
                sprite.Position.Y - sprite.Texture.GetHeight() * Mathf.Abs(sprite.Scale.Y) / 2f - 12f);

        return new Vector2(0f, -60f);
    }
}

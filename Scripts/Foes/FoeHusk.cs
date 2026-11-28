using Godot;

/// <summary>
/// What a dead foe leaves in the picture: its sprite and its <see cref="AnimationPlayer"/>,
/// handed over by <c>BaseFoe.LeaveHusk</c>, playing the <c>death</c> clip once and fading out.
///
/// A foe is freed on the tick it dies (the arena's cap, the <c>enemy</c> group and every check
/// count on that), so nothing of the body can play a death. The husk is the answer that keeps
/// that rule: it is drawn and nothing else — no collision, no group, no cue, no state anyone
/// reads — and it frees itself. Presentation only (50-ART-AUDIO §2).
/// </summary>
public partial class FoeHusk : Node2D
{
    /// <summary>The clip a foe's scene must hold for it to leave a husk.</summary>
    public const string Clip = "death";

    private const float FadeSeconds = 0.25f;   // the last of the clip is spent fading
    private float _left;

    /// <summary>Take the dead foe's sprite and player. They keep their node names, so the
    /// clip's <c>Sprite2D:texture</c> track resolves under this node as it did under the foe.</summary>
    public void Adopt(Sprite2D sprite, AnimationPlayer anim)
    {
        AddChild(sprite);
        AddChild(anim);
        anim.SpeedScale = 1f;      // a foe killed mid hit-stop or mid stun had its frame held
        anim.Stop();
        anim.Play(Clip);
        _left = (float)anim.GetAnimation(Clip).Length;
    }

    public override void _Process(double delta)
    {
        _left -= (float)delta;
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(_left / FadeSeconds, 0f, 1f));
        if (_left <= 0f) QueueFree();
    }
}

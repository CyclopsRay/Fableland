namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>A local response to the ground-point crossing cue. Only the painted cane bends.
/// Reuse two short bursts so a second arrival leaves the first flight of leaves intact.</summary>
public partial class BambooRustleBehaviour : Node2D
{
    public const string Type = "bambooRustle";
    private const float Life = 2.15f;
    private const int Leaves = 12;
    private const string Folder = "res://Assets/Vfx/BambooMaze/";
    private static readonly StringName Age = "age", Impulse = "impulse", Contact = "contact";
    private static Shader _shader;
    private readonly MapBehaviourContext _ctx;
    private readonly SoftVolume _volume;
    private readonly Texture2D[] _textures = new Texture2D[4];
    private readonly Burst[] _bursts = { new(), new() };
    private ShaderMaterial _bend;
    private Sprite2D _sprite;
    private int _latest;
    public int Bursts { get; private set; }

    private sealed class Burst
    {
        public float Time = Life, Side, Phase;
        public Vector2 Origin;
    }

    public BambooRustleBehaviour(MapBehaviourContext ctx)
    {
        _ctx = ctx;
        _volume = ctx.Target(ColliderRoles.Soft)?.Node as SoftVolume;
        Name = ctx.Object.Id + "_rustle";
        ZIndex = 3;
    }

    public override void _Ready()
    {
        SetProcess(false);
        if (_volume == null || _ctx.ArtHost(GetTree()) is not Node2D host) return;
        foreach (Node child in host.GetChildren())
            if (child is Sprite2D sprite) { _sprite = sprite; break; }
        if (_sprite == null) return;
        for (int i = 0; i < _textures.Length; i++)
            _textures[i] = GD.Load<Texture2D>($"{Folder}leaf_{i}.png");
        _shader ??= new Shader { Code = BendShader };
        _bend = new ShaderMaterial { Shader = _shader };
        CueBus.Raised += OnCrossing;
    }

    public override void _ExitTree()
    {
        if (_bend != null) CueBus.Raised -= OnCrossing;
        if (IsInstanceValid(_sprite) && _sprite.Material == _bend) _sprite.Material = null;
    }

    private void OnCrossing(Cue cue)
    {
        if (cue.Action != "soft.enter" || cue.Owner != CueOwners.World || _bursts[_latest].Time < 0.28f) return;
        IReadOnlyList<SoftVolume> inside = cue.Source switch
        {
            CharacterController c => c.SoftVolumesInside,
            BaseFoe f => f.SoftVolumesInside,
            _ => null,
        };
        if (inside == null || !IsInstanceValid(_sprite)) return;
        for (int i = 0; i < inside.Count; i++)
        {
            if (inside[i] != _volume) continue;
            _latest = 1 - _latest;
            Burst burst = _bursts[_latest];
            burst.Time = 0f;
            burst.Phase = ++Bursts * 2.4f + _ctx.Object.X * 0.01f;
            burst.Side = Mathf.Abs(cue.Direction.X) > .05f ? Mathf.Sign(cue.Direction.X) : Mathf.Sign(Mathf.Cos(burst.Phase));
            Vector2 here = _sprite.ToLocal(cue.Position);
            float height = _sprite.Texture.GetHeight();
            burst.Origin = ToLocal(_sprite.ToGlobal(new Vector2(here.X, Mathf.Max(height * .08f, here.Y - Units.Px(2.6f)))));
            float push = Units.Px(.55f) * burst.Side * (_ctx.Object.FlipX ? -1 : 1);
            _bend.SetShaderParameter(Impulse, push / _sprite.Texture.GetWidth());
            _bend.SetShaderParameter(Contact, Mathf.Clamp(here.Y / height, 0f, 1f));
            _bend.SetShaderParameter(Age, 0f);
            _sprite.Material = _bend;
            SetProcess(true);
            return;
        }
    }

    public override void _Process(double delta)
    {
        foreach (Burst burst in _bursts) burst.Time += (float)delta;
        float age = _bursts[_latest].Time;
        if (age >= Life)
        {
            if (IsInstanceValid(_sprite)) _sprite.Material = null;
            SetProcess(false);
        }
        else _bend.SetShaderParameter(Age, age);
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (Burst burst in _bursts)
        {
            if (burst.Time >= Life) continue;
            for (int i = 0; i < Leaves; i++)
            {
                float t = burst.Time - .035f * i;
                if (t <= 0f) break;
                float p = burst.Phase + 2.4f * i;
                float flutter = p + (4.5f + .22f * i) * t;
                float spread = 1f - Mathf.Exp(-3.6f * t);
                float x = (.75f * burst.Side + 2.35f * Mathf.Sin(p)) * spread + .45f * Mathf.Cos(flutter);
                float y = .7f * Mathf.Cos(p) - (1f + Mathf.Sin(p)) * spread + 1.65f * t * t;
                Vector2 at = burst.Origin + new Vector2(Units.Px(x), Units.Px(y));
                var tex = _textures[i % _textures.Length];
                float size = Units.Px(.85f + .21f * Mathf.Cos(1.7f * p)) / tex.GetHeight();
                float alpha = Mathf.SmoothStep(0f, .08f, t) * Mathf.SmoothStep(0f, .65f, Life - burst.Time);
                DrawSetTransform(at, p + t * Mathf.Sin(p) + .9f * Mathf.Sin(flutter),
                    new Vector2(.6f + .4f * Mathf.Abs(Mathf.Cos(flutter)), 1) * size);
                DrawTexture(tex, -.5f * tex.GetSize(), new Color(1, 1, 1, alpha));
            }
        }
    }

    // Pad the quad for the travelling bend. Keep the stones at the root still.
    private const string BendShader = """
        shader_type canvas_item;
        uniform float age;
        uniform float impulse;
        uniform float contact;
        varying vec4 tint;
        void vertex() {
            tint = COLOR;
            float margin = (UV.x * 2.0 - 1.0) * abs(impulse);
            VERTEX.x += margin / TEXTURE_PIXEL_SIZE.x;
            UV.x += margin;
        }
        void fragment() {
            float dist = abs(UV.y - contact);
            float t = max(age - 0.32 * dist, 0.0);
            float rooted = 1.0 - smoothstep(0.75, 0.93, UV.y);
            float bend = sin(t * 13.0) * exp(-3.0 * t) * (1.0 - 0.45 * dist);
            vec2 uv = UV - vec2(impulse * rooted * bend, 0.0);
            COLOR = texture(TEXTURE, uv) * tint;
        }
        """;
}

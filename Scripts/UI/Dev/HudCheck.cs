using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Debug;

namespace Fableland.UI.Dev;

/// <summary>
/// The HUD's skill slots, headless (v0.16.11; the owner, 2026-12-04: "each character should have the
/// label for each skills. Right now we cannot see the skill label, and the CD number is also gone").
/// For every protagonist of the roster, on a bare stage with the real HUD:
///   * the Shift and E slots show that protagonist's own skill labels, under their keys;
///   * every label file obeys the owner's rule — black, greys and transparency only, no letters
///     (<see cref="SkillLabels.RuleProblems"/>) — and so does the generic E icon (it had SVG text,
///     which Godot does not draw: a blank disc);
///   * each skill pressed from rest: while the kit reports a cooldown running, its slot shows the
///     seconds left (rounded up) — and across the roster most slots do run one.
/// With <c>-- --shots=/abs/dir</c> in a window it saves the status cluster of each protagonist with
/// both cooldowns running, and a strip of all of them (<c>skill_slots.png</c>).
///
///     Godot --headless --path . res://Scenes/Dev/HudCheck.tscn      # exit 0 = clean
/// </summary>
public partial class HudCheck : Node
{
    private const float FloorY = 1200f;
    private readonly List<string> _problems = new();
    private readonly List<VirtualPad> _pads = new();
    private int _checks;
    private string _shots;
    private readonly List<(string Id, Image Cluster)> _clusters = new();
    private readonly List<(string Id, Image Cluster)> _resting = new();

    public override void _Process(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepProcess();
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (VirtualPad pad in _pads) pad.StepPhysics();
    }

    public override async void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=")) _shots = arg["--shots=".Length..].Trim('"');
        if (DisplayServer.GetName() == "headless") _shots = null;
        if (_shots != null) Directory.CreateDirectory(_shots);
        if (DebugManager.Instance != null) DebugManager.Instance.Visible = false;

        try
        {
            CheckLabelFiles();
            int ran = 0, shown = 0;
            foreach ((string id, string scene) in ProtagonistRoster.Entries)
            {
                (int r, int s) = await CheckFighter(id, scene);
                ran += r;
                shown += s;
            }
            Expect(ran >= 6, $"across the roster only {ran} of {2 * ProtagonistRoster.Entries.Length} skills started a cooldown from rest");
            Expect(shown == ran, $"{ran} cooldowns ran, {shown} showed their seconds on the HUD");
            GD.Print($"  hud      {ProtagonistRoster.Entries.Length} protagonists: their own labels on Shift and E; {shown} of {ran} running cooldowns show their seconds");
            if (_shots != null) SaveStrip();
        }
        catch (Exception e)
        {
            _problems.Add("the HUD check threw: " + e);
        }

        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0 ? $"HudCheck: OK ({_checks} checks)" : $"HudCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Every protagonist has both labels, and every label obeys the owner's rule.</summary>
    private void CheckLabelFiles()
    {
        foreach ((string id, _) in ProtagonistRoster.Entries)
            foreach (string slot in SkillLabels.Slots)
            {
                List<string> problems = SkillLabels.RuleProblemsOf(id, slot);
                Expect(problems.Count == 0, $"{id} {slot} label: {string.Join("; ", problems)}");
            }
        using Godot.FileAccess e = Godot.FileAccess.Open("res://Assets/Sprites/UI/icon_skill_e.svg", Godot.FileAccess.ModeFlags.Read);
        Expect(e != null && !e.GetAsText().Contains("<text", StringComparison.Ordinal),
            "the generic E icon draws its letter in shapes (Godot draws no SVG text)");
    }

    private async Task<(int Ran, int Shown)> CheckFighter(string id, string scenePath)
    {
        var stage = new Node2D { Name = "Stage" };
        AddChild(stage);
        var floor = new StaticBody2D { Position = new Vector2(0f, FloorY + 100f), CollisionLayer = 0 };
        floor.SetCollisionLayerValue(Units.LayerGround, true);
        floor.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(8000f, 200f) } });
        stage.AddChild(floor);
        var hud = ResourceLoader.Load<PackedScene>("res://Scenes/Hud.tscn").Instantiate<Hud>();
        stage.AddChild(hud);
        var body = ResourceLoader.Load<PackedScene>(scenePath).Instantiate<CharacterController>();
        stage.AddChild(body);
        body.GlobalPosition = new Vector2(0f, FloorY - 80f);
        var pad = new VirtualPad { Aim = new Vector2(400f, FloorY - 80f), Facing = 1f };
        body.UseControls(pad);
        _pads.Add(pad);

        hud.SetPlayer(body);
        hud.SetPortrait(id);
        await Ticks(40);

        Expect(hud.SkillLabelPath(1) != null && hud.SkillLabelPath(1) == SkillLabels.Existing(id, "skill1") &&
               hud.SkillLabelPath(2) != null && hud.SkillLabelPath(2) == SkillLabels.Existing(id, "skill2"),
            $"{id}: the skill slots show their own labels ({hud.SkillLabelPath(1)}, {hud.SkillLabelPath(2)})");
        Expect(hud.SkillSlotShown(1) && hud.SkillSlotShown(2), $"{id}: both skill slots are on screen");
        Expect(hud.KeyText(1) == "Shift" && hud.KeyText(2) == "E", $"{id}: the slots name their keys ({hud.KeyText(1)}, {hud.KeyText(2)})");
        if (_shots != null) _resting.Add((id, await Cluster($"hud_{id.Replace(' ', '_')}_rest.png")));

        // E first: a soul (PumpKing) or a winding tape (Pixolotl) cannot use it afterwards.
        int ran = 0, shown = 0;
        var lines = new List<string>();
        foreach ((ControlAction button, int slot) in new[] { (ControlAction.Skill2, 2), (ControlAction.Skill1, 1) })
        {
            pad.Tap(button);
            await Ticks(8);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            (float left, float max) = slot == 1 ? body.ShiftCooldown : body.ESkillCooldown;
            string text = hud.CooldownText(slot);
            if (left > 0.05f && max > 0f)
            {
                ran++;
                bool ok = text == Mathf.CeilToInt(left).ToString() || text == Mathf.CeilToInt(left + 0.02f).ToString();
                if (ok) shown++;
                Expect(ok, $"{id}: skill {slot}'s cooldown runs ({left:0.0} of {max:0.0} s) but its slot shows '{text}'");
                lines.Add($"skill {slot} {left:0.0}/{max:0.0} s shows {text}");
            }
            else lines.Add($"skill {slot} no cooldown from rest");
        }
        GD.Print($"  hud      {id,-14} {string.Join(" · ", lines)}");

        if (_shots != null) _clusters.Add((id, await Cluster($"hud_{id.Replace(' ', '_')}.png")));

        _pads.Remove(pad);
        stage.QueueFree();
        await Ticks(2);
        return (ran, shown);
    }

    /// <summary>The status cluster on screen now (the bottom-left corner), saved as <paramref name="file"/>.</summary>
    private async Task<Image> Cluster(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image screen = GetViewport().GetTexture().GetImage();
        Vector2I size = screen.GetSize();
        Image cluster = screen.GetRegion(new Rect2I(0, size.Y - 230, 240, 230));
        cluster.SavePng(Path.Combine(_shots, file));
        return cluster;
    }

    private void SaveStrip()
    {
        Strip(_resting, "skill_slots_rest.png");
        Strip(_clusters, "skill_slots.png");
    }

    private void Strip(List<(string Id, Image Cluster)> clusters, string file)
    {
        if (clusters.Count == 0) return;
        int w = clusters[0].Cluster.GetWidth(), h = clusters[0].Cluster.GetHeight();
        Image strip = Image.CreateEmpty(w * clusters.Count, h, false, Image.Format.Rgba8);
        for (int i = 0; i < clusters.Count; i++)
        {
            Image c = clusters[i].Cluster;
            c.Convert(Image.Format.Rgba8);
            strip.BlitRect(c, new Rect2I(0, 0, w, h), new Vector2I(i * w, 0));
        }
        strip.SavePng(Path.Combine(_shots, file));
    }
}

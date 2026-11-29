namespace Fableland.Presentation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using Godot;

/// <summary>
/// Dev tool: runs any scene in a real window and saves the frame at given physics ticks —
/// the way to look at a fight, a boss or a room without playing to it, and to compare the
/// same moment before and after a change that must not move the picture (the 64 px/m
/// change was checked with it; `Tools/scale64/README.md`).
///
///     Godot --path . --resolution 1152x648 res://Scenes/Dev/SceneShots.tscn -- \
///         --scene=res://Scenes/Bosses/PumpKingBossFight.tscn --ticks=120,300 --out=/abs/dir [--name=boss]
///
/// Needs a window (it cannot run `--headless`); run it under a scratch `HOME`, an arena may
/// touch `user://`. It quits by itself after the last tick.
/// </summary>
public partial class SceneShots : Node
{
    private readonly List<int> _ticks = new();
    private string _outDir, _name = "shot";
    private int _tick;
    private bool _busy;

    public override void _Ready()
    {
        string scene = null;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--scene=")) scene = arg["--scene=".Length..];
            else if (arg.StartsWith("--out=")) _outDir = arg["--out=".Length..];
            else if (arg.StartsWith("--name=")) _name = arg["--name=".Length..];
            else if (arg.StartsWith("--ticks="))
                foreach (string part in arg["--ticks=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(part, out int tick)) _ticks.Add(tick);
        }
        if (string.IsNullOrWhiteSpace(scene) || string.IsNullOrWhiteSpace(_outDir))
        {
            GD.PushError("SceneShots: pass  -- --scene=res://… --out=/absolute/dir [--ticks=120,300] [--name=x]");
            GetTree().Quit(2);
            return;
        }
        if (_ticks.Count == 0) _ticks.Add(120);
        _ticks.Sort();
        Directory.CreateDirectory(_outDir);

        if (ResourceLoader.Load<PackedScene>(scene)?.Instantiate() is not Node instance)
        {
            GD.PushError($"SceneShots: could not load {scene}");
            GetTree().Quit(2);
            return;
        }
        AddChild(instance);
    }

    public override async void _PhysicsProcess(double delta)
    {
        _tick++;
        if (_busy || _ticks.Count == 0 || _tick < _ticks[0]) return;
        _busy = true;
        int at = _ticks[0];
        _ticks.RemoveAt(0);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_outDir, $"{_name}_t{at}.png");
        Error error = image.SavePng(file);
        if (error != Error.Ok) GD.PushError($"SceneShots: could not write {file}: {error}");
        else GD.Print($"SceneShots: wrote {file} ({image.GetWidth()}x{image.GetHeight()})");
        _busy = false;
        if (_ticks.Count == 0) GetTree().Quit();
    }
}

namespace Fableland.Protagonists.Dev;

using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Godot;
using Fableland.Debug;
using Fableland.Run;

/// <summary>
/// Dev tool (v0.15): PumpKing's kit in the real Arena, in a window, saving frames of the three
/// moments his v0.15 pass changed — the Tab landing ("Make way for the King"), a thrown head
/// bursting on its first contact, and Shift (his head bursting on his neck, the soul flying).
///
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///          --resolution 1152x648 res://Scenes/Dev/PumpKingShots.tscn -- --out=/abs/dir
///
/// Needs a window (no `--headless`) and a scratch HOME (the arena may touch `user://`). It turns
/// the debug page on to wear PumpKing (that is the Tab switch: it lands), drives him with a
/// virtual pad and quits after the last frame. Crabs are set down where each shot needs them.
/// </summary>
public partial class PumpKingShots : Node
{
    private const string Map = "res://Maps/Retired/horror_low_ground.json";   // retired from the pool in v0.18.3; still its stage
    private string _outDir;
    private GameManager _arena;
    private PumpKing _king;
    private readonly VirtualPad _pad = new();
    private readonly SortedDictionary<int, string> _shots = new();
    private int _tick, _swapAt = 100, _throwAt = -1, _shiftAt = -1, _prisonAt = -1;
    private readonly List<CrabFoe> _landingCrabs = new();
    private int _landedAt = -1;
    private bool _busy;

    public override void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--out=")) _outDir = arg["--out=".Length..];
        if (string.IsNullOrWhiteSpace(_outDir))
        {
            GD.PushError("PumpKingShots: pass  -- --out=/absolute/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_outDir);
        _arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        _arena.DebugMission = MissionType.Collection;
        _arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(Map);
        _arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(_arena);
    }

    // The pad is stepped here, before the body reads it (a parent processes before its children).
    public override void _Process(double delta) => _pad.StepProcess();

    public override async void _PhysicsProcess(double delta)
    {
        _pad.StepPhysics();
        _tick++;
        if (_tick == _swapAt - 10) _landingCrabs.AddRange(SetDownCrabs(new[] { -1.6f, 1.8f }, frozen: false));
        if (_tick == _swapAt) Swap();
        if (_king != null && IsInstanceValid(_king))
        {
            // The landing's crabs leave once it is shot (a crab that reaches him stuns him, and a
            // press made in a stun is lost); the head's target stands still.
            if (_tick == _swapAt + 40) foreach (CrabFoe crab in _landingCrabs) if (IsInstanceValid(crab)) crab.QueueFree();
            // The head on the body (round 2): pumped to five, standing, walking, in the air, landed.
            if (_tick >= _swapAt + 40 && _tick <= _swapAt + 160 && _tick % 30 == 0 && _king.PumpStacks < 5) _pad.Tap(ControlAction.Skill2);
            if (_tick == _swapAt + 175) { _shots[_tick + 1] = "0_head_stand5"; }
            if (_tick == _swapAt + 185) _pad.Hold(ControlAction.MoveLeft);
            if (_tick == _swapAt + 200) _shots[_tick] = "0_head_walk5";
            if (_tick == _swapAt + 210) { _pad.Hold(ControlAction.MoveLeft, false); _pad.Tap(ControlAction.Jump); }
            if (_tick == _swapAt + 222) _shots[_tick] = "0_head_jump5";
            if (_tick > _swapAt + 225 && _tick < _swapAt + 300 && _landedAt < 0 && _king.IsOnFloor()) { _landedAt = _tick; _shots[_tick + 2] = "0_head_land5"; }
            if (_tick == _swapAt + 250) SetDownCrabs(new[] { 6f }, frozen: true);
            // Press until it takes (a press in a stun or a hit-stop can be lost), then shoot from
            // the tick it took.
            if (_tick >= _swapAt + 300 && _throwAt < 0)
            {
                if (_king.HasLiveHead) Throw();
                else if (_tick % 4 == 0 && _king.HeadReady) { _pad.Aim = _king.GlobalPosition + new Vector2(Units.Px(6f), -Units.Px(1.5f)); _pad.Tap(ControlAction.Attack); }
            }
            if (_throwAt > 0 && _shiftAt < 0 && _tick >= _throwAt + 110)
            {
                if (_king.SoulCommitted) Shift();
                else if (_tick % 4 == 0) _pad.Tap(ControlAction.Skill1);
            }
            if (_shiftAt > 0 && _tick == _shiftAt + 12) { _pad.Hold(ControlAction.Jump); _pad.Hold(ControlAction.MoveLeft); }
            if (_shiftAt > 0 && _tick == _shiftAt + 40) { _pad.Hold(ControlAction.Jump, false); _pad.Hold(ControlAction.MoveLeft, false); }
            // The Black Prison: a full ring, Q on a crab 3 m off; its pumpkins fly in his world.
            if (_shiftAt > 0 && _prisonAt < 0 && _tick >= _shiftAt + 300 && !_king.SoulCommitted)
            {
                if (_king.Prison != null) Prison();
                else if (_tick % 4 == 0)
                {
                    if (_tick == _shiftAt + 300) SetDownCrabs(new[] { 3f }, frozen: true);
                    _king.GainUltCharge(_king.MaxUltCharge);
                    _pad.Aim = _king.GlobalPosition + new Vector2(Units.Px(3f), 0f);
                    _pad.Tap(ControlAction.Ult);
                }
                if (_tick > _shiftAt + 420) { GD.PushError("PumpKingShots: no prison opened"); _prisonAt = 0; }
            }
        }

        if (_busy || _shots.Count == 0) return;
        int first = 0;
        foreach (int at in _shots.Keys) { first = at; break; }
        if (_tick < first) return;
        _busy = true;
        string name = _shots[first];
        _shots.Remove(first);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        string file = Path.Combine(_outDir, name + ".png");
        if (image.SavePng(file) != Error.Ok) GD.PushError($"PumpKingShots: could not write {file}");
        else GD.Print($"PumpKingShots: wrote {file}");
        _busy = false;
        if (_shots.Count == 0 && _prisonAt >= 0) GetTree().Quit();
    }

    /// <summary>Crabs at these offsets (metres) from the player, on his floor; a frozen one
    /// does not move or think (a target).</summary>
    private List<CrabFoe> SetDownCrabs(float[] metres, bool frozen)
    {
        var made = new List<CrabFoe>();
        CharacterController player = CharacterController.LocalPlayer;
        if (player == null || _arena.Entities == null) return made;
        foreach (float m in metres)
        {
            var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
            _arena.Entities.AddChild(crab);
            crab.GlobalPosition = player.GlobalPosition + new Vector2(Units.Px(m), 0f);
            crab.Init(1);
            if (frozen) crab.SetPhysicsProcess(false);   // still: no walking, no thinking (its tints still fade)
            made.Add(crab);
        }
        return made;
    }

    /// <summary>Wear PumpKing the way the debug page does: a Tab switch, so he lands.</summary>
    private void Swap()
    {
        DebugManager debug = DebugManager.Instance;
        if (debug != null && !debug.Enabled)
            typeof(DebugManager).GetMethod("OnToggle", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(debug, null);
        if (!_arena.DebugSwapProtagonist("PumpKing"))
        {
            GD.PushError("PumpKingShots: the arena would not swap to PumpKing");
            GetTree().Quit(1);
            return;
        }
        _king = CharacterController.LocalPlayer as PumpKing;
        _king?.UseControls(_pad);
        if (_king != null) _king.ShowDebugRanges = false;   // the debug page draws ranges; the shots are of the game
        _shots[_tick + 2] = "1_landing_a";
        _shots[_tick + 9] = "1_landing_b";
        _shots[_tick + 20] = "1_landing_c";
    }

    private void Throw()
    {
        _throwAt = _tick;
        foreach (int dt in new[] { 3, 7, 11, 15, 22 }) _shots[_tick + dt] = $"2_head_t{dt:00}";
    }

    private void Prison()
    {
        _prisonAt = _tick;
        foreach (int dt in new[] { 70, 100, 130, 160, 190 }) _shots[_tick + dt] = $"4_prison_t{dt:000}";
    }

    private void Shift()
    {
        _shiftAt = _tick;
        foreach (int dt in new[] { 1, 6, 14, 30, 60 }) _shots[_tick + dt] = $"3_shift_t{dt:00}";
    }
}

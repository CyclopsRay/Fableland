namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Godot;
using Fableland.Debug;
using Fableland.Run;

/// <summary>
/// Dev tool (v0.19.3): BOSS Pixolotl's fight in the real Arena, in a window, saving frames of the moments her
/// brain is built around (FOES.gdd §8.3c): her coming in, her tell, a fan of bubbles and the curtain it rises
/// into, a trap on her garland (the rewind and the arrival), Sobrecarga and Camino de Cempasúchil.
///
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///          --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/BossPixolotlShots.tscn \
///          -- --out=/abs/dir [--map=res://Maps/forgotten_boss_arena.json] [--wear=Pixolotl]
///
/// Needs a window (no `--headless`) and a scratch HOME (the arena may touch `user://`). The player wears
/// Pixolotl by default, the mirror match of a run begun in the Forgotten (the debug page's swap; `--wear=`
/// names another protagonist), and is healed whenever they drop under 30 %, so the fight goes on. They stand
/// at the spawn on a pad nobody presses until her first fan has been shot; then they walk at her, so she
/// backs away and her garland lies between them, and stand again once her ultimate is called. She does
/// everything on her own, except that her ring is filled once she has trapped them and is close. Quits after
/// the last frame, or after a minute and a half.
/// </summary>
public partial class BossPixolotlShots : Node
{
    private const string DefaultMap = "res://Maps/forgotten_boss_arena.json";
    private string _outDir, _map = DefaultMap, _wear = "Pixolotl";
    private GameManager _arena;
    private BossPixolotl _boss;
    private CharacterController _player;
    private readonly VirtualPad _pad = new();
    private readonly SortedDictionary<int, string> _shots = new();
    private readonly HashSet<string> _seen = new();
    private const int SwapTick = 20;
    private int _tick, _ultAt = -1;
    private bool _busy, _arrived, _told, _chase;

    public override void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _outDir = arg["--out=".Length..];
            if (arg.StartsWith("--map=")) _map = arg["--map=".Length..];
            if (arg.StartsWith("--wear=")) _wear = arg["--wear=".Length..];
        }
        if (string.IsNullOrWhiteSpace(_outDir))
        {
            GD.PushError("BossPixolotlShots: pass  -- --out=/absolute/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_outDir);
        CueBus.Raised += Heard;
        CueBus.LoopStarted += Heard;      // the rewind is a loop: started, not raised
        _arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        _arena.DebugMission = MissionType.Boss;
        _arena.DebugNodeLevel = 4;
        _arena.DebugBossId = Data.BossTable.PixolotlId;
        _arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(_map);
        _arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(_arena);
    }

    public override void _ExitTree()
    {
        CueBus.Raised -= Heard;
        CueBus.LoopStarted -= Heard;
    }

    /// <summary>Her cues, the first time each is heard: the frames that show it.</summary>
    private void Heard(Cue cue)
    {
        if (_boss == null || !ReferenceEquals(cue.Source, _boss) || !_seen.Add(cue.Action)) return;
        switch (cue.Action)
        {
            case "ba.volley": Shoot("2_fan", 3, 30, 110); break;
            case "shift.rewind": Shoot("3_rewind", 6, 24); break;
            case "shift.arrive": Shoot("4_arrive", 2, 14); break;
            case "e.cast": Shoot("5_overcharge", 6); break;
            case "ult.cast": Shoot("6_ult", 4, 60, 96, 140); break;
        }
    }

    /// <summary>The debug page's swap, debug mode on for it and off after it (so the HUD is the game's).</summary>
    private void Wear()
    {
        DebugManager debug = DebugManager.Instance;
        MethodInfo toggle = typeof(DebugManager).GetMethod("OnToggle", BindingFlags.NonPublic | BindingFlags.Instance);
        if (debug != null && !debug.Enabled) toggle?.Invoke(debug, null);
        bool swapped = _arena.DebugSwapProtagonist(_wear);
        if (debug != null && debug.Enabled) toggle?.Invoke(debug, null);
        if (!swapped && CharacterController.LocalPlayer?.Name.ToString() != _wear)
        {
            GD.PushError($"BossPixolotlShots: the arena would not swap to {_wear}");
            GetTree().Quit(1);
            return;
        }
        _player = CharacterController.LocalPlayer;
        _player.UseControls(_pad);                                                   // stands where it spawned
        _player.ShowDebugRanges = false;
    }

    private void Shoot(string name, params int[] after)
    {
        char part = 'a';
        foreach (int dt in after)
        {
            int at = _tick + dt;
            while (_shots.ContainsKey(at)) at++;
            _shots[at] = after.Length == 1 ? name : $"{name}_{part}";
            part++;
        }
    }

    public override void _Process(double delta) => _pad.StepProcess();

    /// <summary>Once her first fan is shot, the player walks at her (re-pressed every 0.1 s, as a key is held)
    /// and jumps a wall or a step between them; standing still again once her ultimate is called.</summary>
    private void Drive()
    {
        if (_tick % 6 != 0) return;
        _pad.ReleaseHolds();
        if (!_chase || _ultAt >= 0) return;
        float dx = _boss.GlobalPosition.X - _player.GlobalPosition.X;
        if (Mathf.Abs(dx) > Units.Px(0.5f)) _pad.Hold(dx > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
        if (_player.IsOnFloor() && (_player.IsOnWall() || _boss.Feet.Y < _player.Feet.Y - Units.Px(2f))) _pad.Tap(ControlAction.Jump);
    }

    public override async void _PhysicsProcess(double delta)
    {
        _pad.StepPhysics();
        _tick++;
        if (DebugManager.Instance != null) DebugManager.Instance.Visible = false;    // the frames are of the game
        if (_tick == SwapTick) Wear();
        if (_boss == null)
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is BossPixolotl found)
                {
                    _boss = found;
                    _boss.ShowDebugRanges = false;
                }

        if (_boss != null && IsInstanceValid(_boss) && _player != null && IsInstanceValid(_player))
        {
            float across = Mathf.Abs(_boss.GlobalPosition.X - _player.GlobalPosition.X);
            if (!_arrived && across < Units.Px(14f)) { _arrived = true; Shoot("1_arrival", 1); }
            // Her size beside the player's (FOES.gdd §8.2): both standing on one floor, a few metres apart.
            if (_boss.IsOnFloor() && _player.IsOnFloor() && Mathf.Abs(_boss.Feet.Y - _player.Feet.Y) < Units.Px(0.2f)
                && Mathf.Abs(_boss.Feet.X - _player.Feet.X) is > 192f and < 448f && _seen.Add("size")) Shoot("0_size", 0);
            if (!_told && !_seen.Contains("ba.volley") && _boss.TellProgress >= 0.15f) { _told = true; Shoot("1_tell", 0); }
            // The fan has been shot (its last frame, the curtain): the player goes at her.
            if (!_chase && _seen.Contains("ba.volley") && !_shots.ContainsValue("2_fan_c")) _chase = true;
            // Healed only when low, so a heal's number is rarely in a frame.
            if (_player.CurrentHP < _player.MaxHP * 0.3f) _player.Heal(_player.MaxHP);
            // Her ring, once she has trapped them: she casts when they are next within its reach of her.
            if (_ultAt < 0 && _seen.Contains("shift.arrive") && _shots.Count == 0 && across < Units.Px(4.5f))
            {
                _ultAt = _tick;
                _boss.GainUltCharge(_boss.MaxUltCharge);
            }
            Drive();
        }

        if (_tick > 60 * 90)
        {
            GD.PushError($"BossPixolotlShots: a minute and a half passed; seen {string.Join(", ", _seen)}");
            GetTree().Quit(1);
            return;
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
        if (image.SavePng(file) != Error.Ok) GD.PushError($"BossPixolotlShots: could not write {file}");
        else GD.Print($"BossPixolotlShots: wrote {file} ({_boss?.BrainState})");
        _busy = false;
        if (_shots.Count == 0 && _seen.Contains("ult.cast")) GetTree().Quit();
    }
}

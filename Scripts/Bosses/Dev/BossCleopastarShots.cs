namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Godot;
using Fableland.Debug;
using Fableland.Run;

/// <summary>
/// Dev tool (v0.21.4): BOSS Cleopastar's fight in the real Arena, in a window, saving frames of the moments her
/// brain is built around (FOES.gdd §8.3d): her coming into reach, her tell, a star thrown and where it stops,
/// Nut's Decree, a sun made of a star resting by the player and its flare, the Duat Gate, a laser drawn from
/// inside her Duat, and the white hole she comes out of with her stars.
///
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///          --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/BossCleopastarShots.tscn \
///          -- --out=/abs/dir [--map=res://Maps/starfield_boss_arena.json] [--wear=Cleopastar]
///
/// Needs a window (no `--headless`) and a scratch HOME (the arena may touch `user://`). The player wears
/// Cleopastar by default, the mirror match of a run begun in Starland (the debug page's swap; `--wear=` names
/// another protagonist), and is healed whenever they drop under 30 %, so the fight goes on. They stand at the
/// spawn on a pad nobody presses until her first star has stopped; then they walk at her until she is a few
/// metres off (her size beside theirs), and from then on stand, stepping back from each star she throws so that
/// it stops where they stood and rests there (what her sun and her Decree are made of). When she makes a sun they
/// walk into its grip; once her gate is open they stand. She does everything on her own, except that her ring is
/// filled once her Decree has flown (or 40 s after her first star). Quits after the last frame, or after 150 s.
/// </summary>
public partial class BossCleopastarShots : Node
{
    private const string DefaultMap = "res://Maps/starfield_boss_arena.json";
    private string _outDir, _map = DefaultMap, _wear = "Cleopastar";
    private GameManager _arena;
    private BossCleopastar _boss;
    private CharacterController _player;
    private readonly VirtualPad _pad = new();
    private readonly SortedDictionary<int, string> _shots = new();
    private readonly HashSet<string> _seen = new();
    private const int SwapTick = 20;
    private int _tick, _firstStarAt = -1, _ringAt = -1, _chaseFrom = -1, _dodgeUntil = -1;
    private bool _busy, _arrived, _told, _chase;
    private CleoStar _dodged;
    /// <summary>A step back from a star in flight: 0.45 s, about 3 m at a protagonist's run, so it stops clear of
    /// them (its trigger reaches 2 m).</summary>
    private const int DodgeTicks = 27;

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
            GD.PushError("BossCleopastarShots: pass  -- --out=/absolute/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_outDir);
        CueBus.Raised += Heard;
        CueBus.LoopStarted += Heard;
        _arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        _arena.DebugMission = MissionType.Boss;
        _arena.DebugNodeLevel = 4;
        _arena.DebugBossId = Data.BossTable.CleopastarId;
        _arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(_map);
        _arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(_arena);
    }

    public override void _ExitTree()
    {
        CueBus.Raised -= Heard;
        CueBus.LoopStarted -= Heard;
    }

    /// <summary>Her cues, the first time each is heard: the frames that show it. Her own (raised by her body) and
    /// those of her stars, sun, laser and holes (raised by them, on her side: the player's Cleopastar is on the
    /// other side and presses nothing).</summary>
    private void Heard(Cue cue)
    {
        if (_boss == null) return;
        bool hers = ReferenceEquals(cue.Source, _boss) || (cue.Owner == CleoStar.CueOwner && cue.Side == CombatSide.Foe);
        if (!hers || !_seen.Add(cue.Action)) return;
        switch (cue.Action)
        {
            case "ba.shot": _firstStarAt = _tick; Shoot("2_star", 3, 40, 80); break;
            case "s1.cast": Shoot("3_decree", 2, 12, 24); break;
            case "s2.cast": Shoot("4_sun", 2, 24); break;
            case "s2.recast": Shoot("5_flare", 2, 14, 30); break;
            case "ult.cast": Shoot("6_gate", 2, 24); break;
            case "ult.laser.warn": Shoot("7_laser", 2, 38); break;
            case "ult.whitehole": Shoot("8_whitehole", 1, 12); break;
            case "ult.burst": Shoot("9_burst", 2, 20); break;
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
            GD.PushError($"BossCleopastarShots: the arena would not swap to {_wear}");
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

    /// <summary>The player's legs (re-pressed every 0.1 s, as a key is held): after her first star, at her until
    /// her size frame is taken (6 s at most); then standing, but a step back from each star she throws; into her
    /// sun's grip when she makes one; still once her gate is open.</summary>
    private void Drive()
    {
        if (_tick % 6 != 0) return;
        _pad.ReleaseHolds();
        if (!_chase || _seen.Contains("ult.cast")) return;
        float dx = _boss.GlobalPosition.X - _player.GlobalPosition.X;
        bool walkAt = !_seen.Contains("size") && _tick - _chaseFrom < 60 * 6;
        CleoStar flying = _boss.StarInFlight;
        if (flying != null && flying != _dodged && !walkAt)
        {
            _dodged = flying;
            _dodgeUntil = _tick + DodgeTicks;
        }
        if (_tick < _dodgeUntil)
        {
            _pad.Hold(dx > 0f ? ControlAction.MoveLeft : ControlAction.MoveRight);      // away from her
            return;
        }
        CleoSun sun = _boss.Sun;
        if (sun != null && !_seen.Contains("s2.recast"))
        {
            float toSun = sun.GlobalPosition.X - _player.GlobalPosition.X;
            if (Mathf.Abs(toSun) > Units.Px(1.2f)) _pad.Hold(toSun > 0f ? ControlAction.MoveRight : ControlAction.MoveLeft);
            return;
        }
        if (!walkAt) return;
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
                if (node is BossCleopastar found)
                {
                    _boss = found;
                    _boss.ShowDebugRanges = false;
                }

        if (_boss != null && IsInstanceValid(_boss) && _player != null && IsInstanceValid(_player))
        {
            float across = Mathf.Abs(_boss.GlobalPosition.X - _player.GlobalPosition.X);
            if (!_arrived && across < Units.Px(19f)) { _arrived = true; Shoot("1_arrival", 1); }
            // Her size beside the player's (FOES.gdd §8.2): both standing on one floor, a few metres apart.
            if (_boss.IsOnFloor() && _player.IsOnFloor() && Mathf.Abs(_boss.Feet.Y - _player.Feet.Y) < Units.Px(0.2f)
                && Mathf.Abs(_boss.Feet.X - _player.Feet.X) is > 192f and < 512f && _seen.Add("size")) Shoot("0_size", 0);
            if (!_told && !_seen.Contains("ba.shot") && _boss.TellProgress >= 0.15f) { _told = true; Shoot("1_tell", 0); }
            // Her first star has stopped (its last frame): the player goes at her.
            if (!_chase && _seen.Contains("ba.shot") && !_shots.ContainsValue("2_star_c")) { _chase = true; _chaseFrom = _tick; }
            // Healed only when low, so a heal's number is rarely in a frame.
            if (_player.CurrentHP < _player.MaxHP * 0.3f) _player.Heal(_player.MaxHP);
            // Her ring, once her Decree has flown and its frames are taken (or 40 s after her first star).
            bool ripe = (_seen.Contains("s1.cast") && _shots.Count == 0) || (_firstStarAt >= 0 && _tick - _firstStarAt > 60 * 40);
            if (_ringAt < 0 && ripe && _boss.Duat == null)
            {
                _ringAt = _tick;
                _boss.GainUltCharge(_boss.MaxUltCharge);
            }
            Drive();
        }

        if (_tick > 60 * 150)
        {
            GD.PushError($"BossCleopastarShots: 150 s passed; seen {string.Join(", ", _seen)}");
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
        if (image.SavePng(file) != Error.Ok) GD.PushError($"BossCleopastarShots: could not write {file}");
        else GD.Print($"BossCleopastarShots: wrote {file} at {_tick / 60f:0.0} s ({_boss?.BrainState})");
        _busy = false;
        if (_shots.Count == 0 && _seen.Contains("ult.burst")) GetTree().Quit();
    }
}

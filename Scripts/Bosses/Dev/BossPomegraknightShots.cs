namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Godot;
using Fableland.Debug;
using Fableland.Run;

/// <summary>
/// Dev tool (v0.19.0): BOSS Pomegraknight's fight in the real Arena, in a window, saving frames of
/// the moments her brain is built around (FOES.gdd §8.3b): her coming in, her tell, a slash, Blush,
/// the Fire Tornado kept on the player, her seeds and the Pome Grenade.
///
///     open -g -n -W --env HOME=/scratch -a /Applications/Godot_mono.app --args --path "$PWD" \
///          --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/BossPomegraknightShots.tscn \
///          -- --out=/abs/dir [--map=res://Maps/vk_castle_sea_wall.json] [--hurt-boss]
///
/// With <c>--hurt-boss</c> (v0.19.1) the tool also strikes her, once she has come in, a blow of a fifth of
/// her HP every second and a half, down to a fifth, and saves each blow on the boss bar three frames later
/// (<c>7_blow_*</c>: the pale chip over what she lost, the shake, the sparks, her face by its band), one of
/// them in debug mode (<c>8_debug</c>: the bar's numbers and the player's). And, with or without it, one frame of
/// her beside the player on one floor, 3–7 m apart (<c>0_size</c>: she is half again as large).
///
/// Needs a window (no `--headless`) and a scratch HOME (the arena may touch `user://`). The player
/// wears Pomegraknight, the mirror match of a run begun in the Vanilla Kingdom (the debug page's
/// swap: Arena.tscn's own placeholder is another fighter), stands at the spawn on a pad nobody
/// presses and is healed between her blows, so the fight goes on. She does everything on her own,
/// except that her ring is filled once she is close, for the Grenade. Quits after the last frame,
/// or after a minute.
/// </summary>
public partial class BossPomegraknightShots : Node
{
    private const string DefaultMap = "res://Maps/vk_royal_garden.json";
    private string _outDir, _map = DefaultMap;
    private GameManager _arena;
    private BossPomegraknight _boss;
    private CharacterController _player;
    private readonly SortedDictionary<int, string> _shots = new();
    private readonly HashSet<string> _seen = new();
    private const int SwapTick = 20;
    private int _tick, _ultAt = -1;
    private bool _busy, _arrived, _told;
    private bool _hurtBoss;
    private int _blows, _nextBlow = -1, _debugOffAt = -1;

    public override void _Ready()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=")) _outDir = arg["--out=".Length..];
            if (arg.StartsWith("--map=")) _map = arg["--map=".Length..];
            if (arg == "--hurt-boss") _hurtBoss = true;
        }
        if (string.IsNullOrWhiteSpace(_outDir))
        {
            GD.PushError("BossPomegraknightShots: pass  -- --out=/absolute/dir");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_outDir);
        CueBus.Raised += Heard;
        _arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        _arena.DebugMission = MissionType.Boss;
        _arena.DebugNodeLevel = 4;
        _arena.DebugBossId = Data.BossTable.PomegraknightId;
        _arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(_map);
        _arena.PreCombatCountdownSeconds = 0.2f;
        AddChild(_arena);
    }

    public override void _ExitTree() => CueBus.Raised -= Heard;

    /// <summary>Her cues, the first time each is heard: the frames that show it.</summary>
    private void Heard(Cue cue)
    {
        if (_boss == null || !ReferenceEquals(cue.Source, _boss) || !_seen.Add(cue.Action)) return;
        switch (cue.Action)
        {
            case "ba.swing": Shoot("2_slash", 2, 6); break;
            case "s1.cast": Shoot("3_blush", 4); break;
            case "s2.cast": Shoot("5_seeds", 20, 45); break;
            case "ult.cast": Shoot("6_grenade", 2, 8, 20); break;
        }
    }

    /// <summary>The debug page's swap, debug mode on for it and off after it (so the HUD is the game's).</summary>
    private void WearPomegraknight()
    {
        DebugManager debug = DebugManager.Instance;
        MethodInfo toggle = typeof(DebugManager).GetMethod("OnToggle", BindingFlags.NonPublic | BindingFlags.Instance);
        if (debug != null && !debug.Enabled) toggle?.Invoke(debug, null);
        bool swapped = _arena.DebugSwapProtagonist("Pomegraknight");
        if (debug != null && debug.Enabled) toggle?.Invoke(debug, null);
        if (!swapped && CharacterController.LocalPlayer?.Name.ToString() != "Pomegraknight")
        {
            GD.PushError("BossPomegraknightShots: the arena would not swap to Pomegraknight");
            GetTree().Quit(1);
            return;
        }
        _player = CharacterController.LocalPlayer;
        _player.UseControls(new VirtualPad());                                       // stands where it spawned
        _player.ShowDebugRanges = false;
    }

    /// <summary>A blow on her every 1.5 s once she has come in, a fifth of her HP each, down to a fifth; the
    /// third is seen in debug mode.</summary>
    private void HurtBoss()
    {
        if (_debugOffAt >= 0 && _tick >= _debugOffAt)
        {
            SetDebug(false);
            _debugOffAt = -1;
        }
        if (!_arrived) return;
        if (_nextBlow < 0) _nextBlow = _tick + 30;
        if (_tick < _nextBlow || _boss.CurrentHP - _boss.MaxHP * 0.2f < _boss.MaxHP * 0.19f) return;
        _nextBlow = _tick + 90;
        _blows++;
        if (_blows == 3) SetDebug(true);
        _boss.TakeHit(new HitInfo(_boss.MaxHP * 0.2f, Vector2.Zero), _player.GlobalPosition);
        Shoot(_blows == 3 ? "8_debug" : $"7_blow_{_blows}", 3);
        if (_blows == 3) _debugOffAt = _tick + 8;
    }

    private static void SetDebug(bool on)
    {
        DebugManager debug = DebugManager.Instance;
        if (debug == null || debug.Enabled == on) return;
        typeof(DebugManager).GetMethod("OnToggle", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(debug, null);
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

    public override async void _PhysicsProcess(double delta)
    {
        _tick++;
        if (DebugManager.Instance != null) DebugManager.Instance.Visible = false;    // the frames are of the game
        if (_tick == SwapTick) WearPomegraknight();
        if (_boss == null)
            foreach (Node node in GetTree().GetNodesInGroup(CombatTargets.EnemyGroup))
                if (node is BossPomegraknight found)
                {
                    _boss = found;
                    _boss.ShowDebugRanges = false;
                }

        if (_boss != null && IsInstanceValid(_boss) && _player != null && IsInstanceValid(_player))
        {
            float across = Mathf.Abs(_boss.GlobalPosition.X - _player.GlobalPosition.X);
            if (!_arrived && across < Units.Px(14f)) { _arrived = true; Shoot("1_arrival", 1); }
            // Her size beside the player's (v0.19.1, FOES.gdd §8.2): both standing on one floor, a few metres apart.
            if (_boss.IsOnFloor() && _player.IsOnFloor() && Mathf.Abs(_boss.Feet.Y - _player.Feet.Y) < Units.Px(0.2f)
                && Mathf.Abs(_boss.Feet.X - _player.Feet.X) is > 192f and < 448f && _seen.Add("size")) Shoot("0_size", 0);
            if (!_told && !_seen.Contains("ba.swing") && _boss.TellProgress >= 0.15f) { _told = true; Shoot("1_tell", 0); }
            if (_boss.TornadoSpinning && _seen.Add("tornado")) Shoot("4_tornado", 12, 40, 80);
            if (_player.CurrentHP < _player.MaxHP * 0.6f) _player.Heal(_player.MaxHP);
            if (_hurtBoss) HurtBoss();
            // Her ring, once her seeds and her tornado have been shot: she casts at the next chance.
            if (_ultAt < 0 && _seen.Contains("s2.cast") && _seen.Contains("tornado") && _shots.Count == 0
                && !_boss.TornadoSpinning && across < Units.Px(4f))
            {
                _ultAt = _tick;
                _boss.GainUltCharge(_boss.MaxUltCharge);
            }
        }

        if (_tick > 60 * 60)
        {
            GD.PushError($"BossPomegraknightShots: a minute passed; seen {string.Join(", ", _seen)}");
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
        if (image.SavePng(file) != Error.Ok) GD.PushError($"BossPomegraknightShots: could not write {file}");
        else GD.Print($"BossPomegraknightShots: wrote {file} ({_boss?.BrainState})");
        _busy = false;
        if (_shots.Count == 0 && _seen.Contains("ult.cast")) GetTree().Quit();
    }
}

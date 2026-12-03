namespace Fableland.Testing.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.MapCreation.Runtime;
using Fableland.Missions;
using Fableland.Run;

/// <summary>
/// Dev tool: films Pixolotl's Shift in a real fight (Pixolotl.gdd, Shift), with the game's own
/// buttons. A test fight with Pomegraknight and Pixolotl, in one of two takes:
///
/// - <c>run</c> (default): Pomegraknight's seeds, Tab, then Pixolotl runs, jumps and fires two
///   volleys for two seconds before Shift is held to the end of her tape — her garland, her
///   bubbles and the foes going back with her.
/// - <c>ult</c>: Pixolotl opens with her ring full, lets the foes come, calls her ultimate and
///   fires into what its bubble winds back (<c>--walk</c> and <c>--wait</c> tune the approach).
/// - <c>seeds</c>: Pomegraknight walks <c>--walk</c> ticks, jumps and throws her seeds at the
///   top, Tab brings Pixolotl in at once, she fires
///   one volley and Shift is held as soon as she has the tape for it — another protagonist's
///   shots, still in the air, wound back with her and never past her show-up, while her own
///   volley is wound back into her gills.
///
/// A frame is saved every few ticks, named by its tick and its act (<c>fwd</c> / <c>rew</c> /
/// <c>after</c>):
///
///     Godot --path . --resolution 1152x648 --fixed-fps 60 res://Scenes/Dev/RewindCapture.tscn -- \
///         --out=/abs/dir [--take=run|seeds|ult] [--world=VK] [--every=3] [--hold=150] [--walk=70] [--wait=12]
///
/// <c>--fixed-fps 60</c> is part of the recipe, not an option: saving a frame takes longer than
/// a frame, and without a fixed step the game runs several physics ticks for each one this
/// tool counts — its buttons then land late and a 1.5× rewind films as a 5× one.
///
/// Needs a window (it cannot run <c>--headless</c>). Run it under a scratch <c>HOME</c>; it
/// also points the save slots and the testing presets at a scratch folder and reads no user
/// maps. It quits by itself.
/// </summary>
public partial class RewindCapture : Node
{
    private string _out, _world = "VK", _take = "run";
    private int _every = 3, _hold = 150, _walk = 70, _wait = 12;
    private int _tick;

    public override void _Ready() => CallDeferred(MethodName.Begin);

    private async void Begin()
    {
        GetTree().CurrentScene = null;   // live through the scene change into the arena
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _out = arg["--out=".Length..].Trim('"');
            else if (arg.StartsWith("--world=", StringComparison.Ordinal)) _world = arg["--world=".Length..];
            else if (arg.StartsWith("--take=", StringComparison.Ordinal)) _take = arg["--take=".Length..];
            else if (arg.StartsWith("--every=", StringComparison.Ordinal)) int.TryParse(arg["--every=".Length..], out _every);
            else if (arg.StartsWith("--hold=", StringComparison.Ordinal)) int.TryParse(arg["--hold=".Length..], out _hold);
            else if (arg.StartsWith("--walk=", StringComparison.Ordinal)) int.TryParse(arg["--walk=".Length..], out _walk);
            else if (arg.StartsWith("--wait=", StringComparison.Ordinal)) int.TryParse(arg["--wait=".Length..], out _wait);
        }
        if (string.IsNullOrWhiteSpace(_out))
        {
            GD.PushError("RewindCapture: pass  -- --out=/absolute/dir [--take=run|seeds] [--world=VK] [--every=3] [--hold=150]");
            GetTree().Quit(2);
            return;
        }
        Directory.CreateDirectory(_out);
        _every = Math.Max(1, _every);

        string scratch = Path.Combine(Path.GetTempPath(), "fableland-rewind-" + Guid.NewGuid().ToString("N"));
        string savesBefore = SaveGameService.DirectoryOverride;
        string presetsBefore = TestSetupStore.DirectoryOverride;
        bool userMapsBefore = CombatMapCatalog.UserMapsEnabled;
        int code = 0;
        try
        {
            SaveGameService.DirectoryOverride = Path.Combine(scratch, "saves");      // never the player's slots
            TestSetupStore.DirectoryOverride = Path.Combine(scratch, "testing");
            CombatMapCatalog.UserMapsEnabled = false;                                  // never the player's maps
            Directory.CreateDirectory(SaveGameService.DirectoryOverride);
            if (Fableland.Debug.DebugManager.Instance != null) Fableland.Debug.DebugManager.Instance.Visible = false;

            var setup = new TestSetup
            {
                Name = "rewind capture",
                World = _world,
                Level = 2,
                Goal = MissionType.Slaughter,
                // The ult's take opens on Pixolotl with her ring full; the others open on
                // Pomegraknight, who throws before the Tab.
                Team = new List<TestFighter> { new() { Id = "Pomegraknight" }, new() { Id = "Pixolotl", UltPercent = 100f } },
                Opener = _take == "ult" ? 1 : 0,
            };
            TestingSession.Current = setup.Clone();
            if (!RunState.Instance.BeginTestFight(setup, out string error))
            {
                GD.PushError("RewindCapture: the fight was refused: " + error);
                code = 2;
                return;
            }
            GameManager arena = null;
            for (int i = 0; i < 900 && arena == null; i++)
            {
                await Ticks(1);
                if (GetTree().CurrentScene is GameManager current && current.IsNodeReady() && current.CurrentMission != null) arena = current;
            }
            if (arena == null) { GD.PushError("RewindCapture: the fight never opened"); code = 2; return; }

            await Ticks((int)(arena.PreCombatCountdownSeconds * 60f) + 150);   // the countdown, and the first foes

            if (_take == "seeds") await TakeSeeds(arena);
            else if (_take == "ult") await TakeUlt(arena);
            else await TakeRun(arena);
        }
        catch (Exception e)
        {
            GD.PushError("RewindCapture threw: " + e);
            code = 1;
        }
        finally
        {
            foreach (string action in new[] { "move_right", "move_left", "skill1", "skill2", "attack", "jump", "ult", "switch_protagonist" })
                Input.ActionRelease(action);
            SaveGameService.DirectoryOverride = savesBefore;
            TestSetupStore.DirectoryOverride = presetsBefore;
            CombatMapCatalog.UserMapsEnabled = userMapsBefore;
            try { Directory.Delete(scratch, true); } catch (Exception) { /* a scratch folder */ }
            GetTree().Quit(code);
        }
    }

    private async Task TakeRun(GameManager arena)
    {
        // Act 1 — Pomegraknight's seeds go up; Tab while they are in the air.
        await Film("fwd", 12);
        await Tap("skill2");
        await Film("fwd", 21);
        await Tap("switch_protagonist");
        await Film("fwd", 6);
        GD.Print($"RewindCapture: on the field after Tab: {arena.PlayerBody?.Name}");

        // Act 2 — Pixolotl runs, fires, jumps, fires again.
        await Press("move_right");
        await Film("fwd", 18);
        await Tap("attack");
        await Film("fwd", 27);
        await Tap("jump");
        await Film("fwd", 21);
        await Tap("attack");
        await Film("fwd", 45);
        Input.ActionRelease("move_right");

        // Act 3 — Shift, held; then let go.
        await Press("skill1");
        await Film("rew", _hold);
        Input.ActionRelease("skill1");
        await Film("after", 45);
    }

    private async Task TakeSeeds(GameManager arena)
    {
        // Act 1 — Pomegraknight walks clear of the house, jumps, and throws her seeds at the
        // top of the jump: from up there they fly a second, not the half second they fly
        // from level ground. Tab at once: they are a few ticks old when Pixolotl shows up.
        await Press("move_right");
        await Film("fwd", _walk);
        Input.ActionRelease("move_right");
        await Tap("jump");
        await Film("fwd", 24);
        await Tap("skill2");
        await Tap("switch_protagonist");

        // Act 2 — Pixolotl, falling, fires one volley: shots younger than her show-up,
        // beside older ones.
        await Tap("attack");
        await Film("fwd", Math.Max(12, _wait));
        GD.Print($"RewindCapture: on the field after Tab: {arena.PlayerBody?.Name}");

        // Act 3 — Shift once she has the tape for it (--wait ticks after her volley; 12 is the
        // soonest), held to her show-up; then let go.
        await Press("skill1");
        await Film("rew", Math.Min(_hold, 60 + _wait * 2));
        Input.ActionRelease("skill1");
        await Film("after", 60);
    }

    /// <summary>Her ultimate (the owner's design). She lets a foe of the wave come and strike
    /// her, steps away and is struck again, calls the ultimate, steps away once more during
    /// the cast — so that what the bubble catches has used its attack in three places inside
    /// the 3 s it will be wound back over — and fires into it while it winds back.</summary>
    private async Task TakeUlt(GameManager arena)
    {
        CharacterController her = arena.PlayerBody;
        GD.Print($"RewindCapture: on the field: {her?.Name}, ult {her?.UltCharge:0} of {her?.MaxUltCharge:0}");
        await Press("move_right");
        await Ticks(_walk);
        Input.ActionRelease("move_right");
        // No volley yet: a level-2 crab does not outlive one, and a dead thing is not caught.
        await Struck(her, 600);                         // a foe reaches her and strikes
        await Step("move_right", 20);                   // 2.3 m away …
        await Struck(her, 200);                         // … it follows and strikes again

        await Film("fwd", 18);                          // out of the blow's flinch: a press made in it is lost
        await Tap("ult");                               // the wave, and the bubble starts to grow
        await Press("move_right");
        await Film("cast", 20);
        Input.ActionRelease("move_right");
        await Film("cast", 74);                         // 1.5 s: it forms
        await Film("held", 26);                         // 0.5 s held
        await Tap("attack");                            // into what it caught, while they wind back
        await Film("rew", 50);
        await Tap("attack");
        await Film("rew", 90);
        await Film("after", 70);
    }

    /// <summary>Waits until she has lost HP (a foe struck her), <paramref name="most"/> ticks at most.</summary>
    private async Task Struck(CharacterController her, int most)
    {
        float hp = her.CurrentHP;
        int waited = 0;
        for (; waited < most && her.CurrentHP >= hp; waited++) await Ticks(1);
        GD.Print($"RewindCapture: t{_tick} struck after {waited} ticks: {hp:0.#} -> {her.CurrentHP:0.#}");
    }

    private async Task Step(string action, int ticks)
    {
        await Press(action);
        await Ticks(ticks);
        Input.ActionRelease(action);
    }

    private async Task Ticks(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            _tick++;
        }
    }

    /// <summary>A button goes down at the start of a physics tick, never straight after a
    /// frame was saved: a press made in the draw phase belongs to a process frame that is
    /// already over, and nothing ever sees it as just pressed.</summary>
    private async Task Press(string action)
    {
        await Ticks(1);
        Input.ActionPress(action);
    }

    /// <summary>A press long enough for both loops to see it.</summary>
    private async Task Tap(string action)
    {
        await Press(action);
        await Film("fwd", 3);
        Input.ActionRelease(action);
    }

    private bool _wasRewinding;
    private float _lastWound;
    private string _bubbleStage = "";
    private int _reachedSeen;

    /// <summary>Says in the log when the tape starts and stops, and how much it wound.</summary>
    private void Report()
    {
        RewindTimeline tape = RewindTimeline.Current;
        if (tape == null) return;
        var bubble = GetTree().Root.FindChild("PixolotlTimeBubble", true, false) as PixolotlTimeBubble;
        string stage = bubble == null ? "" : bubble.Stage.ToString();
        if (stage != _bubbleStage)
        {
            _bubbleStage = stage;
            var echoes = GetTree().Root.FindChild("RewindEchoView", true, false) as RewindEchoView;
            if (bubble != null) GD.Print($"RewindCapture: t{_tick} the bubble is {stage}; it caught {bubble.CaughtCount} thing(s), {bubble.CaughtBodies.Count} of them bodies; {echoes?.Trails} trail(s), {echoes?.ShownFigures} figure(s) standing, {echoes?.ReachedFigures} reached");
        }
        var view = GetTree().Root.FindChild("RewindEchoView", true, false) as RewindEchoView;
        if (view != null && view.ReachedFigures != _reachedSeen)
        {
            _reachedSeen = view.ReachedFigures;
            if (_reachedSeen > 0) GD.Print($"RewindCapture: t{_tick} a figure is reached ({_reachedSeen} so far, {view.ShownFigures} on show)");
        }
        if (tape.Rewinding) _lastWound = tape.Rewound;
        if (tape.Rewinding == _wasRewinding) return;
        _wasRewinding = tape.Rewinding;
        Node2D body = (GetTree().CurrentScene as GameManager)?.PlayerBody;
        GD.Print(tape.Rewinding
            ? $"RewindCapture: t{_tick} the tape runs back; {tape.Behind(body):0.00} s of it behind her"
            : $"RewindCapture: t{_tick} the tape stopped after {_lastWound:0.00} s; Shift held: {Input.IsActionPressed("skill1")}");
    }

    private async Task Film(string act, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            await Ticks(1);
            Report();
            if (_tick % _every != 0) continue;
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Image image = GetViewport().GetTexture().GetImage();
            string file = Path.Combine(_out, $"t{_tick:0000}_{act}.png");
            Error error = image.SavePng(file);
            if (error != Error.Ok) GD.PushError($"RewindCapture: could not write {file}: {error}");
        }
    }
}

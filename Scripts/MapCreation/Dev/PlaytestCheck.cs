namespace Fableland.MapCreation.Dev;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Debug;
using Fableland.MapCreation.Data;
using Fableland.MapCreation.Playtest;
using Fableland.UI;

/// <summary>
/// The editor Playtest as a tool (Docs/MapCreation.gdd §7.1a; the owner, 2026-12-13: "In the playtest, the player will
/// not die. There will be a statistic window at the left bottom corner ... the right is you can place a puppet at the
/// current position, and it will take damage"), headless:
///
///  1. The meter's arithmetic (DamageMeter.SelfTest): windows that roll off, the burst DPS, the clearing.
///  2. A normal fight is unchanged: a fighter outside the playtest has no HP floor and dies of a lethal hit.
///  3. In the playtest the player survives: a lethal hit leaves 1 HP and still shows and counts its number; spikes go on
///     hurting at 1 HP, every tick shown and counted; a fall out of the map puts the fighter back at the spawn.
///  4. "You take" clears once 10 s pass without damage; scripted hits roll off the 5 s and 10 s windows, and the burst
///     DPS is the burst's damage over its length — the numbers and the texts the window shows.
///  5. A left press on the window is the window's: the fighter does not swing; the same press off it is a swing.
///  6. The puppet: "Place puppet here" puts one where the fighter stands; it takes a kit's real hits (Pomegraknight's
///     combo, through her controls) and they are "You deal" and the puppet's; it never dies; a burn on it burns at the
///     crab's rate and is counted; it is back to full once 10 s pass without damage; pressed again, the one puppet
///     moves; "Remove puppet" takes it away.
///  7. The window: it rests in the bottom-left corner, moves by a drag of its title bar and stays on the screen
///     however far it is dragged, folds to its title bar and opens again on the screen.
///
/// With <c>-- --shots=/abs/dir</c> in a window it also saves the playtest of a Vanilla Kingdom map with the window open
/// and the puppet being hit (<c>playtest_stats.png</c>), and with the window folded (<c>playtest_stats_minimised.png</c>).
///
///     Godot --headless --path . res://Scenes/MapCreation/PlaytestCheck.tscn      # exit 0 = clean
/// </summary>
public partial class PlaytestCheck : Node
{
    private const int SpeedUp = 8;
    private const int GridW = 60, GridH = 30, FloorRow = 24;
    private const int SpikesX = 30, SpikesY = 22;      // hazard.hc_spikes, 2 × 2 cells on the floor
    private const float SpikeDamage = 12f;             // Scenes/SpikeHazard.tscn

    private readonly List<string> _problems = new();
    private int _checks;
    private string _shots;

    // The pad Pomegraknight wears when the check fights with her: stepped here, before any body runs.
    private readonly VirtualPad _pad = new();

    // The bus, as this check hears it.
    private readonly List<HitCue> _hits = new();
    private readonly List<TickCue> _ticks = new();
    private readonly List<Cue> _cues = new();
    private readonly List<string> _numbers = new();      // the damage numbers popped, by their text
    private MapPlaytestController _playtest;
    private double _lastOnPlayer = -1, _lastOnPuppet = -1;  // the window's clock at the latest damage

    public override void _Process(double delta) => _pad.StepProcess();
    public override void _PhysicsProcess(double delta) => _pad.StepPhysics();

    public override void _Ready()
    {
        ProcessPriority = -100;
        ProcessPhysicsPriority = -100;
        CallDeferred(MethodName.Begin);
    }

    private async void Begin()
    {
        GetTree().CurrentScene = null;      // each stage below is the scene on show in its turn
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shots=", StringComparison.Ordinal)) _shots = arg["--shots=".Length..].Trim('"');
        if (DisplayServer.GetName() == "headless") _shots = null;
        if (_shots != null) Directory.CreateDirectory(_shots);

        int ticksPerSecond = Engine.PhysicsTicksPerSecond;
        double timeScale = Engine.TimeScale;
        CueBus.HitLanded += OnHit;
        CueBus.TickLanded += OnTick;
        CueBus.Raised += OnCue;
        GetTree().NodeAdded += OnNodeAdded;
        try
        {
            Absorb("meter", DamageMeter.SelfTest());
            Engine.PhysicsTicksPerSecond = ticksPerSecond * SpeedUp;
            Engine.TimeScale = SpeedUp;
            await Ticks(1);
            await CheckANormalFightStillDies();
            if (await OpenPlaytest(StagedMap()))
            {
                await CheckThePlayerSurvives();
                await CheckYouTakeClears();
                await CheckTheWindowsRollOff();
                await CheckAClickOnTheWindowIsNotASwing();
                await CheckThePuppet();
                await CheckDragAndFold();
            }
            await ClosePlaytest();
            if (_shots != null)
            {
                Engine.PhysicsTicksPerSecond = ticksPerSecond;
                Engine.TimeScale = timeScale;
                await TakeShots();
            }
        }
        catch (Exception e)
        {
            _problems.Add("the check threw: " + e);
        }
        finally
        {
            Engine.PhysicsTicksPerSecond = ticksPerSecond;
            Engine.TimeScale = timeScale;
            Input.ActionRelease("attack");
            CueBus.HitLanded -= OnHit;
            CueBus.TickLanded -= OnTick;
            CueBus.Raised -= OnCue;
            GetTree().NodeAdded -= OnNodeAdded;
        }

        foreach (string p in _problems) GD.Print("FAIL  " + p);
        GD.Print(_problems.Count == 0
            ? $"PlaytestCheck: OK ({_checks} checks)"
            : $"PlaytestCheck: {_problems.Count} problem(s) in {_checks} checks");
        GetTree().Quit(_problems.Count == 0 ? 0 : 1);
    }

    // ── the bus ─────────────────────────────────────────────────────────────────────

    private DamageStatsWindow Window => _playtest?.Stats;
    private CharacterController Player => _playtest?.Player;

    private void OnHit(HitCue hit)
    {
        _hits.Add(hit);
        if (Window == null) return;
        if (Player != null && ReferenceEquals(hit.Victim, Player) && hit.Damage > 0f) _lastOnPlayer = Window.Now;
        if (_playtest.Puppet != null && ReferenceEquals(hit.Victim, _playtest.Puppet) && hit.Damage > 0f) _lastOnPuppet = Window.Now;
    }

    private void OnTick(TickCue tick)
    {
        _ticks.Add(tick);
        if (Window == null) return;
        if (Player != null && ReferenceEquals(tick.Victim, Player)) _lastOnPlayer = Window.Now;
        if (_playtest.Puppet != null && ReferenceEquals(tick.Victim, _playtest.Puppet)) _lastOnPuppet = Window.Now;
    }

    private void OnCue(Cue cue) => _cues.Add(cue);

    private void OnNodeAdded(Node node)
    {
        // DamageNumberManager.Pop: a Label in a Node2D drawn over everything, put in the scene on show.
        if (node is Label label && label.GetParent() is Node2D { ZIndex: 100 }) _numbers.Add(label.Text);
    }

    // ── 2. a normal fight ───────────────────────────────────────────────────────────

    private async Task CheckANormalFightStillDies()
    {
        var stage = new Node2D { Name = "NormalFight" };
        GetTree().Root.AddChild(stage);
        GetTree().CurrentScene = stage;
        var fighter = ResourceLoader.Load<PackedScene>("res://Scenes/Pomegraknight.tscn").Instantiate<CharacterController>();
        fighter.UseControls(new VirtualPad());
        fighter.ShowDebugRanges = false;
        stage.AddChild(fighter);
        await Ticks(2);
        Expect(fighter.HpFloor <= 0f, $"normal fight: a fighter outside the playtest has no HP floor ({fighter.HpFloor})");
        fighter.TakeHit(new HitInfo(fighter.MaxHP * 3f, Vector2.Zero), fighter.GlobalPosition);
        Expect(fighter.IsDefeated && fighter.CurrentHP <= 0f,
            $"normal fight: a lethal hit still kills a fighter outside the playtest (HP {fighter.CurrentHP}, defeated {fighter.IsDefeated})");
        GD.Print($"  normal   outside the playtest a lethal hit kills (HP {fighter.CurrentHP}, defeated {fighter.IsDefeated})");
        await Free(stage);
    }

    // ── 3. the player survives ──────────────────────────────────────────────────────

    private static MapDocument StagedMap()
    {
        MapDocument doc = MapDocument.CreateNew("Playtest check");
        MapLayerData field = doc.Layers.Find(l => l.Role == MapLayerData.RoleBattlefield);
        field.GridW = GridW;
        field.GridH = GridH;
        for (int x = 0; x < GridW; x++) field.Tiles.Add(new PlacedTile { DefId = "ground.stone", X = x, Y = FloorRow });
        field.Tiles.Add(new PlacedTile { DefId = "spawn.character", X = 10, Y = FloorRow - 2 });
        field.Tiles.Add(new PlacedTile { DefId = "hazard.hc_spikes", X = SpikesX, Y = SpikesY });
        return doc;
    }

    private async Task<bool> OpenPlaytest(MapDocument doc)
    {
        _playtest = new MapPlaytestController();
        _playtest.Initialize(doc);
        GetTree().Root.AddChild(_playtest);
        GetTree().CurrentScene = _playtest;
        Expect(_playtest.Player != null && _playtest.Stats != null, "playtest: it has a fighter and a statistics window");
        if (_playtest.Player == null || _playtest.Stats == null) return false;
        _playtest.Player.ShowDebugRanges = false;
        _spawn = _playtest.Player.GlobalPosition;
        await Ticks(2);
        Expect(await Until(() => _playtest.Player.IsOnFloor(), 240), "playtest: the fighter lands on the floor");
        return true;
    }

    private Vector2 _spawn;

    private async Task CheckThePlayerSurvives()
    {
        CharacterController player = Player;
        DamageStatsWindow window = Window;
        float max = player.MaxHP, lethal = max * 3f;

        // A lethal hit.
        _numbers.Clear();
        int hits = _hits.Count;
        player.TakeHit(new HitInfo(lethal, Vector2.Zero), player.GlobalPosition);
        Expect(!player.IsDefeated && Mathf.IsEqualApprox(player.CurrentHP, 1f),
            $"survive: a lethal hit ({lethal}) leaves the player at 1 HP, alive (HP {player.CurrentHP}, defeated {player.IsDefeated})");
        HitCue blow = _hits.Count > hits ? _hits[^1] : default;
        Expect(ReferenceEquals(blow.Victim, player) && Mathf.IsEqualApprox(blow.Damage, lethal) && !blow.Killed,
            $"survive: the lethal hit still lands as a hit cue of its whole damage, not a kill ({blow.Damage}, killed {blow.Killed})");
        Expect(_numbers.Contains(Mathf.RoundToInt(lethal).ToString()), $"survive: the lethal hit shows its number ({string.Join(",", _numbers)})");
        Expect(Near(window.Taken.Last5(window.Now), lethal), $"survive: \"You take\" counts the lethal hit whole ({window.Taken.Last5(window.Now)})");

        // Spikes at 1 HP: they go on hurting, every tick shown and counted, and HP stays at 1. The ticks are
        // counted by the numbers they show (DamageNumberManager), not by the bus the window hears: a window
        // that hears nothing must not pass by counting nothing.
        _numbers.Clear();
        int ticks = _ticks.Count;
        double takenBefore = window.Taken.Last10(window.Now);
        player.GlobalPosition = SpikesMiddle();
        bool three = await Until(() => Twelves() >= 3, 60 * 4);
        int n = Twelves();
        Expect(three, $"survive: standing on spikes at 1 HP the player is still hurt every 0.5 s, each tick showing its 12 ({n} in 4 s)");
        Expect(!player.IsDefeated && Mathf.IsEqualApprox(player.CurrentHP, 1f),
            $"survive: at 1 HP the spikes cannot take the last point (HP {player.CurrentHP}, defeated {player.IsDefeated})");
        int told = 0;
        bool allTwelve = true;
        for (int i = ticks; i < _ticks.Count; i++)
        {
            if (!ReferenceEquals(_ticks[i].Victim, player)) continue;
            told++;
            allTwelve &= _ticks[i].Source == HurtSource.Hazard && Mathf.IsEqualApprox(_ticks[i].Damage, SpikeDamage);
        }
        Expect(told == n && allTwelve, $"survive: every spike tick is told on the bus (TickLanded) as a hazard's 12 ({told} told for {n} shown)");
        double grew = window.Taken.Last10(window.Now) - takenBefore;
        Expect(Near(grew, n * SpikeDamage), $"survive: \"You take\" grew by the spikes' ticks ({grew:0.#} for {n} × 12)");
        GD.Print($"  survive  a lethal hit of {lethal} leaves 1 HP; {n} spike ticks at 1 HP, HP {player.CurrentHP}; You take {window.Taken.Last10(window.Now):0}");

        // A fall out of the map: back at the spawn (a respawn: full HP, its grace), no death.
        int falls = _playtest.FallsCaught;
        player.GlobalPosition = new Vector2(Units.Px(15f), GridH * MapGrid.PixelsPerCell + Units.Px(6f));
        bool caught = await Until(() => _playtest.FallsCaught > falls, 30);
        Expect(caught && player.GlobalPosition.DistanceTo(_spawn) < Units.Px(0.5f) && !player.IsDefeated,
            $"fall: a fall out of the map puts the fighter back at the spawn ({player.GlobalPosition.DistanceTo(_spawn) / Units.PixelsPerMeter:0.00} m from it, caught {caught})");
        Expect(Mathf.IsEqualApprox(player.CurrentHP, max), $"fall: back at the spawn with full HP, as a respawn ({player.CurrentHP} of {max})");
        GD.Print($"  fall     a fall 6 m under the map's bottom is caught: the fighter is back at the spawn, HP {player.CurrentHP}");
        await Until(() => player.IsOnFloor(), 240);
    }

    private int Twelves() => _numbers.FindAll(t => t == "12").Count;

    private static Vector2 SpikesMiddle()
    {
        float cell = MapGrid.PixelsPerCell;
        return new Vector2((SpikesX + 1) * cell, FloorRow * cell - Units.PlayerHeightPx * 0.5f - 2f);
    }

    // ── 4. the numbers ──────────────────────────────────────────────────────────────

    private async Task CheckYouTakeClears()
    {
        DamageStatsWindow window = Window;
        double last = _lastOnPlayer;
        Expect(last >= 0, "clears: the check heard the player's last damage");
        await UntilNow(last + 9.5);
        double now = window.Now;
        Expect(window.Taken.Last10(now) > 0 && window.Taken.Dps(now) > 0,
            $"clears: 9.5 s after the last damage \"You take\" still shows it (10 s {window.Taken.Last10(now):0}, DPS {window.Taken.Dps(now):0.0})");
        await UntilNow(last + 10.2);
        now = window.Now;
        window.Refresh();
        Expect(window.Taken.Last5(now) == 0 && window.Taken.Last10(now) == 0 && window.Taken.Dps(now) == 0,
            $"clears: once 10 s pass without damage \"You take\" reads 0 ({window.Taken.Last5(now)}, {window.Taken.Last10(now)}, {window.Taken.Dps(now)})");
        Expect(window.ValueText("take.5") == "0" && window.ValueText("take.10") == "0" && window.ValueText("take.dps") == "0.0",
            $"clears: and so does its text ({window.ValueText("take.5")}, {window.ValueText("take.10")}, {window.ValueText("take.dps")})");
        GD.Print("  clears   \"You take\" still reads 9.5 s after the last damage and is 0 at 10.2 s");
    }

    private async Task CheckTheWindowsRollOff()
    {
        CharacterController player = Player;
        DamageStatsWindow window = Window;
        double t0 = window.Now;
        player.TakeHit(new HitInfo(30f, Vector2.Zero), player.GlobalPosition);
        ExpectTake("at 0 s, one hit of 30", 30, 30, 30.0);
        await UntilNow(t0 + 3.0);
        double t1 = window.Now;
        player.TakeHit(new HitInfo(20f, Vector2.Zero), player.GlobalPosition);
        double dps = 50.0 / Math.Max(1.0, t1 - t0);
        ExpectTake("at 3 s, a second hit of 20", 50, 50, dps);
        await UntilNow(t0 + 5.5);
        ExpectTake("at 5.5 s, the first hit has left the 5 s window", 20, 50, dps);
        await UntilNow(t0 + 10.5);
        ExpectTake("at 10.5 s, the first hit has left the 10 s window; DPS holds", 0, 20, dps);
        await UntilNow(t1 + 10.2);
        ExpectTake("10.2 s after the latest hit, everything clears", 0, 0, 0);
        GD.Print($"  windows  30 at 0 s and 20 at 3 s: 30/30/30.0 → 50/50/{dps:0.0} → 20/50 → 0/20 → 0/0/0.0");
    }

    private void ExpectTake(string when, double five, double ten, double dps)
    {
        DamageStatsWindow window = Window;
        double now = window.Now;
        window.Refresh();
        Expect(Near(window.Taken.Last5(now), five) && Near(window.Taken.Last10(now), ten) && Math.Abs(window.Taken.Dps(now) - dps) < 0.05,
            $"windows: {when}: You take reads {window.Taken.Last5(now):0.#} / {window.Taken.Last10(now):0.#} / DPS {window.Taken.Dps(now):0.00}, not {five} / {ten} / {dps:0.00}");
        string want = FormattableString.Invariant($"{five:#,0}|{ten:#,0}|{Math.Round(dps, 1):#,0.0}");
        string got = $"{window.ValueText("take.5")}|{window.ValueText("take.10")}|{window.ValueText("take.dps")}";
        Expect(got == want, $"windows: {when}: the window shows {got}, not {want}");
    }

    // ── 5. a click on the window ────────────────────────────────────────────────────

    private async Task CheckAClickOnTheWindowIsNotASwing()
    {
        CharacterController player = Player;
        DamageStatsWindow window = Window;
        Expect(player.Controls is PointerGuardedControls, $"pointer: the playtest's fighter wears guarded controls ({player.Controls?.GetType().Name})");
        await Ticks(60);          // a full magazine, no stun

        Vector2 onWindow = window.GetGlobalRect().Position + new Vector2(DamageStatsWindow.Width * 0.25f, DamageStatsWindow.TitleHeight + 120f);
        int swings = Swings();
        await PressAttackWithMouseAt(onWindow);
        await Ticks(30);
        Expect(Swings() == swings, $"pointer: a left press on the statistics window is the window's: no swing ({Swings() - swings})");

        Vector2 view = window.GetViewportRect().Size;
        Vector2 offWindow = new(view.X * 0.6f, view.Y * 0.3f);
        Expect(!window.GetGlobalRect().HasPoint(offWindow), "pointer: the premise, the second press is off the window");
        await PressAttackWithMouseAt(offWindow);
        bool swung = await Until(() => Swings() > swings, 30);
        Expect(swung, "pointer: the same press off the window is a swing");
        GD.Print($"  pointer  a press on the window: no swing; off it: {(swung ? "a swing" : "no swing")}");
        await Ticks(60);
    }

    /// <summary>A left press as the OS gives it: the mouse button's event reaches the window (pushed into the
    /// viewport), and the InputMap's Attack is down for it (the left button is Attack), then both let go.</summary>
    private async Task PressAttackWithMouseAt(Vector2 at)
    {
        await Frames(1);
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true,
        }, true);
        Input.ActionPress("attack");
        await Frames(3);
        Input.ActionRelease("attack");
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false,
        }, true);
        await Frames(1);
    }

    private int Swings()
    {
        int n = 0;
        foreach (Cue cue in _cues) if (cue.Action == "ba.swing" && ReferenceEquals(cue.Source, Player)) n++;
        return n;
    }

    // ── 6. the puppet ───────────────────────────────────────────────────────────────

    private async Task CheckThePuppet()
    {
        CharacterController player = Player;
        DamageStatsWindow window = Window;
        player.UseControls(_pad);

        // "Place puppet here", pressed as a hand presses it.
        Vector2 feet = player.Feet;
        await Click(window.PlaceButton);
        TrainingPuppet puppet = _playtest.Puppet;
        Expect(puppet != null && Puppets() == 1, $"puppet: \"Place puppet here\" puts one puppet in the map ({Puppets()})");
        if (puppet == null) return;
        Vector2 puppetFeet = puppet.GlobalPosition + new Vector2(0f, TrainingPuppet.FeetBelowMiddle);
        Expect(puppetFeet.DistanceTo(feet) < 2f, $"puppet: it stands where the fighter's feet are ({puppetFeet} for {feet})");
        Expect(ReferenceEquals(window.Puppet, puppet) && window.ValueText("puppet.hp") == "10,000 / 10,000" && !window.RemoveButton.Disabled,
            $"puppet: the window shows it ({window.ValueText("puppet.hp")}) and can remove it");
        Expect(puppet.IsInGroup(CombatTargets.EnemyGroup) && !puppet.IsInGroup("foe") && puppet.GetCollisionLayerValue(Units.LayerFoes),
            "puppet: it is a foe-side target (the enemy group, the Foes layer) and no foe of the spawn cap");
        await CheckDbgShowsThePuppet(puppet);

        // A kit's real hits: Pomegraknight's combo, through her controls, from 1.6 m to its left.
        player.GlobalPosition = new Vector2(puppet.GlobalPosition.X - Units.Px(1.6f), player.GlobalPosition.Y);
        _pad.Hold(ControlAction.MoveRight);
        await Ticks(2);
        _pad.Hold(ControlAction.MoveRight, false);
        await Until(() => player.IsOnFloor(), 120);
        await Ticks(50);          // past a reload
        double dealtBefore = window.Dealt.Last10(window.Now);
        var mine = new List<HitCue>();
        for (int stage = 1; stage <= 3; stage++)
        {
            int before = OnPuppet().Count;
            _pad.Tap(ControlAction.Attack);
            bool landed = await Until(() => OnPuppet().Count > before, 60);
            Expect(landed, $"puppet: slash {stage} of Pomegraknight's combo lands on it");
            if (landed) mine.Add(OnPuppet()[^1]);
            await Ticks(18);
        }
        double sum = 0;
        foreach (HitCue h in mine) sum += h.Damage;
        bool hers = mine.Count == 3 && mine.TrueForAll(h => ReferenceEquals(h.Attacker, player) && h.AttackAction == "ba" && h.Damage > 0f);
        Expect(hers, $"puppet: the hits are her basic attack's ({string.Join(", ", mine.ConvertAll(h => $"{h.AttackAction}#{h.AttackVariant} {h.Damage}"))})");
        Expect(Near(puppet.CurrentHp, TrainingPuppet.FullHp - sum), $"puppet: it lost what the hits dealt ({puppet.CurrentHp} = {TrainingPuppet.FullHp} − {sum})");
        double now = window.Now;
        window.Refresh();
        Expect(Near(window.PuppetTaken.Last5(now), sum) && Near(window.Dealt.Last10(now) - dealtBefore, sum),
            $"puppet: the hits are the puppet's and \"You deal\" ({window.PuppetTaken.Last5(now)} and {window.Dealt.Last10(now) - dealtBefore}, for {sum})");
        Expect(window.ValueText("puppet.5") == FormattableString.Invariant($"{sum:#,0}") && window.ValueText("puppet.hp") == FormattableString.Invariant($"{Math.Ceiling(puppet.CurrentHp):#,0} / 10,000"),
            $"puppet: its column shows them ({window.ValueText("puppet.5")}, {window.ValueText("puppet.hp")})");
        GD.Print($"  puppet   Pomegraknight's combo on it: {string.Join(" + ", mine.ConvertAll(h => h.Damage.ToString()))} = {sum}; DPS {window.PuppetTaken.Dps(now):0.0}");

        // A kit's burn on it burns at the crab's rate — measured by the HP it costs, not by the bus — and the
        // window counts what it cost, for the puppet and for "You deal".
        float rate = Balance.Section<FoeBodyNumbers>(TrainingPuppet.BurnRateFrom, "body").BurnDamagePerSec;
        float hpBefore = puppet.CurrentHp;
        double puppetBefore = window.PuppetTaken.Last10(window.Now), dealtBefore2 = window.Dealt.Last10(window.Now);
        puppet.SetBurning(1f);
        await UntilNow(window.Now + 1.4);
        double burned = hpBefore - puppet.CurrentHp;
        Expect(Math.Abs(burned - rate) < 0.5 && !puppet.IsBurning, $"puppet: a 1 s burn on it costs the crab's {rate}/s ({burned:0.00} HP)");
        now = window.Now;
        Expect(Near(window.PuppetTaken.Last10(now) - puppetBefore, burned, 0.01) && Near(window.Dealt.Last10(now) - dealtBefore2, burned, 0.01),
            $"puppet: the burn is the puppet's and \"You deal\" ({window.PuppetTaken.Last10(now) - puppetBefore:0.00}, {window.Dealt.Last10(now) - dealtBefore2:0.00} for {burned:0.00})");
        GD.Print($"  burn     a 1 s burn: {burned:0.00} HP at the crab's {rate}/s, counted for the puppet and for You deal");

        // It never dies.
        puppet.TakeHit(new HitInfo(TrainingPuppet.FullHp * 5f).From(player, "check"), player.GlobalPosition);
        await Ticks(2);
        bool died = _cues.Exists(c => c.Action == "death" && ReferenceEquals(c.Source, puppet));
        Expect(IsInstanceValid(puppet) && !puppet.IsQueuedForDeletion() && Mathf.IsEqualApprox(puppet.CurrentHp, 1f) && !died
               && puppet.IsInGroup(CombatTargets.EnemyGroup),
            $"puppet: a blow of five times its HP leaves it at 1 HP: it never dies (HP {puppet.CurrentHp}, a death cue {died})");

        // Back to full once 10 s pass without damage, and not before.
        double last = _lastOnPuppet;
        await UntilNow(last + 9.5);
        Expect(puppet.CurrentHp < TrainingPuppet.FullHp, $"puppet: 9.5 s without damage it is not yet back to full ({puppet.CurrentHp})");
        await UntilNow(last + 10.3);
        now = window.Now;
        window.Refresh();
        Expect(Mathf.IsEqualApprox(puppet.CurrentHp, TrainingPuppet.FullHp), $"puppet: once 10 s pass without damage it is back to full ({puppet.CurrentHp})");
        Expect(window.PuppetTaken.Last10(now) == 0 && window.PuppetTaken.Dps(now) == 0 && window.ValueText("puppet.dps") == "0.0"
               && window.ValueText("puppet.hp") == "10,000 / 10,000",
            $"puppet: and its column has cleared ({window.ValueText("puppet.5")}, {window.ValueText("puppet.10")}, {window.ValueText("puppet.dps")}, {window.ValueText("puppet.hp")})");
        GD.Print($"  recover  9.5 s quiet: HP below full; 10.3 s: {puppet.CurrentHp}");

        // Pressed again, the one puppet moves to the fighter.
        player.GlobalPosition += new Vector2(Units.Px(6f), 0f);
        await Ticks(2);
        await Until(() => player.IsOnFloor(), 120);
        Vector2 newFeet = player.Feet;
        await Click(window.PlaceButton);
        Vector2 movedFeet = puppet.GlobalPosition + new Vector2(0f, TrainingPuppet.FeetBelowMiddle);
        Expect(Puppets() == 1 && ReferenceEquals(_playtest.Puppet, puppet) && movedFeet.DistanceTo(newFeet) < 2f,
            $"puppet: pressed again, the one puppet moves to the fighter ({Puppets()} puppet(s), {movedFeet.DistanceTo(newFeet):0.0} px off)");

        // "Remove puppet".
        await Click(window.RemoveButton);
        await Frames(2);
        window.Refresh();
        Expect(Puppets() == 0 && _playtest.Puppet == null && window.Puppet == null && window.ValueText("puppet.5") == "—"
               && window.ValueText("puppet.hp") == "—" && window.RemoveButton.Disabled,
            $"puppet: \"Remove puppet\" takes it away ({Puppets()} left; the column reads {window.ValueText("puppet.5")})");
        GD.Print("  one      pressed again the one puppet moved to the fighter; Remove took it away");
        player.UseControls(new PointerGuardedControls(PlayerControls.Instance, () => window.OwnsPointer));
        _pad.ReleaseAll();
    }

    /// <summary>With DBG on every collider is drawn (Scripts/Debug/CollisionOverlay.cs): the puppet's box is listed,
    /// coloured as a foe's, as any body on the Foes layer is — nothing of the overlay names it.</summary>
    private async Task CheckDbgShowsThePuppet(TrainingPuppet puppet)
    {
        SetDebug(true);
        CollisionOverlay overlay = null;
        for (int i = 0; i < 30 && overlay == null; i++)
        {
            overlay = DebugManager.Instance?.Collisions;
            if (overlay == null) await Frames(1);
        }
        overlay?.Refresh();
        CollisionOverlay.Entry box = null;
        if (overlay != null)
            foreach (CollisionOverlay.Entry e in overlay.Entries)
                if (ReferenceEquals(e.Owner, puppet)) box = e;
        Expect(box != null && box.Kind == CollisionOverlay.KindFoe && box.Moves,
            $"puppet: with DBG on its box is drawn as a foe's ({(overlay == null ? "no overlay" : box == null ? "not listed" : box.Kind)})");
        SetDebug(false);
        await Frames(2);
    }

    /// <summary>Debug mode on or off, as its button turns it.</summary>
    private static void SetDebug(bool on)
    {
        DebugManager debug = DebugManager.Instance;
        if (debug == null || debug.Enabled == on) return;
        foreach (Node child in debug.GetChildren())
            if (child is Button button && button.Text.StartsWith("DBG", StringComparison.Ordinal))
            {
                button.EmitSignal(BaseButton.SignalName.Pressed);
                return;
            }
    }

    private List<HitCue> OnPuppet()
    {
        var found = new List<HitCue>();
        TrainingPuppet puppet = _playtest?.Puppet;
        foreach (HitCue h in _hits) if (puppet != null && ReferenceEquals(h.Victim, puppet) && h.Damage > 0f) found.Add(h);
        return found;
    }

    private int Puppets()
    {
        int n = 0;
        void Walk(Node node)
        {
            if (node is TrainingPuppet p && !p.IsQueuedForDeletion()) n++;
            foreach (Node child in node.GetChildren()) Walk(child);
        }
        Walk(GetTree().Root);
        return n;
    }

    // ── 7. the window ───────────────────────────────────────────────────────────────

    private async Task CheckDragAndFold()
    {
        DamageStatsWindow window = Window;
        Vector2 view = window.GetViewportRect().Size;
        float full = DamageStatsWindow.TitleHeight + DamageStatsWindow.BodyHeight;
        Rect2 rect = window.GetGlobalRect();
        Expect(Mathf.IsEqualApprox(rect.Position.X, DamageStatsWindow.EdgeMargin) && Mathf.Abs(rect.End.Y - (view.Y - DamageStatsWindow.EdgeMargin)) < 0.5f,
            $"window: it rests in the bottom-left corner, 16 px from both edges ({rect} in {view})");

        Vector2 at = window.Position;
        await Drag(new Vector2(120f, -80f));
        Expect(window.Position.DistanceTo(at + new Vector2(120f, -80f)) < 0.5f, $"window: a drag of its title bar moves it as far ({window.Position - at})");

        await Drag(new Vector2(-5000f, 5000f));
        Expect(OnScreen(window) && window.Position.DistanceTo(new Vector2(0f, view.Y - full)) < 0.5f,
            $"window: dragged far past the bottom-left it stops at the screen's corner ({window.GetGlobalRect()} in {view})");
        await Drag(new Vector2(5000f, -5000f));
        Expect(OnScreen(window) && window.Position.DistanceTo(new Vector2(view.X - DamageStatsWindow.Width, 0f)) < 0.5f,
            $"window: dragged far past the top-right it stops at the screen's corner ({window.GetGlobalRect()} in {view})");
        await Drag(new Vector2(-300f, 200f));

        // Fold, and open again.
        at = window.Position;
        await Click(window.MinimizeButton);
        Expect(window.Minimized && Mathf.IsEqualApprox(window.Size.Y, DamageStatsWindow.TitleHeight) && !window.GetNode<Control>("Body").Visible
               && window.Position.DistanceTo(at) < 0.5f,
            $"window: – folds it to its title bar, which stays where it was (minimised {window.Minimized}, {window.Size.Y} px tall)");
        await Drag(new Vector2(0f, 5000f));
        Expect(Mathf.Abs(window.Position.Y - (view.Y - DamageStatsWindow.TitleHeight)) < 0.5f, $"window: folded, it goes down to the screen's bottom ({window.Position.Y})");
        await Click(window.MinimizeButton);
        Expect(!window.Minimized && Mathf.IsEqualApprox(window.Size.Y, full) && window.GetNode<Control>("Body").Visible && OnScreen(window)
               && Mathf.Abs(window.GetGlobalRect().End.Y - view.Y) < 0.5f,
            $"window: opened at the screen's bottom it rises to stay on the screen ({window.GetGlobalRect()} in {view})");
        GD.Print($"  window   rests at {rect.Position}; dragged, stopped at the corners; folded to {DamageStatsWindow.TitleHeight} px and opened on the screen");
    }

    private static bool OnScreen(Control c)
    {
        Rect2 r = c.GetGlobalRect();
        Vector2 view = c.GetViewportRect().Size;
        return r.Position.X >= -0.01f && r.Position.Y >= -0.01f && r.End.X <= view.X + 0.01f && r.End.Y <= view.Y + 0.01f;
    }

    /// <summary>Drag the window by its title bar (left of its – button) by <paramref name="by"/>, in four moves —
    /// all pushed in one frame: in a window the system's own cursor sends events between frames, and one of
    /// them in the middle of a drag would move the window to wherever that cursor is.</summary>
    private async Task Drag(Vector2 by)
    {
        Vector2 from = Window.GetGlobalRect().Position + new Vector2(60f, DamageStatsWindow.TitleHeight * 0.5f);
        GetViewport().PushInput(new InputEventMouseMotion { Position = from, GlobalPosition = from }, true);
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = from, GlobalPosition = from, ButtonIndex = MouseButton.Left, ButtonMask = MouseButtonMask.Left, Pressed = true,
        }, true);
        for (int i = 1; i <= 4; i++)
        {
            Vector2 p = from + by * (i / 4f);
            GetViewport().PushInput(new InputEventMouseMotion
            {
                Position = p, GlobalPosition = p, Relative = by / 4f, ButtonMask = MouseButtonMask.Left,
            }, true);
        }
        Vector2 end = from + by;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = end, GlobalPosition = end, ButtonIndex = MouseButton.Left, Pressed = false,
        }, true);
        await Frames(1);
    }

    /// <summary>A click on a control's middle, as a hand gives it: move, press, let go.</summary>
    private async Task Click(Control control)
    {
        Vector2 at = control.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await Frames(1);
        foreach (bool pressed in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
            {
                Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left,
                ButtonMask = pressed ? MouseButtonMask.Left : 0, Pressed = pressed,
            }, true);
        await Frames(2);
    }

    // ── the pictures ────────────────────────────────────────────────────────────────

    private async Task TakeShots()
    {
        MapDocument doc = MapJson.Load(ProjectSettings.GlobalizePath("res://Maps/vk_market_day.json"), out _);
        Expect(doc != null, "shots: the Vanilla Kingdom map loads");
        if (doc == null || !await OpenPlaytest(doc)) return;
        CharacterController player = Player;
        DamageStatsWindow window = Window;
        await Ticks(60);

        // Out of the window's corner first (this map's spawn is under it): walk into the market.
        player.UseControls(_pad);
        _pad.Hold(ControlAction.MoveRight);
        await Ticks(110);
        _pad.Hold(ControlAction.MoveRight, false);
        await Ticks(40);
        await Click(window.PlaceButton);
        _pad.Hold(ControlAction.MoveLeft);
        await Ticks(16);
        _pad.Hold(ControlAction.MoveLeft, false);
        await Ticks(30);
        _pad.Hold(ControlAction.MoveRight);
        await Ticks(1);
        _pad.Hold(ControlAction.MoveRight, false);
        await Ticks(30);
        player.TakeHit(new HitInfo(18f, Vector2.Zero), player.GlobalPosition);   // something in "You take" too
        await Ticks(40);
        int landed = 0;
        for (int stage = 1; stage <= 3; stage++)
        {
            int before = OnPuppet().Count;
            _pad.Tap(ControlAction.Attack);
            if (await Until(() => OnPuppet().Count > before, 90)) landed++;
            if (stage < 3) await Ticks(18);
        }
        GD.Print($"  shot     the combo landed {landed} of 3 slashes on the puppet");
        await Ticks(2);
        await Shot("playtest_stats");
        await Click(window.MinimizeButton);
        await Ticks(30);
        await Shot("playtest_stats_minimised");
        await ClosePlaytest();
    }

    /// <summary>Save what the window shows. The tree is paused while it waits for the frames to be drawn: a
    /// window in the background is drawn seldom, and game time going on meanwhile would move the moment (a
    /// puppet back to full in the picture of its being hit).</summary>
    private async Task Shot(string name)
    {
        if (_shots == null) return;
        bool paused = GetTree().Paused;
        GetTree().Paused = true;
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = GetViewport().GetTexture().GetImage();
        image.SavePng(Path.Combine(_shots, name + ".png"));
        GetTree().Paused = paused;
        GD.Print($"  shot     {name}.png");
    }

    // ── helpers ─────────────────────────────────────────────────────────────────────

    private async Task ClosePlaytest()
    {
        if (_playtest == null) return;
        _pad.ReleaseAll();
        if (GetTree().CurrentScene == _playtest) GetTree().CurrentScene = null;
        _playtest.QueueFree();
        _playtest = null;
        await Frames(3);
    }

    private async Task Free(Node scene)
    {
        if (GetTree().CurrentScene == scene) GetTree().CurrentScene = null;
        scene.QueueFree();
        await Frames(3);
    }

    private void Expect(bool ok, string what)
    {
        _checks++;
        if (!ok) _problems.Add(what);
    }

    private void Absorb(string suite, List<string> failures)
    {
        _checks++;
        foreach (string failure in failures) _problems.Add(suite + ": " + failure);
    }

    private static bool Near(double a, double b, double tolerance = 0.001) => Math.Abs(a - b) <= tolerance;

    private async Task Ticks(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Wait for something to happen, with a budget in ticks. Never a fixed count.</summary>
    private async Task<bool> Until(Func<bool> done, int maxTicks)
    {
        for (int i = 0; i < maxTicks && !done(); i++) await Ticks(1);
        return done();
    }

    /// <summary>Wait until the window's clock reads <paramref name="t"/> (bounded: 30 game seconds at most).</summary>
    private async Task UntilNow(double t)
    {
        for (int i = 0; i < 60 * 30 && Window != null && Window.Now < t; i++) await Ticks(1);
    }
}

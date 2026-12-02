namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;

/// <summary>
/// The field's tape and Pixolotl's Shift (Pixolotl.gdd; <see cref="RewindTimeline"/>), on the
/// boss check's stage of plain colliders:
///
/// 1. <b>Before and after her show-up.</b> A seed (the player's side, as if another
///    protagonist had fired it before a Tab switch) and a coin (the other side) are in flight
///    when her body comes to the field; a second seed and a volley of her own bubbles are
///    fired after. Shift held to the end: every tick each thing is ON the path it flew, going
///    back along it; nobody jumps; what was fired after her show-up is unspawned where it was
///    born; she stops where she showed up; what was older stands exactly where it was at that
///    moment and then flies on exactly as it did. Half the HP she lost since comes back.
/// 2. <b>Let go early.</b> She stops part-way along her own path, and the tape behind her is
///    shorter by what was wound.
/// 3. <b>The tape's own end.</b> On the field longer than the tape, she goes back the tape's
///    3 s and no further; a foe is walked back along its path with her, and keeps its wounds.
/// 4. <b>Every other kind.</b> Sifu Pangda's bottle, a prison pumpkin, the Asura's fire wave,
///    Māra's noose and chain hook, a seagull's poop and the tsunami: each is on its own path
///    all through a rewind, stands on one of its own samples when Shift is let go, and then
///    goes on exactly as it did the first time.
/// 5. <b>Cost.</b> A full field on the tape (64 shots, 12 foes), measured against T40.
/// </summary>
public partial class BossFightCheck
{
    private const string PixolotlScene = "res://Scenes/Pixolotl.tscn";
    private const string SeedScene = "res://Scenes/PomeSeed.tscn";

    private async Task ProbeTheTape()
    {
        RewindTimeline tape = RewindTimeline.Ensure(this, CharacterTable.Pixolotl.TapeSeconds);
        await Ticks(2);          // it is added deferred
        Expect(tape != null && tape.IsInsideTree(), "the tape: asked for, it is not in the tree two ticks later");
        if (tape == null || !tape.IsInsideTree()) return;
        Expect(RewindTapeView.ShaderCompiles(), "the tape: the view's rewind treatment does not compile");

        Node2D stage = BuildStage(0f, 6000f * Dp);
        await TapeAroundHerShowUp(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeLetGoAndTapeEnd(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeOfEveryKind(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeCost(stage, tape);
        await Strike(stage);
    }

    /// <summary>She comes to the field in the air, as after a Tab switch in a jump: a point of
    /// open air is one she can be put back at exactly (one inside the floor is not — her
    /// arrival moves her to the nearest free spot).</summary>
    private Pixolotl PadPixolotl(Node2D stage, float x, out VirtualPad pad)
    {
        Pixolotl body = Spawn<Pixolotl>(stage, PixolotlScene, new Vector2(x, FloorY - Units.Px(3f)));
        pad = new VirtualPad();
        body.UseControls(pad);
        _pads.Add(pad);
        return body;
    }

    private static PomeSeed ThrowSeed(Node2D stage, Vector2 at, Vector2 velocity)
    {
        PomeSeed seed = Spawn<PomeSeed>(stage, SeedScene, at);
        seed.Init(velocity, null, false);
        return seed;
    }

    private static ObolCoin ThrowCoin(Node2D stage, Vector2 at, Vector2 velocity)
    {
        var coin = new ObolCoin();
        stage.AddChild(coin);
        coin.GlobalPosition = at;
        coin.Init(velocity, null, 10f, 0f);
        return coin;
    }

    /// <summary>How far <paramref name="p"/> is from the path, and where along it (index + share).</summary>
    private static (float Off, float Along) OnPath(List<Vector2> path, Vector2 p)
    {
        float best = float.MaxValue, along = 0f;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Vector2 a = path[i], ab = path[i + 1] - a;
            float t = ab.LengthSquared() > 0f ? Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f) : 0f;
            float off = p.DistanceTo(a + ab * t);
            if (off < best) { best = off; along = i + t; }
        }
        return path.Count == 1 ? (p.DistanceTo(path[0]), 0f) : (best, along);
    }

    private static int LiveBubbles(SceneTree tree)
    {
        int live = 0;
        foreach (Node node in tree.GetNodesInGroup("pixolotl_bubble"))
            if (node is PixolotlBubble { Active: true }) live++;
        return live;
    }

    // ---------------------------------------------------------------- 1. before and after her show-up

    private async Task TapeAroundHerShowUp(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape";
        var seedPath = new List<Vector2>();
        var coinPath = new List<Vector2>();
        var herPath = new List<Vector2>();

        // In flight before she is on the field. A probe step is inside the physics_frame
        // signal, before the tick: what it reads is what the tape samples in that tick.
        PomeSeed early = ThrowSeed(stage, new Vector2(1500f * Dp, FloorY - Units.Px(60f)), new Vector2(Units.Px(2f), -Units.Px(10f)));
        ObolCoin coin = ThrowCoin(stage, new Vector2(4500f * Dp, FloorY - Units.Px(100f)), new Vector2(-Units.Px(2f), -Units.Px(20f)));
        Pixolotl her = null;
        void Log()
        {
            seedPath.Add(early.GlobalPosition);
            coinPath.Add(coin.GlobalPosition);
            if (her != null) herPath.Add(her.GlobalPosition);
        }
        async Task Fly(int ticks)
        {
            for (int i = 0; i < ticks; i++) { Log(); await Ticks(1); }
        }

        await Fly(30);
        int showUp = seedPath.Count;                    // the tick of her first sample
        her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        her.NotifySwitchedIn();                         // she arrives by Tab, as in a fight
        Vector2 showUpAt = her.GlobalPosition;
        pad.Hold(ControlAction.MoveRight);
        await Fly(30);

        // Fired after her show-up: one more seed, and a volley of her own.
        Vector2 lateBirth = new(2000f * Dp, FloorY - Units.Px(40f));
        PomeSeed late = ThrowSeed(stage, lateBirth, new Vector2(Units.Px(3f), -Units.Px(8f)));
        pad.Tap(ControlAction.Attack);
        await Fly(8);
        float hpBefore = her.CurrentHP;
        her.TakeHit(new HitInfo(40f, Vector2.Zero, 0f), her.GlobalPosition + Vector2.Left);
        float hpLost = hpBefore - her.CurrentHP;
        await Fly(22);
        int volley = LiveBubbles(GetTree());
        Expect(volley == CharacterTable.Pixolotl.BubbleAnglesDeg.Length, $"{T}: her volley put {volley} bubbles out (the probe's premise)");
        Expect(hpLost > 0f, $"{T}: the probe's blow took {hpLost:0.#} HP (its premise)");
        Expect(tape.Behind(her) > 0.9f && tape.Behind(her) < 1.1f, $"{T}: a second after her show-up she has {tape.Behind(her):0.00} s of tape behind her");

        pad.ReleaseAll();
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) { Log(); await Ticks(1); }
        Expect(her.Rewinding && tape.Rewinding, $"{T}: Shift held for 40 ticks, and the tape is not running back");
        if (!her.Rewinding) return;
        Expect(her.ControlsLocked && her.Invincible, $"{T}: rewinding, she must be locked and invincible");

        // Every tick of the rewind: on the path, going back, no jumps.
        float worstOff = 0f, worstStep = 0f, seedAlong = seedPath.Count, coinAlong = coinPath.Count;
        bool forward = false, lateSeen = false;
        float woundBack = 0f;
        Vector2 lateLast = late.GlobalPosition, herLast = her.GlobalPosition;
        int ticks = 0;
        for (; ticks < 400 && her.Rewinding; ticks++)
        {
            await Ticks(1);
            if (tape.Rewinding) woundBack = tape.Rewound;
            (float seedOff, float seedNow) = OnPath(seedPath, early.GlobalPosition);
            (float coinOff, float coinNow) = OnPath(coinPath, coin.GlobalPosition);
            if (!her.Rewinding) break;          // her arrival is not the tape's doing
            (float herOff, _) = OnPath(herPath, her.GlobalPosition);
            worstOff = Mathf.Max(worstOff, Mathf.Max(seedOff, Mathf.Max(coinOff, herOff)));
            if (seedNow > seedAlong + 0.01f || coinNow > coinAlong + 0.01f) forward = true;
            seedAlong = seedNow;
            coinAlong = coinNow;
            worstStep = Mathf.Max(worstStep, her.GlobalPosition.DistanceTo(herLast));
            herLast = her.GlobalPosition;
            if (IsInstanceValid(late) && !late.IsQueuedForDeletion()) { lateLast = late.GlobalPosition; lateSeen = true; }
        }
        float seconds = ticks * Tick;
        GD.Print($"boss  the tape: {woundBack:0.00} s of it wound back in {seconds:0.00} s; off the flown paths by at most {worstOff:0.000} px; her longest step {M(worstStep)} m");

        Expect(!her.Rewinding && !tape.Rewinding, $"{T}: held to the end, the rewind must stop by itself at her show-up");
        Expect(worstOff < 0.75f, $"{T}: a rewinding thing left the path it flew by {worstOff:0.00} px");
        Expect(!forward, $"{T}: a rewinding shot moved forward along its path");
        // The tape tops out at 1.5×, so she never goes back faster than that times her fastest
        // tick forward (a frame jump was 0.3 s of travel at once).
        float fastest = 0f;
        for (int i = 1; i < herPath.Count; i++) fastest = Mathf.Max(fastest, herPath[i].DistanceTo(herPath[i - 1]));
        Expect(worstStep <= fastest * CharacterTable.Pixolotl.ShiftRateMax + 1f,
            $"{T}: her longest step back in one tick was {M(worstStep)} m, her fastest forward {M(fastest)} m — a rewind is motion, not jumps");
        Expect(seconds > 0.5f && seconds < 1.6f, $"{T}: {woundBack:0.00} s of tape took {seconds:0.00} s to wind back (0.4× rising to 1.5×)");

        // Nothing goes back past its own beginning.
        Expect(her.GlobalPosition.DistanceTo(showUpAt) < 1f, $"{T}: she stopped {M(her.GlobalPosition.DistanceTo(showUpAt))} m from where she showed up");
        Expect(lateSeen && (!IsInstanceValid(late) || late.IsQueuedForDeletion()), $"{T}: a seed fired after her show-up must be unspawned by a full rewind");
        Expect(lateLast.DistanceTo(lateBirth) < Units.Px(1f), $"{T}: that seed was last seen {M(lateLast.DistanceTo(lateBirth))} m from where it was born");
        Expect(LiveBubbles(GetTree()) == 0, $"{T}: {LiveBubbles(GetTree())} of her bubbles outlived a rewind past their volley");

        // What is older than her show-up stands where it was at that moment — both sides.
        bool seedHere = IsInstanceValid(early) && !early.IsQueuedForDeletion();
        bool coinHere = IsInstanceValid(coin) && !coin.IsQueuedForDeletion();
        Expect(seedHere && coinHere, $"{T}: a shot fired before her show-up must outlive the rewind (seed {seedHere}, coin {coinHere})");
        if (!seedHere || !coinHere) return;
        Expect(early.GlobalPosition.DistanceTo(seedPath[showUp]) < 0.01f, $"{T}: the earlier seed is {early.GlobalPosition.DistanceTo(seedPath[showUp]):0.000} px from where it was when she showed up");
        Expect(coin.GlobalPosition.DistanceTo(coinPath[showUp]) < 0.01f, $"{T}: the coin is {coin.GlobalPosition.DistanceTo(coinPath[showUp]):0.000} px from where it was when she showed up");

        // Her arrival: half of what she lost since, the cooldown, the recovery.
        float owed = CharacterTable.Pixolotl.ShiftHealShare * hpLost;
        Expect(Mathf.Abs(her.CurrentHP - (hpBefore - hpLost + owed)) < 0.5f, $"{T}: she lost {hpLost:0.#} HP since her show-up and has {her.CurrentHP:0.#}; half comes back ({hpBefore - hpLost + owed:0.#})");
        Expect(her.ShiftCooldown.Remaining > 0f && !her.Invincible, $"{T}: after the arrival Shift cools down and she can be hit");

        // And the field plays on from there exactly as it did the first time.
        float drift = 0f;
        for (int n = 1; n <= 20; n++)
        {
            await Ticks(1);
            if (!IsInstanceValid(early) || !IsInstanceValid(coin)) break;
            drift = Mathf.Max(drift, early.GlobalPosition.DistanceTo(seedPath[showUp + n]));
            drift = Mathf.Max(drift, coin.GlobalPosition.DistanceTo(coinPath[showUp + n]));
        }
        Expect(drift < 0.01f, $"{T}: flying on after the rewind, a shot strayed {drift:0.000} px from the path it flew the first time");
        Expect(!her.ControlsLocked, $"{T}: 20 ticks after the arrival her controls are still locked");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 2, 3. let go early; the tape's end

    private async Task TapeLetGoAndTapeEnd(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape";
        Pixolotl her = PadPixolotl(stage, 1000f * Dp, out VirtualPad pad);
        CrabFoe crab = Crab(stage, 4800f * Dp, 1, 7);
        var herPath = new List<Vector2>();
        var crabPath = new List<Vector2>();
        async Task Walk(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                herPath.Add(her.GlobalPosition);
                crabPath.Add(crab.GlobalPosition);
                await Ticks(1);
            }
        }

        // ── let go early ──
        pad.Hold(ControlAction.MoveRight);
        await Walk(240);
        float full = tape.Behind(her);
        Expect(Mathf.Abs(full - tape.TapeSeconds) < 0.02f, $"{T}: four seconds on the field, {full:0.00} s of tape behind her (it holds {tape.TapeSeconds:0.0})");
        pad.ReleaseAll();
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Walk(1);
        await Ticks(36);
        float wound = tape.Rewound;
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++)
        {
            await Ticks(1);
            if (tape.Rewinding) wound = tape.Rewound;
        }
        (float off, float along) = OnPath(herPath, her.GlobalPosition);
        float left = tape.Behind(her);
        GD.Print($"boss  the tape: let go after 0.6 s, {wound:0.00} s wound back; she stands {off:0.00} px off her own path, {left:0.00} s of tape left behind her");
        Expect(!her.Rewinding && !tape.Rewinding, $"{T}: Shift let go, and the tape still runs back");
        Expect(wound > 0.2f && wound < 1.2f, $"{T}: 0.6 s of holding wound {wound:0.00} s back");
        Expect(off < 0.75f && along < herPath.Count - 2 && along > herPath.Count - 1 - 90,
            $"{T}: let go early she must stand part-way back along her own path (off {off:0.00} px, at {along:0.0} of {herPath.Count})");
        Expect(Mathf.Abs(left - (full - wound)) < 0.05f, $"{T}: {wound:0.00} s wound back, the tape behind her went from {full:0.00} to {left:0.00} s");

        // ── the tape's own end, with a foe on it ──
        her.ResetDebugCombatState();                // Shift is ready again
        herPath.Clear();
        crabPath.Clear();
        pad.Hold(ControlAction.MoveLeft);
        await Walk(240);
        crab.TakeHit(new HitInfo(100f, Vector2.Zero, 0f), crab.GlobalPosition);
        float crabHp = crab.CurrentHp;
        pad.ReleaseAll();
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Walk(1);
        Expect(her.Rewinding, $"{T}: the second Shift did not start (cooldown {her.ShiftCooldown.Remaining:0.0} s)");
        if (!her.Rewinding) return;
        int recorded = herPath.Count;               // samples 0 … recorded − 1 are on the tape
        float crabOff = 0f;
        for (int i = 0; i < 400 && her.Rewinding; i++)
        {
            await Ticks(1);
            if (her.Rewinding) crabOff = Mathf.Max(crabOff, OnPath(crabPath, crab.GlobalPosition).Off);
        }
        int end = recorded - 1 - Mathf.RoundToInt(tape.TapeSeconds * RewindTimeline.TicksPerSecond);
        Expect(end >= 0 && her.GlobalPosition.DistanceTo(herPath[Mathf.Max(0, end)]) < 1f,
            $"{T}: on the field 4 s, a full rewind must end {tape.TapeSeconds:0.0} s back; she is {M(her.GlobalPosition.DistanceTo(herPath[Mathf.Max(0, end)]))} m from there");
        Expect(crabOff < 0.75f && crab.GlobalPosition.DistanceTo(crabPath[Mathf.Max(0, end)]) < 1f,
            $"{T}: a foe is walked back along its own path with her (off it by {crabOff:0.00} px; {M(crab.GlobalPosition.DistanceTo(crabPath[Mathf.Max(0, end)]))} m from where it was {tape.TapeSeconds:0.0} s ago)");
        Expect(Mathf.Abs(crab.CurrentHp - crabHp) < 0.01f, $"{T}: a rewind must not give a foe its HP back ({crabHp:0} before, {crab.CurrentHp:0} after)");
        await Ticks(30);
        Expect(crab.IsPhysicsProcessing() && !her.ControlsLocked, $"{T}: after the rewind the foe thinks again and she moves again");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 4. every other kind

    private async Task TapeOfEveryKind(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape";
        Pixolotl her = PadPixolotl(stage, 600f * Dp, out VirtualPad pad);
        float sky = FloorY - Units.Px(30f);     // clear of the floor, of her and of each other
        var things = new List<(string Name, Node2D Node, List<Vector2> Path)>();
        T Put<T>(string name, T node, Vector2 at) where T : Node2D
        {
            if (node.GetParent() == null) stage.AddChild(node);
            node.GlobalPosition = at;
            things.Add((name, node, new List<Vector2>()));
            return node;
        }

        Put("Sifu Pangda's bottle", ResourceLoader.Load<PackedScene>("res://Scenes/PangdaBottle.tscn").Instantiate<PangdaBottle>(), new Vector2(1500f * Dp, sky))
            .Init(null, Vector2.Right, 6f, 8f, 0.4f, 10f, 1f);
        Put("a prison pumpkin", new PrisonPumpkin(), new Vector2(2000f * Dp, sky))
            .Init(new Vector2(Units.Px(2f), -Units.Px(14f)), Units.Px(0.5f), 10f, 0.2f, CombatSide.Foe, "pumpking", CueOwners.Boss, null, 1f, 0.5f);
        Put("the Asura's fire wave", new WrathFireWave(), new Vector2(2500f * Dp, sky)).Init(null, 1f, Units.Px(6f), Units.Px(60f), 10f, 1f);
        Put("Māra's noose", new MaraNoose(), new Vector2(3400f * Dp, sky - Units.Px(6f))).Init(null, -1f, Units.Px(6f), Units.Px(60f), null);
        Put("Māra's chain hook", new ChainHook(), new Vector2(2500f * Dp, sky - Units.Px(12f))).Init(null, 1f, Units.Px(6f), Units.Px(60f), Units.Px(30f), 10f, true);
        Put("a seagull's poop", ResourceLoader.Load<PackedScene>("res://Scenes/Foes/Poop.tscn").Instantiate<PoopProjectile>(), new Vector2(4000f * Dp, FloorY - Units.Px(120f)))
            .Init(10f);
        Put("the tsunami", ResourceLoader.Load<PackedScene>("res://Scenes/TsunamiHazard.tscn").Instantiate<TsunamiHazard>(), new Vector2(5600f * Dp, FloorY - Units.Px(70f)));

        bool Here(Node2D node) => IsInstanceValid(node) && !node.IsQueuedForDeletion();
        void Log()
        {
            foreach ((_, Node2D node, List<Vector2> path) in things)
                if (Here(node)) path.Add(node.GlobalPosition);
        }

        for (int i = 0; i < 70; i++) { Log(); await Ticks(1); }
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) { Log(); await Ticks(1); }
        Expect(her.Rewinding, $"{T}: every kind — Shift did not start");
        if (!her.Rewinding) return;
        int logged = things[0].Path.Count;
        foreach ((string name, Node2D node, List<Vector2> path) in things)
            Expect(Here(node) && path.Count == logged, $"{T}: {name} did not live to the rewind (the probe's premise; {path.Count} of {logged} ticks)");

        // Through the rewind: each on its own path.
        var worst = new float[things.Count];
        for (int tick = 0; tick < 30 && her.Rewinding; tick++)
        {
            await Ticks(1);
            if (!her.Rewinding) break;
            for (int i = 0; i < things.Count; i++)
                if (Here(things[i].Node)) worst[i] = Mathf.Max(worst[i], OnPath(things[i].Path, things[i].Node.GlobalPosition).Off);
        }
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++) await Ticks(1);
        Expect(!her.Rewinding, $"{T}: every kind — Shift let go, and the tape still runs back");

        // Let go: every thing stands on the same tick's sample. The bottle flies level at a
        // fixed speed, so where it stands names that tick.
        (string _, Node2D bottle, List<Vector2> bottlePath) = things[0];
        int at = Here(bottle) ? Mathf.RoundToInt(OnPath(bottlePath, bottle.GlobalPosition).Along) : -1;
        Expect(at > 0 && at < logged - 10, $"{T}: every kind — let go after half a second, the field stands at tick {at} of {logged}");
        if (at <= 0 || at >= logged - 16) return;
        var stood = new float[things.Count];
        var drift = new float[things.Count];
        for (int i = 0; i < things.Count; i++)
            stood[i] = Here(things[i].Node) ? things[i].Node.GlobalPosition.DistanceTo(things[i].Path[at]) : float.MaxValue;
        for (int n = 1; n <= 15; n++)
        {
            await Ticks(1);
            for (int i = 0; i < things.Count; i++)
                drift[i] = Mathf.Max(drift[i], Here(things[i].Node) ? things[i].Node.GlobalPosition.DistanceTo(things[i].Path[at + n]) : float.MaxValue);
        }
        for (int i = 0; i < things.Count; i++)
        {
            string name = things[i].Name;
            Expect(worst[i] < 0.75f, $"{T}: {name} left its path by {worst[i]:0.00} px while it was wound back");
            Expect(stood[i] < 0.01f, $"{T}: {name} stood {stood[i]:0.000} px from its own sample when Shift was let go");
            Expect(drift[i] < 0.01f, $"{T}: {name} strayed {drift[i]:0.000} px from its first flight in the 15 ticks after the rewind");
        }
        GD.Print($"boss  the tape: {things.Count} more kinds wound back {(logged - 1 - at) * Tick:0.00} s, each on its path and on again as it flew");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 5. cost

    /// <summary>T40's full field: 64 shots and 12 foes, with a fighter. Recorded for two
    /// seconds, then wound back for one.</summary>
    private async Task TapeCost(Node2D stage, RewindTimeline tape)
    {
        Pixolotl her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        for (int i = 0; i < 12; i++) Crab(stage, (600f + i * 180f) * Dp, 1, (ulong)(20 + i));
        for (int i = 0; i < 64; i++)
            ThrowSeed(stage, new Vector2((400f + i * 80f) * Dp, FloorY - Units.Px(70f + i % 8)), new Vector2(Units.Px(1f), -Units.Px(12f)));
        await Ticks(20);                            // warm: the first calls are compiled
        tape.ResetCost();
        await Ticks(100);
        long recordedBytes = tape.StepBytes;
        double recording = tape.WorstStepMicros;
        int things = tape.TrackCount;

        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Ticks(1);
        tape.ResetCost();
        await Ticks(40);
        double rewinding = tape.WorstStepMicros;
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++) await Ticks(1);

        GD.Print($"boss  the tape: {things} things on it; its worst tick {recording:0} µs recording ({recordedBytes} bytes allocated in 100 ticks), {rewinding:0} µs rewinding (budget: gameplay under 4000 µs a frame)");
        Expect(things >= 77, $"the tape: a full field is 64 shots, 12 foes and a fighter; {things} things are on it");
        Expect(recording < 1500.0 && rewinding < 1500.0, $"the tape: its worst tick cost {recording:0} µs recording and {rewinding:0} µs rewinding with a full field");
        Expect(recordedBytes == 0, $"the tape: recording a warm field allocated {recordedBytes} bytes in 100 ticks (T40: none)");
        _pads.Remove(pad);
    }
}

namespace Fableland.Bosses.Dev;

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Fableland.Data;
using Fableland.Realms;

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
/// 1b. <b>The switch's third value.</b> With Shift on her own things only, her bubbles are
///    wound back and a team-mate's seed flies on.
/// 1c. <b>The hits count.</b> While the tape rolls she is not invincible: a blow takes 60 %,
///    is banked and lands at her arrival, which gives back half of what she had lost before
///    the tape rolled and none of the rewind's own blows; a shove, a stun and a trap do
///    nothing to her meanwhile; in the plant before the roll a blow lands whole.
/// 1d. <b>The bank can end her.</b> More banked than she has HP: she does not die in the
///    middle of the tape, and dies at her arrival, the tape handed back.
/// 2. <b>Let go early.</b> She stops part-way along her own path, and the tape behind her is
///    shorter by what was wound.
/// 3. <b>The tape's own end.</b> On the field longer than the tape, she goes back the tape's
///    3 s and no further; a foe is walked back along its path with her, and keeps its wounds.
/// 4. <b>Every other kind.</b> Cleopastar's star (wound back out of its hover into its
///    flight), PumpKing's head, Sifu Pangda's bottle, a prison pumpkin, the Asura's fire wave,
///    Māra's noose and chain hook, a seagull's poop and the tsunami: each is on its own path
///    all through a rewind, stands on one of its own samples when Shift is let go, and then
///    goes on exactly as it did the first time.
/// 5. <b>A realm's word stands.</b> A body carried across a realm's gap while the tape holds
///    it stays where it was put; if it is Pixolotl, her rewind ends there.
/// 6. <b>Her ultimate.</b> What its bubble catches is held 0.5 s, then wound back 3 s with its
///    HP held and wound down only; what is hers, what is outside and she herself play on. Her
///    Shift, held meanwhile, runs beside it and outlives it.
/// 6b. <b>Her ultimate's switch; a phase line; a Tab mid-cast.</b> The switch thrown on one
///    bubble, what is of her side is caught too (never she); a boss's phase line stops the
///    wind-down; and when a Tab takes her off the field while the bubble grows, it forms where
///    it was and finishes without her.
/// 7. <b>Cost.</b> A full field on the tape (64 shots, 12 foes), measured against T40.
///
/// Since the owner's answers (2026-12-02) the game's Shift takes her and her side's shots only
/// (<see cref="RewindScope.Side"/>): part 1 runs that way, and again with the switch thrown to
/// the whole field; parts 3, 4, 5 and 7 throw it too, to keep every hook proven.
///
/// Part 1 also throws a head and a star after her show-up: wound back past their launch they
/// leave without a blast — the head resolved (its thrower's callback runs once), the star gone
/// as an absorbed one goes.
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
        Expect(RewindEchoView.ShaderCompiles(), "the tape: the paper-cut shader of her ultimate's figures does not compile");

        // Shift as the game plays it (her and her side's shots), then with the switch thrown
        // to the whole field: the other side's coin is left alone the first time, and wound
        // back the second.
        Expect(CharacterTable.Pixolotl.ShiftScope == RewindScope.Side, $"the tape: the game's Shift takes {CharacterTable.Pixolotl.ShiftScope}; the owner asked for her side");
        Node2D stage = BuildStage(0f, 6000f * Dp);
        await TapeAroundHerShowUp(stage, tape, RewindScope.Side);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeAroundHerShowUp(stage, tape, RewindScope.Field);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeOwnThingsOnly(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeHitsCount(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeBankCanEndHer(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeLetGoAndTapeEnd(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeOfEveryKind(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeYieldsToARealm(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeUlt(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeUltSwitchAndTab(stage, tape);
        await Strike(stage);

        stage = BuildStage(0f, 6000f * Dp);
        await TapeCost(stage, tape);
        await Strike(stage);
    }

    private const string StarScene = "res://Scenes/CleoStar.tscn";

    private static CleoStar ThrowStar(Node2D stage, Vector2 at, float speedMps, float reachM)
    {
        CleoStar star = Spawn<CleoStar>(stage, StarScene, at);
        star.Init(Vector2.Right, Units.Px(speedMps), Units.Px(2f), Units.Px(reachM), 1f, null);
        return star;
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

    private async Task TapeAroundHerShowUp(Node2D stage, RewindTimeline tape, RewindScope scope)
    {
        string T = scope == RewindScope.Field ? "the tape (the whole field)" : "the tape";
        bool field = scope == RewindScope.Field;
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
        her.ShiftScope = scope;
        her.NotifySwitchedIn();                         // she arrives by Tab, as in a fight
        Vector2 showUpAt = her.GlobalPosition;
        float hpAtShowUp = her.CurrentHP;
        pad.Hold(ControlAction.MoveRight);
        await Fly(30);

        // Fired after her show-up: one more seed, and a volley of her own.
        Vector2 lateBirth = new(2000f * Dp, FloorY - Units.Px(40f));
        PomeSeed late = ThrowSeed(stage, lateBirth, new Vector2(Units.Px(3f), -Units.Px(8f)));
        int headResolved = 0, starRemoved = 0, blasts = 0;
        PumpKingHead lateHead = Spawn<PumpKingHead>(stage, HeadScene, new Vector2(3600f * Dp, FloorY - Units.Px(50f)));
        lateHead.Init(new Vector2(Units.Px(2f), -Units.Px(8f)), null, 1f, 1f, Units.Px(3f), 50f, Units.Px(15f), () => headResolved++);
        CleoStar lateStar = ThrowStar(stage, new Vector2(4000f * Dp, FloorY - Units.Px(45f)), 10f, 6f);
        lateStar.Removed += _ => starRemoved++;
        pad.Tap(ControlAction.Attack);
        await Fly(4);
        // She came in by Tab, so her arrival bubble soaks a share of each blow (v0.15): what
        // matters here is what she has lost since her show-up, whatever each blow took.
        her.TakeHit(new HitInfo(40f, Vector2.Zero, 0f), her.GlobalPosition + Vector2.Left);
        await Fly(4);
        her.TakeHit(new HitInfo(40f, Vector2.Zero, 0f), her.GlobalPosition + Vector2.Left);
        await Fly(22);
        float hpBefore = her.CurrentHP;
        float hpLost = hpAtShowUp - hpBefore;
        int volley = LiveBubbles(GetTree());
        Expect(volley == CharacterTable.Pixolotl.BubbleAnglesDeg.Length, $"{T}: her volley put {volley} bubbles out (the probe's premise)");
        Expect(hpLost > 0f, $"{T}: the probe's blows took {hpLost:0.#} HP (its premise)");
        Expect(tape.Behind(her) > 0.9f && tape.Behind(her) < 1.1f, $"{T}: a second after her show-up she has {tape.Behind(her):0.00} s of tape behind her");

        pad.ReleaseAll();
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) { Log(); await Ticks(1); }
        if (her.Rewinding) Log();   // Where each thing stood when the tape took it: the rewind's newest sample.
        Expect(her.Rewinding && tape.Rewinding, $"{T}: Shift held for 40 ticks, and the tape is not running back");
        if (!her.Rewinding) return;
        Expect(her.ControlsLocked && !her.Invincible && her.HpHeld, $"{T}: rewinding, she must be locked, NOT invincible (the owner, 2026-12-03), and her HP held (invincible {her.Invincible}, held {her.HpHeld})");

        Expect(IsInstanceValid(lateHead) && !lateHead.Exploded && IsInstanceValid(lateStar) && !lateStar.Absorbed,
            $"{T}: the head and the star thrown after her show-up are still in the air (the probe's premise)");
        void Hear(Cue cue)
        {
            if (cue.Action == "ba.explode" || cue.Action == "ba.star.burst") blasts++;
        }
        CueBus.Raised += Hear;

        // Every tick of the rewind: on the path, going back, no jumps.
        float worstOff = 0f, worstStep = 0f, seedAlong = seedPath.Count, coinAlong = coinPath.Count;
        bool forward = false, lateSeen = false, coinHeld = false;
        Vector2 coinAtStart = coin.GlobalPosition, coinLast = coin.GlobalPosition;
        float woundBack = 0f;
        Vector2 lateLast = late.GlobalPosition, herLast = her.GlobalPosition;
        int ticks = 0;
        for (; ticks < 400 && her.Rewinding; ticks++)
        {
            await Ticks(1);
            if (tape.Rewinding) woundBack = tape.Rewound;
            (float seedOff, float seedNow) = OnPath(seedPath, early.GlobalPosition);
            bool coinLives = IsInstanceValid(coin) && !coin.IsQueuedForDeletion();
            (float coinOff, float coinNow) = field && coinLives ? OnPath(coinPath, coin.GlobalPosition) : (0f, coinAlong);
            if (!her.Rewinding) break;          // her arrival is not the tape's doing
            (float herOff, _) = OnPath(herPath, her.GlobalPosition);
            worstOff = Mathf.Max(worstOff, Mathf.Max(seedOff, Mathf.Max(coinOff, herOff)));
            if (seedNow > seedAlong + 0.01f || coinNow > coinAlong + 0.01f) forward = true;
            seedAlong = seedNow;
            coinAlong = coinNow;
            if (coinLives)
            {
                // The other side's shot: held and wound by a rewind of the whole field, left
                // to fly on by hers.
                coinHeld |= !coin.IsPhysicsProcessing() || tape.IsWinding(coin);
                coinLast = coin.GlobalPosition;
            }
            worstStep = Mathf.Max(worstStep, her.GlobalPosition.DistanceTo(herLast));
            herLast = her.GlobalPosition;
            if (IsInstanceValid(late) && !late.IsQueuedForDeletion()) { lateLast = late.GlobalPosition; lateSeen = true; }
        }
        CueBus.Raised -= Hear;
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
        // PumpKing's head and Cleopastar's star, thrown after her show-up: gone without a blast.
        bool headGone = !IsInstanceValid(lateHead) || lateHead.IsQueuedForDeletion() || lateHead.ExplodedBy == PumpKingHead.RewoundBy;
        Expect(headGone && headResolved == 1,
            $"{T}: a head wound back past its throw must be resolved once, quietly (gone {headGone}, its thrower told {headResolved} time(s))");
        Expect((!IsInstanceValid(lateStar) || lateStar.IsQueuedForDeletion()) && starRemoved == 1,
            $"{T}: a star wound back past its launch must leave as an absorbed one does (told as removed {starRemoved} time(s))");
        Expect(blasts == 0, $"{T}: {blasts} blast(s) were raised by shots the rewind unspawned — an unspawn hits nothing");

        // What is older than her show-up and hers stands where it was at that moment. The other
        // side's shot does too when the whole field is wound; otherwise it was never touched.
        bool seedHere = IsInstanceValid(early) && !early.IsQueuedForDeletion();
        bool coinHere = IsInstanceValid(coin) && !coin.IsQueuedForDeletion();
        Expect(seedHere, $"{T}: a shot of her side fired before her show-up must outlive the rewind");
        if (!seedHere) return;
        Expect(early.GlobalPosition.DistanceTo(seedPath[showUp]) < 0.01f, $"{T}: the earlier seed is {early.GlobalPosition.DistanceTo(seedPath[showUp]):0.000} px from where it was when she showed up");
        if (field)
        {
            Expect(coinHere && coinHeld, $"{T}: a rewind of the whole field must hold the other side's coin (here {coinHere}, held {coinHeld})");
            if (!coinHere) return;
            Expect(coin.GlobalPosition.DistanceTo(coinPath[showUp]) < 0.01f, $"{T}: the coin is {coin.GlobalPosition.DistanceTo(coinPath[showUp]):0.000} px from where it was when she showed up");
        }
        else
        {
            Expect(!coinHeld, $"{T}: her Shift held the other side's coin — foes and their shots stay in the present");
            Expect(coinLast.Y > coinAtStart.Y + Units.Px(5f), $"{T}: through her Shift the other side's coin fell {M(coinLast.Y - coinAtStart.Y)} m on — it must have flown on as if nothing happened");
        }

        // Her arrival: half of what she lost since, the cooldown, the recovery.
        float owed = CharacterTable.Pixolotl.ShiftHealShare * hpLost;
        Expect(Mathf.Abs(her.CurrentHP - (hpBefore + owed)) < 0.5f, $"{T}: she lost {hpLost:0.#} HP since her show-up and has {her.CurrentHP:0.#}; half comes back ({hpBefore + owed:0.#})");
        Expect(her.ShiftCooldown.Remaining > 0f && !her.Invincible, $"{T}: after the arrival Shift cools down and she can be hit");

        // And the field plays on from there exactly as it did the first time.
        float drift = 0f;
        for (int n = 1; n <= 20; n++)
        {
            await Ticks(1);
            if (!IsInstanceValid(early) || (field && !IsInstanceValid(coin))) break;
            drift = Mathf.Max(drift, early.GlobalPosition.DistanceTo(seedPath[showUp + n]));
            if (field) drift = Mathf.Max(drift, coin.GlobalPosition.DistanceTo(coinPath[showUp + n]));
        }
        Expect(drift < 0.01f, $"{T}: flying on after the rewind, a shot strayed {drift:0.000} px from the path it flew the first time");
        Expect(!her.ControlsLocked, $"{T}: 20 ticks after the arrival her controls are still locked");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 1b. the switch's third value

    /// <summary><see cref="RewindScope.Own"/>: her and her own bubbles — a team-mate's seed,
    /// though it is of her side, flies on.</summary>
    private async Task TapeOwnThingsOnly(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape (her own things)";
        Pixolotl her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        her.ShiftScope = RewindScope.Own;
        await Ticks(50);
        pad.Tap(ControlAction.Attack);
        await Ticks(20);
        PomeSeed seed = ThrowSeed(stage, new Vector2(2000f * Dp, FloorY - Units.Px(60f)), new Vector2(Units.Px(2f), -Units.Px(10f)));
        await Ticks(20);
        int volley = LiveBubbles(GetTree());
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Ticks(1);
        Expect(her.Rewinding, $"{T}: Shift held for 40 ticks, and the tape is not running back");
        bool seedHeld = false, bubbleWound = false;
        int seedTicks = 0, seedFlew = 0;
        Vector2 seedLast = seed.GlobalPosition;
        for (int i = 0; i < 30 && her.Rewinding; i++)
        {
            await Ticks(1);
            if (IsInstanceValid(seed) && !seed.IsQueuedForDeletion())
            {
                seedTicks++;
                seedHeld |= tape.IsWinding(seed) || !seed.IsPhysicsProcessing();
                if (seed.GlobalPosition.X > seedLast.X) seedFlew++;     // thrown to the right: forward is +X
                seedLast = seed.GlobalPosition;
            }
            foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
                if (node is PixolotlBubble { Active: true } live) bubbleWound |= tape.IsWinding(live);
        }
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++) await Ticks(1);
        Expect(volley > 0 && bubbleWound, $"{T}: her own bubbles ({volley} out) must be wound back with her");
        Expect(!seedHeld && seedTicks >= 20 && seedFlew == seedTicks,
            $"{T}: a team-mate's seed must fly on with the switch on her own things (held {seedHeld}; it went forward in {seedFlew} of {seedTicks} ticks)");
        Expect(!her.Rewinding && !tape.Rewinding, $"{T}: let go, her Shift did not end");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 1c. the hits count

    /// <summary>The owner, 2026-12-03: "She shouldn't be invincible while rewinding. Let's
    /// grant her a 40% dmg reduction for now." While the tape rolls a blow takes 60 % and is
    /// banked: her HP stands still, and what she took lands when the tape stops — less the half
    /// she gets back of what she had lost BEFORE it rolled, never of the rewind's own blows. A
    /// shove does not move her off her path; a stun and a trap do not take hold. In the plant
    /// before the tape rolls she is an ordinary body: a blow lands whole.</summary>
    private async Task TapeHitsCount(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape (hits count)";
        PixolotlDef def = CharacterTable.Pixolotl;
        var herPath = new List<Vector2>();
        Pixolotl her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        async Task Go(int ticks)
        {
            for (int i = 0; i < ticks; i++) { herPath.Add(her.GlobalPosition); await Ticks(1); }
        }

        pad.Hold(ControlAction.MoveRight);
        await Go(60);
        float hpFull = her.CurrentHP;
        her.TakeHit(new HitInfo(40f, Vector2.Zero, 0f), her.GlobalPosition + Vector2.Left);     // before the rewind
        float lostBefore = hpFull - her.CurrentHP;
        Expect(Mathf.Abs(lostBefore - 40f) < 0.01f && !her.HpHeld, $"{T}: outside a rewind a 40 blow took {lostBefore:0.#} HP (the probe's premise)");
        await Go(50);
        pad.ReleaseAll();

        // The plant: Shift pressed, the tape not rolling yet. A blow lands whole and at once.
        // (Waited for, not counted: which tick her press is read in is a matter of frames.)
        pad.Hold(ControlAction.Skill1);
        bool planted = false;
        for (int i = 0; i < 30 && !planted && !her.Rewinding; i++)
        {
            await Go(1);
            planted = her.ControlsLocked && !her.Rewinding;
        }
        float hpPlanted = her.CurrentHP;
        if (planted)
        {
            her.TakeHit(new HitInfo(10f, Vector2.Zero, 0f), her.GlobalPosition + Vector2.Left);
            Expect(Mathf.Abs(hpPlanted - her.CurrentHP - 10f) < 0.01f && !her.HpHeld,
                $"{T}: in the plant before the tape rolls a 10 blow must land whole and at once (took {hpPlanted - her.CurrentHP:0.#}, held {her.HpHeld})");
            lostBefore += hpPlanted - her.CurrentHP;
        }
        // The plant is 0.12 s of frames: one frame longer than that and it is never seen from here.
        else GD.Print($"boss  {T}: the plant was over inside one frame; its blow was not thrown");
        float hpBefore = her.CurrentHP;
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Go(1);
        herPath.Add(her.GlobalPosition);            // where she stood when the tape took her
        Expect(her.Rewinding, $"{T}: Shift held for 40 ticks, and the tape is not running back");
        if (!her.Rewinding) return;
        await Ticks(6);

        // A heavy blow while the tape has her: 100, a shove, a 2 s stun; then a trap.
        her.TakeHit(new HitInfo(100f, new Vector2(Units.Px(20f), -Units.Px(10f)), 2f), her.GlobalPosition + Vector2.Left);
        her.ApplyTrapped(2f);
        float taken = 100f * (1f - def.ShiftDamageReduction);
        Expect(her.HpHeld && Mathf.Abs(her.HpBanked + taken) < 0.01f && Mathf.IsEqualApprox(her.CurrentHP, hpBefore),
            $"{T}: a 100 blow while the tape has her must be banked at {taken:0} and leave her HP where it stood (banked {her.HpBanked:0.#}, HP {her.CurrentHP:0.#} of {hpBefore:0.#}, held {her.HpHeld})");
        Expect(!her.Trapped, $"{T}: a trap took hold of her while the tape had her");

        // Held until the tape has gone back past the first blow, so that its half comes back.
        float worstOff = 0f;
        for (int i = 0; i < 200 && her.Rewinding && her.ShiftRewound < 1.5f; i++)
        {
            await Ticks(1);
            if (!her.Rewinding) break;
            worstOff = Mathf.Max(worstOff, OnPath(herPath, her.GlobalPosition).Off);
        }
        Expect(her.Rewinding && her.ShiftRewound >= 1.5f, $"{T}: the tape wound {her.ShiftRewound:0.00} s back before it stopped (the probe needs 1.5 s)");
        Expect(worstOff < 0.75f, $"{T}: shoved while the tape had her, she was {worstOff:0.00} px off her own path — a shove cannot move her");
        Expect(Mathf.IsEqualApprox(her.CurrentHP, hpBefore), $"{T}: her HP moved while the tape had her ({her.CurrentHP:0.#} of {hpBefore:0.#})");
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++) await Ticks(1);

        // The arrival: half of what she had lost before the tape rolled, and the whole of the bank.
        float expected = hpBefore + def.ShiftHealShare * lostBefore - taken;
        Expect(!her.HpHeld && Mathf.Abs(her.CurrentHP - expected) < 0.5f,
            $"{T}: she had lost {lostBefore:0.#} before the tape rolled and took {taken:0.#} while it had her: she must arrive at {expected:0.#} (half of the first back, the second whole), not {her.CurrentHP:0.#}");

        // Not stunned, not trapped: 0.4 s after the arrival she fires.
        await Ticks(24);
        pad.Tap(ControlAction.Attack);
        await Ticks(8);
        Expect(LiveBubbles(GetTree()) > 0 && !her.Trapped,
            $"{T}: a 2 s stun laid on her while the tape had her must not hold her after it ({LiveBubbles(GetTree())} bubbles fired, trapped {her.Trapped})");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 1d. the bank can end her

    /// <summary>What she takes while the tape has her can be more than she has. She does not
    /// die in the middle of the tape — her HP stands — and dies at her arrival, when the bank
    /// lands, with the tape handed back.</summary>
    private async Task TapeBankCanEndHer(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape (the bank ends her)";
        PixolotlDef def = CharacterTable.Pixolotl;
        Pixolotl her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        pad.Hold(ControlAction.MoveRight);
        await Ticks(90);
        pad.ReleaseAll();
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 60 && !her.Rewinding; i++) await Ticks(1);
        Expect(her.Rewinding, $"{T}: Shift held for 60 ticks, and the tape is not running back");
        if (!her.Rewinding) return;
        await Ticks(6);

        // Three blows of 100 while the tape has her: more banked than she has HP.
        float hp = her.CurrentHP;
        for (int n = 0; n < 3; n++)
        {
            her.TakeHit(new HitInfo(100f, Vector2.Zero, 0f), her.GlobalPosition + Vector2.Left);
            await Ticks(2);
        }
        float owed = 300f * (1f - def.ShiftDamageReduction);
        Expect(owed > hp && Mathf.Abs(her.HpBanked + owed) < 0.01f, $"{T}: three 100 blows must bank {owed:0} against her {hp:0} HP ({her.HpBanked:0.#} banked) — the probe's premise");
        Expect(her.Rewinding && !her.IsDefeated && Mathf.IsEqualApprox(her.CurrentHP, hp),
            $"{T}: she must not die in the middle of the tape (rewinding {her.Rewinding}, defeated {her.IsDefeated}, HP {her.CurrentHP:0.#} of {hp:0.#})");
        pad.ReleaseAll();
        for (int i = 0; i < 30 && her.Rewinding; i++) await Ticks(1);
        await Ticks(2);
        Expect(her.IsDefeated && !her.Rewinding && !tape.Rewinding && !tape.IsWinding(her) && !her.HpHeld,
            $"{T}: at her arrival the bank lands and ends her, and the tape is handed back (defeated {her.IsDefeated}, tape still running back {tape.Rewinding}, HP held {her.HpHeld})");
        await Ticks(30);                            // a dead body passes through her recovery: nothing may throw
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
        if (her.Rewinding) { herPath.Add(her.GlobalPosition); crabPath.Add(crab.GlobalPosition); }   // Where each thing stood when the tape took it: the rewind's newest sample.
        await Ticks(36);
        float wound = tape.Rewound;
        // The game's Shift takes her side only: a foe stays in the present and goes on thinking.
        Expect(crab.IsPhysicsProcessing() && !tape.IsWinding(crab), $"{T}: her Shift held a foe — foes stay in the present");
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

        // ── the tape's own end, with a foe on it: the switch thrown to the whole field ──
        her.ShiftScope = RewindScope.Field;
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
        if (her.Rewinding) { herPath.Add(her.GlobalPosition); crabPath.Add(crab.GlobalPosition); }   // Where each thing stood when the tape took it: the rewind's newest sample.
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
        her.ShiftScope = RewindScope.Field;     // both sides' things and the world's are in this part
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
        // The star flies 9 m in 45 ticks and hovers: the rewind takes it from its hover back
        // into its flight, and let go it must hover again at the same tick as the first time.
        CleoStar star = Put("Cleopastar's star", ThrowStar(stage, new Vector2(1500f * Dp, sky - Units.Px(18f)), 12f, 9f), new Vector2(1500f * Dp, sky - Units.Px(18f)));
        Put("PumpKing's head", LaunchHead(stage, new Vector2(3000f * Dp, sky - Units.Px(30f)), new Vector2(Units.Px(3f), -Units.Px(10f))), new Vector2(3000f * Dp, sky - Units.Px(30f)));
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
        if (her.Rewinding) Log();   // Where each thing stood when the tape took it: the rewind's newest sample.
        Expect(her.Rewinding, $"{T}: every kind — Shift did not start");
        if (!her.Rewinding) return;
        int logged = things[0].Path.Count;
        foreach ((string name, Node2D node, List<Vector2> path) in things)
            Expect(Here(node) && path.Count == logged, $"{T}: {name} did not live to the rewind (the probe's premise; {path.Count} of {logged} ticks)");
        Expect(Here(star) && !star.IsInFlight, $"{T}: the star hovers when Shift starts (the probe's premise)");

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
        Expect(Here(star) && star.IsInFlight, $"{T}: wound back {(logged - 1 - at) * Tick:0.00} s out of its hover, the star must be in its flight again");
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

    // ---------------------------------------------------------------- 5. a realm's word stands

    /// <summary>A realm carries a body 1250 m in one tick (T50). The tape must not drag it
    /// back across that gap — not a foe it holds, and not its own driver.</summary>
    private async Task TapeYieldsToARealm(Node2D stage, RewindTimeline tape)
    {
        const string T = "the tape";
        Pixolotl her = PadPixolotl(stage, 1000f * Dp, out VirtualPad pad);
        her.ShiftScope = RewindScope.Field;     // the foe must be on the rewind to be carried off it
        CrabFoe crab = Crab(stage, 3000f * Dp, 1, 11);
        pad.Hold(ControlAction.MoveRight);
        await Ticks(90);
        pad.ReleaseAll();

        // A foe, taken while the tape holds it.
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Ticks(1);
        await Ticks(8);
        Expect(her.Rewinding && !crab.IsPhysicsProcessing(), $"{T}: a realm — the rewind holds the foe (the probe's premise)");
        Vector2 elsewhere = crab.GlobalPosition + new Vector2(0f, -Units.Px(400f));
        BodyPlacement.Teleport(crab, elsewhere);
        await Ticks(6);
        Expect(her.Rewinding, $"{T}: a realm — a foe carried off must not end her rewind");
        Expect(crab.GlobalPosition.DistanceTo(elsewhere) < 1f,
            $"{T}: a foe carried 400 m off while the tape held it was dragged {M(crab.GlobalPosition.DistanceTo(elsewhere))} m back");
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++) await Ticks(1);
        Expect(crab.GlobalPosition.DistanceTo(elsewhere) < Units.Px(1f) && crab.IsPhysicsProcessing(),
            $"{T}: after the rewind that foe is where the realm put it and thinks again ({M(crab.GlobalPosition.DistanceTo(elsewhere))} m off, ticking {crab.IsPhysicsProcessing()})");
        crab.QueueFree();

        // Pixolotl herself, taken while she rewinds.
        await Ticks(30);
        her.ResetDebugCombatState();
        pad.Hold(ControlAction.MoveLeft);
        await Ticks(90);
        pad.ReleaseAll();
        pad.Hold(ControlAction.Skill1);
        for (int i = 0; i < 40 && !her.Rewinding; i++) await Ticks(1);
        await Ticks(8);
        Expect(her.Rewinding, $"{T}: a realm — her second Shift did not start");
        Vector2 taken = her.GlobalPosition + new Vector2(0f, -Units.Px(400f));
        BodyPlacement.Teleport(her, taken);
        int ended = -1;
        for (int i = 0; i < 12; i++)
        {
            await Ticks(1);
            if (!her.Rewinding && ended < 0) ended = i;
        }
        Expect(ended >= 0 && !tape.Rewinding, $"{T}: carried off while she rewinds, her rewind must end; 12 ticks later it still runs");
        Expect(her.GlobalPosition.DistanceTo(taken) < 1f,
            $"{T}: carried 400 m off while she rewinds, she was dragged {M(her.GlobalPosition.DistanceTo(taken))} m back");
        GD.Print($"boss  the tape: a foe carried off mid-rewind stayed put; carried off herself, her rewind ended {ended + 1} tick(s) later");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 6. her ultimate, on things that move

    /// <summary>Her ultimate (the owner's design, 2026-12-02), where the kit check's standing
    /// dummies cannot show it: a foe walked back 3 s along its own path; HP wound DOWN only (a
    /// heal inside the window is taken back, a wound is not given back) and held meanwhile (a
    /// heal that lands during the rewind is banked); the other side's shot wound to its launch
    /// and unspawned; and what is hers — her bubbles, a team-mate's seed — and what is outside
    /// left alone, as she is.</summary>
    private async Task TapeUlt(Node2D stage, RewindTimeline tape)
    {
        const string T = "the ult";
        PixolotlDef def = CharacterTable.Pixolotl;
        Pixolotl her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        float x = 3000f * Dp;
        (CharacterController boss, _) = StageAsleep(stage, BossTable.PumpKing, new Vector2(x + Units.Px(4f), FloorY - 32f * Dp));
        // The near foe walks in a pen 3 to 7 m from her: it has a path, and stays in reach.
        Pen(stage, x - Units.Px(7f), x - Units.Px(3f));
        CrabFoe near = Crab(stage, x - Units.Px(5f), 1, 31);
        CrabFoe far = Crab(stage, x + Units.Px(25f), 1, 32);
        var nearPath = new List<Vector2>();
        async Task Walk(int ticks)
        {
            for (int i = 0; i < ticks; i++) { nearPath.Add(near.GlobalPosition); await Ticks(1); }
        }

        await Walk(40);
        // The foe "uses a skill" here too, long before the 3 s the rewind will walk: noted,
        // and never shown.
        CueBus.Emit(near, "s1.cast");
        pad.Tap(ControlAction.Attack);              // her volley: it will hang inside the bubble
        await Walk(120);                            // … and has hit whatever it was going to hit
        boss.TakeHit(new HitInfo(200f, Vector2.Zero, 0f), boss.GlobalPosition);
        float bossLow = boss.CurrentHP;             // more than 3 s before the catch
        await Walk(200);
        boss.Heal(80f);                             // inside the window: the tape will take it back
        near.TakeHit(new HitInfo(100f, Vector2.Zero, 0f), near.GlobalPosition);
        float nearHurt = near.CurrentHp;            // inside the window too: not given back
        // The foe "uses a skill" here, 1.6 s before the catch: the place its paper-cut figure
        // must appear when the rewind carries it back past this moment.
        var echoes = GetTree().Root.FindChild("RewindEchoView", true, false) as RewindEchoView;
        int notedBefore = echoes?.NotedMoments ?? 0;
        CueBus.Emit(near, "s1.cast");
        Expect(echoes != null && echoes.NotedMoments == notedBefore + 1, $"{T}: a body's skill cue was not noted for its paper-cut figure");
        float farHp = far.CurrentHp;
        Expect(boss.CurrentHP > bossLow + 70f, $"{T}: the sleeping boss was healed to {boss.CurrentHP:0} from {bossLow:0} (the probe's premise)");

        her.GainUltCharge(her.MaxUltCharge);
        pad.Tap(ControlAction.Ult);
        for (int i = 0; i < 30 && her.UltCharge > 0f; i++) await Walk(1);
        var bubble = GetTree().Root.FindChild("PixolotlTimeBubble", true, false) as PixolotlTimeBubble;
        Expect(bubble != null, $"{T}: a full ring and a press cast no bubble");
        if (bubble == null) return;

        // During the cast: a team-mate's seed and the other side's coin fly into where it lands.
        await Walk(50);
        Vector2 hers = her.FeedbackCenter;
        PomeSeed seed = ThrowSeed(stage, hers + new Vector2(Units.Px(1.5f), -Units.Px(4f)), new Vector2(0f, -Units.Px(8f)));
        // Thrown from 12 m up, rising: 40 ticks later it is 3 m over her, inside the bubble.
        Vector2 coinBirth = hers + new Vector2(Units.Px(2.2f), -Units.Px(12f));     // clear of the pen's wall
        ObolCoin coin = ThrowCoin(stage, coinBirth, new Vector2(0f, -Units.Px(8f)));
        int volley = LiveBubbles(GetTree());
        for (int i = 0; i < 80 && bubble.Stage == PixolotlTimeBubble.Phase.Casting; i++) await Walk(1);
        int formed = nearPath.Count - 1;            // the tick the bubble formed: the newest sample of what it caught
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Caught, $"{T}: 1.5 s after the press the bubble has not formed ({bubble.Stage})");
        Expect(formed >= 180, $"{T}: the foe has {formed} ticks of path behind it (the probe needs 180)");

        // The catch: what is not hers is taken, hit and held still; what is hers, and she, are not.
        // As it forms the trails are laid and every figure of the 3 s ahead stands up at once
        // (the owner, 2026-12-03) — the one 1.6 s back, not the one from long before.
        Expect(echoes != null && echoes.Trails >= 3 && echoes.ShownFigures == 1 && echoes.ReachedFigures == 0,
            $"{T}: as the bubble forms, each caught thing's trail must be laid ({echoes?.Trails} ribbons) and the foe's one figure inside the 3 s must stand ({echoes?.ShownFigures} on show, {echoes?.ReachedFigures} reached)");
        Vector2 nearCaught = near.GlobalPosition;
        bool coinThere = IsInstanceValid(coin) && !coin.IsQueuedForDeletion();
        Expect(tape.IsWinding(near) && tape.IsWinding(boss) && coinThere && tape.IsWinding(coin),
            $"{T}: a foe, a boss and the other side's coin inside the bubble must be caught (foe {tape.IsWinding(near)} at {M(near.GlobalPosition.DistanceTo(bubble.GlobalPosition))} m, boss {tape.IsWinding(boss)}, coin {coinThere && tape.IsWinding(coin)})");
        if (!coinThere) return;
        Expect(!tape.IsWinding(far) && far.IsPhysicsProcessing(), $"{T}: a foe 25 m away was caught");
        Expect(!tape.IsWinding(her) && her.IsPhysicsProcessing() && !her.ControlsLocked, $"{T}: she is caught by her own bubble");
        Expect(IsInstanceValid(seed) && !tape.IsWinding(seed) && seed.IsPhysicsProcessing(), $"{T}: a team-mate's seed inside the bubble was caught — what is hers plays on");
        Expect(LiveBubbles(GetTree()) == volley && volley > 0, $"{T}: {volley} of her bubbles were out; {LiveBubbles(GetTree())} are after the catch");
        foreach (Node node in GetTree().GetNodesInGroup("pixolotl_bubble"))
            if (node is PixolotlBubble { Active: true } live)
                Expect(!tape.IsWinding(live), $"{T}: one of her own bubbles was caught by her bubble");
        Expect(Mathf.Abs(nearHurt - near.CurrentHp - def.UltCatchDamage) < 0.01f, $"{T}: the catch took {nearHurt - near.CurrentHp:0.#} HP from the foe, not {def.UltCatchDamage}");
        float bossCaught = boss.CurrentHP;

        // The stun: held still where they were caught.
        await Ticks(20);
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Caught && near.GlobalPosition.DistanceTo(nearCaught) < 0.01f && !near.IsPhysicsProcessing(),
            $"{T}: through the 0.5 s stun the foe must stand held where it was caught");
        for (int i = 0; i < 40 && bubble.Stage == PixolotlTimeBubble.Phase.Caught; i++) await Ticks(1);
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Rewinding, $"{T}: after the stun the rewind did not start ({bubble.Stage})");
        Expect(echoes != null && echoes.Trails >= 3 && echoes.ShownFigures == 1 && echoes.ReachedFigures == 0,
            $"{T}: through the stun the trails and the figure stand, and nothing has been reached ({echoes?.Trails} ribbons, {echoes?.ShownFigures} on show, {echoes?.ReachedFigures} reached)");

        // The rewind: at the tape's place on its own path, tick by tick (it walks a pen, so
        // its path lies over itself: the place is checked against the run's own cursor); she
        // moves freely meanwhile; a heal is banked.
        nearPath.Add(nearCaught);                   // where it was caught: the run's newest sample
        float worstOff = 0f;
        bool coinGone = false;
        Vector2 coinLast = coin.GlobalPosition;
        float herX = her.GlobalPosition.X, movedFreely = 0f, reachedAt = -1f;
        bool shiftDuringUlt = false, figureEarly = false;
        pad.Hold(ControlAction.MoveRight);
        int rewindTicks = 0;
        for (; rewindTicks < 400 && bubble.Stage == PixolotlTimeBubble.Phase.Rewinding; rewindTicks++)
        {
            await Ticks(1);
            if (bubble.Stage != PixolotlTimeBubble.Phase.Rewinding) break;
            float cursor = bubble.Run.Rewound * RewindTimeline.TicksPerSecond;
            int back = Mathf.Min((int)cursor, formed);
            Vector2 expected = nearPath[formed + 1 - back].Lerp(nearPath[Mathf.Max(0, formed - back)], cursor - (int)cursor);
            worstOff = Mathf.Max(worstOff, near.GlobalPosition.DistanceTo(expected));
            // The figure stands until the tape has carried the foe back to its moment (1.6 s
            // before the catch), is used up then, and is gone a little later.
            if (echoes != null)
            {
                float behind = bubble.Run.Rewound;
                if (behind < 1.3f) figureEarly |= echoes.ReachedFigures != 0 || echoes.ShownFigures != 1;
                if (echoes.ReachedFigures == 1 && reachedAt < 0f) reachedAt = behind;
            }
            if (rewindTicks == 40) movedFreely = her.GlobalPosition.X - herX;
            if (rewindTicks == 44) pad.Hold(ControlAction.Skill1);        // her Shift, while her ultimate runs
            if (rewindTicks == 70) shiftDuringUlt = her.Rewinding && tape.IsWinding(her) && tape.IsWinding(near);
            if (rewindTicks == 20)
            {
                pad.ReleaseAll();
                boss.Heal(30f);                     // lands on held HP
                Expect(boss.HpHeld && Mathf.Abs(boss.HpBanked - 30f) < 0.01f, $"{T}: a heal on held HP must be banked ({boss.HpBanked:0.#} banked, held {boss.HpHeld})");
            }
            if (IsInstanceValid(coin) && !coin.IsQueuedForDeletion()) coinLast = coin.GlobalPosition;
            else coinGone = true;
        }
        // Her Shift stays held past her ultimate's end: its arrival (a hit on what stands by
        // her) must not land in the numbers read below.
        float seconds = rewindTicks * Tick;
        GD.Print($"boss  the ult: {def.UltRewindSeconds:0.#} s wound back in {seconds:0.00} s after a {def.UltCastSeconds:0.#} s cast and a {def.UltCatchStunSeconds:0.#} s hold; the foe within {worstOff:0.000} px of the tape's place on its path");
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Over, $"{T}: the rewind did not end by itself ({bubble.Stage})");
        Expect(!figureEarly, $"{T}: the foe's figure was reached or gone before the tape had carried the foe 1.3 s back");
        Expect(reachedAt > 1.4f && reachedAt < 1.9f, $"{T}: the figure stood 1.6 s behind the catch and must be reached as the tape gets there, not at {reachedAt:0.00} s (−1 = never)");
        Expect(echoes != null && echoes.ReachedFigures == 1 && echoes.ShownFigures == 0,
            $"{T}: a reached figure plays its effect and goes: at the end of the rewind {echoes?.ReachedFigures} were reached and {echoes?.ShownFigures} still stand");
        Expect(worstOff < 0.75f, $"{T}: the caught foe was {worstOff:0.00} px from the tape's place on its path while it was wound back");
        Expect(seconds > 1.6f && seconds < 2.8f, $"{T}: 3 s of tape took {seconds:0.00} s to wind back at Shift's pace");
        Expect(movedFreely > Units.Px(1f), $"{T}: she moved {M(movedFreely)} m while they were wound back — only she is not affected");
        Expect(shiftDuringUlt, $"{T}: her Shift, held while her ultimate winds its catch back, must run beside it — a thing is in one rewind, and they take different things");

        // The release: 3 s back; HP down only; what was banked lands.
        Expect(near.GlobalPosition.DistanceTo(nearPath[formed + 1 - 180]) < 1f,
            $"{T}: the foe stands {M(near.GlobalPosition.DistanceTo(nearPath[formed + 1 - 180]))} m from where it was 3 s before the catch");
        Expect(near.IsPhysicsProcessing() && !tape.IsWinding(near) && !near.HpHeld, $"{T}: after the release the foe is still held");
        Expect(Mathf.Abs(near.CurrentHp - (nearHurt - def.UltCatchDamage)) < 0.01f,
            $"{T}: the foe was at {nearHurt + 100f:0} three seconds before, took 100 and the catch's {def.UltCatchDamage:0}: it must have {nearHurt - def.UltCatchDamage:0}, not {near.CurrentHp:0} — a wound is not given back");
        Expect(Mathf.Abs(boss.CurrentHP - (bossLow + 30f)) < 0.5f,
            $"{T}: the boss stood at {bossLow:0}, was healed 80 inside the window and 30 during the rewind, and was caught at {bossCaught:0}: it must end at {bossLow + 30f:0} (the old heal taken back, the new one banked), not {boss.CurrentHP:0}");
        Expect(coinGone && coinLast.DistanceTo(coinBirth) < Units.Px(1f),
            $"{T}: the other side's coin, 0.6 s old, must be wound to its launch and unspawned (gone {coinGone}, last seen {M(coinLast.DistanceTo(coinBirth))} m from its launch)");
        Expect(Mathf.IsEqualApprox(farHp, far.CurrentHp), $"{T}: the foe outside the bubble lost HP");
        // Two rewinds side by side end one by one: her ultimate's end leaves her Shift running.
        Expect(her.Rewinding && tape.IsWinding(her) && tape.Rewinding, $"{T}: her ultimate's end stopped her Shift (still held) — each rewind ends by itself");
        pad.ReleaseAll();
        for (int i = 0; i < 20 && her.Rewinding; i++) await Ticks(1);
        Expect(!her.Rewinding && !tape.IsWinding(her) && !tape.Rewinding, $"{T}: let go after her ultimate was over, her Shift did not end");
        await Ticks(40);
        Expect(GetTree().Root.FindChild("PixolotlTimeBubble", true, false) == null, $"{T}: the bubble's node outlived its fade");
        pad.ReleaseAll();
        _pads.Remove(pad);
    }

    // ---------------------------------------------------------------- 6b. her ultimate's switch; a Tab mid-cast

    /// <summary>Cases the game does not play by default or every time: the ultimate's own
    /// switch thrown on one bubble (what is of her side is caught too — never she); a boss
    /// whose phase line holds its HP up (the wind-down stops at the line); and a Tab that takes
    /// her body off the field while the bubble is still growing (it forms where it was,
    /// catches, winds back and ends without her).</summary>
    private async Task TapeUltSwitchAndTab(Node2D stage, RewindTimeline tape)
    {
        const string T = "the ult (its switch; a Tab mid-cast)";
        PixolotlDef def = CharacterTable.Pixolotl;
        float x = 3000f * Dp;
        Pixolotl her = PadPixolotl(stage, x, out VirtualPad pad);
        (CharacterController boss, _) = StageAsleep(stage, BossTable.PumpKing, new Vector2(x + Units.Px(4f), FloorY - 32f * Dp));
        Pen(stage, x - Units.Px(7f), x - Units.Px(3f));
        CrabFoe near = Crab(stage, x - Units.Px(5f), 1, 41);
        await Ticks(160);
        // The boss: hurt, then healed 80, both inside the window the rewind will walk; a
        // phase line 50 over its low point. Caught at low + 60, the tape would take it to low.
        boss.TakeHit(new HitInfo(200f, Vector2.Zero, 0f), boss.GlobalPosition);
        float bossLow = boss.CurrentHP;
        await Ticks(10);
        boss.Heal(80f);
        boss.SetHpFloor("probe", bossLow + 50f);
        Expect(!def.UltTakesHerSide, $"{T}: the game's ultimate takes her side's things too; the owner asked that only she is spared, and her things were read as hers");

        async Task<PixolotlTimeBubble> Cast()
        {
            her.GainUltCharge(her.MaxUltCharge);
            pad.Tap(ControlAction.Ult);
            for (int i = 0; i < 30 && her.UltCharge > 0f; i++) await Ticks(1);
            return GetTree().Root.FindChild("PixolotlTimeBubble", true, false) as PixolotlTimeBubble;
        }

        // 1. The switch thrown: a team-mate's seed inside is caught with the foe.
        PixolotlTimeBubble bubble = await Cast();
        Expect(bubble != null, $"{T}: a full ring and a press cast no bubble");
        if (bubble == null) return;
        bubble.TakesHerSide = true;
        await Ticks(50);
        Vector2 seedBirth = her.FeedbackCenter + new Vector2(Units.Px(1.5f), -Units.Px(4f));
        PomeSeed seed = ThrowSeed(stage, seedBirth, new Vector2(0f, -Units.Px(8f)));
        for (int i = 0; i < 80 && bubble.Stage == PixolotlTimeBubble.Phase.Casting; i++) await Ticks(1);
        bool seedThere = IsInstanceValid(seed) && !seed.IsQueuedForDeletion();
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Caught && seedThere && tape.IsWinding(seed) && tape.IsWinding(near),
            $"{T}: with the switch thrown, a team-mate's seed inside the bubble is caught with the foe (formed {bubble.Stage}, seed {seedThere && tape.IsWinding(seed)}, foe {tape.IsWinding(near)})");
        Expect(!tape.IsWinding(her) && her.IsPhysicsProcessing() && !her.ControlsLocked, $"{T}: with the switch thrown she is caught herself — only herself is never affected");
        float bossCaught = boss.CurrentHP;
        Expect(tape.IsWinding(boss) && Mathf.Abs(bossCaught - (bossLow + 80f - def.UltCatchDamage)) < 0.5f,
            $"{T}: the boss stood at {bossLow:0}, was healed 80 and caught: it must be held at {bossLow + 80f - def.UltCatchDamage:0} ({bossCaught:0}, caught {tape.IsWinding(boss)}) — the probe's premise");
        Vector2 seedLast = seedThere ? seed.GlobalPosition : seedBirth + new Vector2(0f, Units.Px(99f));
        for (int i = 0; i < 400 && bubble.Stage != PixolotlTimeBubble.Phase.Over; i++)
        {
            await Ticks(1);
            if (IsInstanceValid(seed) && !seed.IsQueuedForDeletion()) seedLast = seed.GlobalPosition;
        }
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Over && !tape.Rewinding, $"{T}: the rewind did not end by itself ({bubble.Stage})");
        Expect((!IsInstanceValid(seed) || seed.IsQueuedForDeletion()) && seedLast.DistanceTo(seedBirth) < Units.Px(1f),
            $"{T}: the seed, 0.6 s old, must be wound to its launch and unspawned (last seen {M(seedLast.DistanceTo(seedBirth))} m from it)");
        Expect(Mathf.Abs(boss.CurrentHP - (bossLow + 50f)) < 0.5f,
            $"{T}: a boss's phase line at {bossLow + 50f:0} holds its HP up — caught at {bossCaught:0} with {bossLow:0} on the tape behind it, it must end at the line, not {boss.CurrentHP:0}");
        boss.ClearHpFloor("probe");
        await Ticks(40);
        Expect(GetTree().Root.FindChild("PixolotlTimeBubble", true, false) == null, $"{T}: the bubble's node outlived its fade");

        // 2. A Tab takes her away 0.5 s into the cast, as GameManager does it.
        bubble = await Cast();
        Expect(bubble != null, $"{T}: the second cast made no bubble");
        if (bubble == null) return;
        await Ticks(30);
        Vector2 castAt = bubble.GlobalPosition;
        her.NotifySwitchedOut();
        her.QueueFree();
        _pads.Remove(pad);
        float nearHp = near.CurrentHp;
        for (int i = 0; i < 80 && bubble.Stage == PixolotlTimeBubble.Phase.Casting; i++) await Ticks(1);
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Caught && bubble.GlobalPosition.DistanceTo(castAt) < 0.01f,
            $"{T}: she left mid-cast: the bubble must form where it was ({bubble.Stage}, {M(bubble.GlobalPosition.DistanceTo(castAt))} m off)");
        Expect(tape.IsWinding(near) && Mathf.Abs(nearHp - near.CurrentHp - def.UltCatchDamage) < 0.01f,
            $"{T}: without her the catch still takes the foe (caught {tape.IsWinding(near)}) and {def.UltCatchDamage:0} HP ({nearHp - near.CurrentHp:0.#} taken)");
        for (int i = 0; i < 400 && bubble.Stage != PixolotlTimeBubble.Phase.Over; i++) await Ticks(1);
        Expect(bubble.Stage == PixolotlTimeBubble.Phase.Over && !tape.Rewinding && !tape.IsWinding(near) && near.IsPhysicsProcessing() && !near.HpHeld,
            $"{T}: without her the rewind must end and hand the foe back ({bubble.Stage}, held {near.HpHeld})");
        await Ticks(40);
        Expect(GetTree().Root.FindChild("PixolotlTimeBubble", true, false) == null, $"{T}: without her the bubble's node outlived its fade");
    }

    // ---------------------------------------------------------------- 7. cost

    /// <summary>T40's full field: 64 shots and 12 foes, with a fighter. Recorded for two
    /// seconds, then wound back for one.</summary>
    private async Task TapeCost(Node2D stage, RewindTimeline tape)
    {
        Pixolotl her = PadPixolotl(stage, 3000f * Dp, out VirtualPad pad);
        her.ShiftScope = RewindScope.Field;     // the dearest rewind: everything at once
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
        // One worst tick of 40 is at the mercy of the machine (a 1623 µs spike failed a 1500 µs
        // margin once, where 125–154 µs is usual — v0.15.8): hold it to T40's gameplay frame budget.
        Expect(recording < 4000.0 && rewinding < 4000.0, $"the tape: its worst tick cost {recording:0} µs recording and {rewinding:0} µs rewinding with a full field — T40's gameplay budget is 4000 µs a frame");
        Expect(recordedBytes == 0, $"the tape: recording a warm field allocated {recordedBytes} bytes in 100 ticks (T40: none)");
        _pads.Remove(pad);
    }
}

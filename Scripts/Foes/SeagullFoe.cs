using Godot;
using Fableland.Data;

/// <summary>
/// Seagull foe (FOES.gdd §4) — the aerial harasser. No gravity, momentum-based flight. Patrols at
/// a height of its own (the spawner's, <see cref="SeagullSky"/>), aggros by accelerating toward the
/// player's X while holding height. Skill 1 = Poop (every level), Skill 2 = Dash (lv6+).
///
/// Only terrain stops it: no bird, crab or fighter blocks or pushes it. Where something stops its
/// flight across — an obstacle, the map's edge — it turns round (FOES §4, Turning round): in patrol,
/// in the chase (it then flies the other way for a while), and out of a dive, which ends at the
/// first solid thing it touches.
/// </summary>
public partial class SeagullFoe : BaseFoe
{
    [Export] public PackedScene PoopScene;

    public override string FeedbackId => "seagull";

    /// <summary>The gull's numbers (Foes/Seagull.json): its body is played by the base; its sight,
    /// flight, poop and dash are read here.</summary>
    protected override string NumbersPath => SeagullNumbers.Path;
    private SeagullNumbers N;

    // Poop (skill 1) is the seagull's basic attack: available at all levels, unlike the standard
    // skill gate (FOES §4). Dash (skill 2) unlocks by Shared/FoeLevels.json.
    private bool PoopReady => _poopCd <= 0f;
    private float _poopCd;
    private float DashSpeed => Units.Px(N.Skill2.SpeedMps);

    private float _spawnX;
    private float _heightY;
    private bool _placed;
    private float _flightAccel;
    private float _lastOff;     // patrol: where it was against its reach on the last patrol tick
    private float _awayTimer;   // chase: it turned at an obstacle and flies the other way this long

    /// <summary>The height it patrols at, world px: its own, where it was spawned (FOES §4). Before
    /// its first tick, where it has been put.</summary>
    public float PatrolHeightY => _placed ? _heightY : GlobalPosition.Y;
    /// <summary>The way it flies across: −1 left, +1 right. Read-only, for checks.</summary>
    public float Heading => Dir;
    /// <summary>Chasing, it has turned at an obstacle and is flying the other way. Read-only, for checks.</summary>
    public bool TurnedAway => _awayTimer > 0f;

    private enum DashPhase { None, Telegraph, Dashing }
    private DashPhase _dash = DashPhase.None;

    /// <summary>No contact hit while dashing: it would land a tick before the dash's own 50 and
    /// its grace would refuse the dash (TBD #39, fixed v0.12.4).</summary>
    protected override bool ContactAllowed => _dash != DashPhase.Dashing;

    /// <summary>Read-only, for checks.</summary>
    public bool Dashing => _dash == DashPhase.Dashing;
    /// <summary>It has stopped and shows red before a dive. Read-only, for checks.</summary>
    public bool Telegraphing => _dash == DashPhase.Telegraph;
    private float _dashTimer;
    private Vector2 _dashDir = Vector2.Right;   // direction toward player, locked at telegraph start
    private bool _dashHit;
    private bool _diveFlown;                    // the dive has moved at least one tick

    protected override void InitFoe()
    {
        N = Balance.Load<SeagullNumbers>(NumbersPath);
        UseGravity = false;
        SightInterval = N.Sight.IntervalSec;
        // Only terrain stops a gull (FOES §4): solid ground, and nothing else — no bird, crab or
        // fighter blocks or pushes it, and it flies through one-way platforms. Set here, whatever
        // its scene says.
        CollisionMask = 1u << (Units.LayerGround - 1);
    }

    protected override void OnSpawnPlaced()
    {
        _spawnX = SpawnOrigin.X;
        _heightY = SpawnOrigin.Y;   // its own patrol height (set at spawn)
        _placed = true;
        var p = GetTree().GetFirstNodeInGroup("player") as CharacterController;
        // With no player at hand, the universal fighter's (Shared/Fighter.json).
        float groundAccel = p != null ? p.GroundAccel
            : Units.Px(Balance.Section<BodyNumbers>(SharedFighterNumbers.Path, "body").GroundAccelMps2);
        _flightAccel = groundAccel / N.Flight.TurnAccelDivisor;   // FOES §4: turn accel = player ground accel / 3
    }

    // ── Patrol: its own height; it turns at its reach from spawn, at an obstacle, at the map's edge ──
    protected override void UpdatePatrol(float dt)
    {
        if (_dash != DashPhase.None) return;   // dash owns movement while active
        _awayTimer = 0f;                        // nobody to steer back at
        // It turns back as it PASSES its reach, not for as long as it is beyond it: past its reach
        // with an obstacle on its way home, a gull told "home" every tick would fly into the obstacle,
        // turn, and be told "home" again — stuck against it.
        float off = GlobalPosition.X - _spawnX;
        float reach = Units.Px(N.Flight.PatrolReachM);
        if (off >= reach && _lastOff < reach) Dir = -1f;
        else if (off <= -reach && _lastOff > -reach) Dir = 1f;
        _lastOff = off;
        TurnRoundIfBlocked();
        Steer(Dir * CurrentMoveSpeed, dt);
        HoldHeight();
    }

    // ── Aggro: accelerate toward player's X, keep height ────────────────────────────
    protected override void UpdateAggro(float dt, CharacterController player)
    {
        if (_dash != DashPhase.None) return;
        if (_awayTimer > 0f) _awayTimer -= dt;   // it turned at an obstacle: it flies on the other way
        else
        {
            float dx = player.GlobalPosition.X - GlobalPosition.X;
            Dir = Mathf.Sign(dx == 0f ? Dir : dx);
        }
        // Steering straight back at the player would press it on the obstacle again at once.
        if (TurnRoundIfBlocked()) _awayTimer = N.Flight.TurnAwaySec;
        Steer(Dir * CurrentMoveSpeed, dt);
        HoldHeight();
    }

    // ── Turning round (FOES §4): an obstacle on its way, the map's edge ───────────────

    /// <summary>How far a surface's normal must lean against the gull's way across to stop its
    /// flight: a wall leans 1, ground that rises 1 in 2 leans 0.45; a level floor or ceiling leans 0,
    /// and a gull flies along those. Geometry, not balance.</summary>
    private const float FacingLean = 0.1f;

    /// <summary>Something stops its flight across, toward <paramref name="across"/> (−1, +1): its
    /// last move ran into solid ground that faces it, or its body is at the map's edge on that side
    /// (an open map has no wall there; a sealed one has, just past the edge).</summary>
    private bool BlockedAcross(float across)
    {
        if (across == 0f) return false;
        for (int i = 0; i < GetSlideCollisionCount(); i++)
            if (GetSlideCollision(i).GetNormal().X * across < -FacingLean) return true;
        if (FieldBounds() is not Rect2 field) return false;
        return across > 0f ? GlobalPosition.X + HitRadius >= field.End.X : GlobalPosition.X - HitRadius <= field.Position.X;
    }

    /// <summary>It turns round where something stops its flight across, and what stopped it took the
    /// speed it had into it: it flies away from the next tick on, it does not press. True when it turned.</summary>
    private bool TurnRoundIfBlocked()
    {
        if (!BlockedAcross(Dir)) return false;
        if (IntentVel.X * Dir > 0f) IntentVel.X = 0f;
        Dir = -Dir;
        return true;
    }

    private void Steer(float targetVx, float dt)
    {
        IntentVel.X = Mathf.MoveToward(IntentVel.X, targetVx, _flightAccel * dt);
        if (Mathf.Abs(IntentVel.X) > Units.Px(0.15625f)) FacingDir = Mathf.Sign(IntentVel.X);
    }

    private void HoldHeight()
    {
        // Steer vertically back to the fixed patrol height (also recovers from knockback).
        float dy = _heightY - GlobalPosition.Y;
        IntentVel.Y = Mathf.Clamp(dy * N.Flight.HeightReturnPerSec, -CurrentMoveSpeed, CurrentMoveSpeed);
    }

    // ── Skills ───────────────────────────────────────────────────────────────────────
    protected override void UpdateSkills(float dt, CharacterController player)
    {
        // Ongoing telegraph / dash progresses regardless of aggro so it always completes.
        if (_dash == DashPhase.Telegraph)
        {
            _dashTimer -= dt;
            IntentVel = Vector2.Zero;   // "stops moving for 1 s"
            if (_dashTimer <= 0f)
            {
                _dash = DashPhase.Dashing;
                _dashTimer = N.Skill2.DurationSec;
                _dashHit = false;
                _diveFlown = false;
                ClearTelegraphTint();
            }
            return;
        }
        if (_dash == DashPhase.Dashing)
        {
            _dashTimer -= dt;
            IntentVel = _dashDir * DashSpeed;   // dash toward the player
            if (!_dashHit && player != null &&
                (player.GlobalPosition - GlobalPosition).Length() < HitRadius + Units.Px(N.Skill2.ReachM))
            {
                _dashHit = true;   // pierces: one hit per dash, does not stop
                Vector2 kb = _dashDir * Units.Px(N.Skill2.KnockbackMps);   // knockback in dash direction
                Strike(player, new HitInfo(EffectiveDamage(N.Skill2.Damage), kb, N.Skill2.StunSec).From(this, "s2.dash"));
            }
            if (DiveMetSomething()) EndDive();
            else if (_dashTimer <= 0f) _dash = DashPhase.None;
            _diveFlown = true;
            return;
        }

        if (!CanAct || !IsAggro || player == null) return;

        // Tick the local poop cooldown (available from level 1, unlike standard Skill1 gate)
        if (_poopCd > 0f) _poopCd -= dt;

        // Skill 2 — Dash (priority when ready): telegraph then swoop.
        if (Skill2Ready)
        {
            StartSkill2Cooldown(N.Skill2.CooldownSec);
            _dash = DashPhase.Telegraph;
            _dashTimer = N.Skill2.TelegraphSec;
            // Lock dash direction toward the player at telegraph start — full 2D vector
            // (passes through platforms/soft-volumes; blocked only by ground per collision mask).
            Vector2 toPlayer = player.GlobalPosition - GlobalPosition;
            _dashDir = toPlayer.LengthSquared() > 0.01f ? toPlayer.Normalized() : new Vector2(FacingDir, 0f);
            SetTelegraphTint(new Color(1f, 0.3f, 0.3f), N.Skill2.TelegraphSec, DashSpeed * N.Skill2.DurationSec, _dashDir);   // red tell
            return;
        }

        // Skill 1 — Poop: basic attack available at all levels.
        if (PoopReady)
        {
            _poopCd = N.Skill1.CooldownSec;
            DropPoop();
        }
    }

    /// <summary>The dive's last move touched something solid, or carried it to the map's edge. (Only a
    /// move made diving counts: what it rested against while it showed red is not the dive's.)</summary>
    private bool DiveMetSomething() =>
        _diveFlown && (GetSlideCollisionCount() > 0 || BlockedAcross(Mathf.Sign(_dashDir.X)));

    /// <summary>
    /// A dive ends at the first solid thing it touches (FOES §4): it does not grind along it for the
    /// rest of its time. Off anything that stops its way across — a wall, rising ground, the map's
    /// edge — it turns round, and chasing it flies away for a while as after any turn; off level
    /// ground it swoops on the way it was going. Its height hold lifts it back either way.
    /// </summary>
    private void EndDive()
    {
        _dash = DashPhase.None;
        float across = Mathf.Sign(_dashDir.X);
        if (across == 0f) return;
        Dir = across;
        if (TurnRoundIfBlocked()) _awayTimer = N.Flight.TurnAwaySec;
    }

    private void DropPoop()
    {
        if (PoopScene == null) return;
        var poop = PoopScene.Instantiate<PoopProjectile>();
        poop.Numbers = N.Skill1;                      // before AddChild: its _Ready seeds its life
        GetParent().AddChild(poop);
        poop.GlobalPosition = GlobalPosition + new Vector2(0f, Units.Px(N.Skill1.DropBelowM));
        poop.Init(EffectiveDamage(N.Skill1.Damage));  // Init after AddChild
        poop.GravityScale = GravityScale;             // it falls as the seagull would
        PlayAnim("poop", restart: true);              // NOTE(animation): the strain of the drop
    }

    /// <summary>A gull looks down from the air: a tree's crown (sky cover) hides a body from it.</summary>
    protected override bool SkyCoverHides => true;

    // ── Sight: movement-facing cone (60°/10 m, 120°/12 m improved) ───────────────────
    protected override bool CanSeePlayer(CharacterController player)
    {
        bool improved = FoeStats.HasImprovedSight(CurrentLevel);
        float range = Units.Px(improved ? N.Sight.Improved.RangeM : N.Sight.RangeM);
        float half = Mathf.DegToRad((improved ? N.Sight.Improved.ConeDeg : N.Sight.ConeDeg) * 0.5f);
        Vector2 to = player.GlobalPosition - GlobalPosition;
        float dist = to.Length();
        if (dist > range) return false;
        if (dist < 1f) return true;
        Vector2 aim = new Vector2(FacingDir, 0f);   // retains last facing when still
        return to.Normalized().Dot(aim) >= Mathf.Cos(half);
    }

    protected override void DrawSight()
    {
        bool improved = FoeStats.HasImprovedSight(CurrentLevel);
        float range = Units.Px(improved ? N.Sight.Improved.RangeM : N.Sight.RangeM);
        float half = Mathf.DegToRad((improved ? N.Sight.Improved.ConeDeg : N.Sight.ConeDeg) * 0.5f);
        float center = FacingDir < 0f ? Mathf.Pi : 0f;
        Color c = IsAggro ? new Color(1f, 0.4f, 0.3f, 0.7f) : new Color(0.9f, 0.9f, 0.5f, 0.5f);
        Vector2 p0 = new Vector2(Mathf.Cos(center - half), Mathf.Sin(center - half)) * range;
        Vector2 p1 = new Vector2(Mathf.Cos(center + half), Mathf.Sin(center + half)) * range;
        DrawLine(Vector2.Zero, p0, c, Units.ViewPx(2f));
        DrawLine(Vector2.Zero, p1, c, Units.ViewPx(2f));
        DrawArc(Vector2.Zero, range, center - half, center + half, 24, c, Units.ViewPx(2f));
    }

    // ── Animation automata ──────────────────────────────────────────────────────────
    // The clips live in SeagullFoe.tscn, written by Tools/foe_art/build_foes.py from its clip
    // table: fly, aggro, telegraph, dash, poop — and death, which a husk plays
    // (BaseFoe.LeaveHusk). The state below only chooses among them; it changes no gameplay.
    // The telegraph's red is still the tint (a gameplay promise, T30 §2); the clip adds the pose.
    protected override void UpdateAnimator(float dt)
    {
        if (_dash == DashPhase.Telegraph)
        {
            PlayAnim("telegraph");
            return;
        }
        if (_dash == DashPhase.Dashing)
        {
            // The dive is drawn level, beak first; here it is turned down the line it flies.
            // The `dash` clip keys no turn of its own (the recipe's turn="script"), and every
            // other clip stands the sprite level again when it starts.
            PlayAnim("dash");
            if (Mathf.Abs(_dashDir.X) > 0.01f) Sprite.FlipH = _dashDir.X < 0f;   // it faces where it flies
            float lean = Mathf.Atan2(_dashDir.Y, Mathf.Abs(_dashDir.X));
            Sprite.Rotation = Sprite.FlipH ? -lean : lean;
            return;
        }
        if (AnimRunning("poop")) return;
        PlayAnim(IsAggro ? "aggro" : "fly");
    }
}

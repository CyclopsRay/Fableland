using Godot;
using Fableland.Data;

/// <summary>
/// Seagull foe (FOES.gdd §4) — the aerial harasser. No gravity, momentum-based flight,
/// no contact damage. Patrols at a fixed height, aggros by accelerating toward the
/// player's X while holding height. Skill 1 = Poop (lv4+), Skill 2 = Dash (lv6+).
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
    private float _flightAccel;

    private enum DashPhase { None, Telegraph, Dashing }
    private DashPhase _dash = DashPhase.None;

    /// <summary>No contact hit while dashing: it would land a tick before the dash's own 50 and
    /// its grace would refuse the dash (TBD #39, fixed v0.12.4).</summary>
    protected override bool ContactAllowed => _dash != DashPhase.Dashing;

    /// <summary>Read-only, for checks.</summary>
    public bool Dashing => _dash == DashPhase.Dashing;
    private float _dashTimer;
    private Vector2 _dashDir = Vector2.Right;   // direction toward player, locked at telegraph start
    private bool _dashHit;

    protected override void InitFoe()
    {
        N = Balance.Load<SeagullNumbers>(NumbersPath);
        UseGravity = false;
        SightInterval = N.Sight.IntervalSec;
    }

    protected override void OnSpawnPlaced()
    {
        _spawnX = SpawnOrigin.X;
        _heightY = SpawnOrigin.Y;   // fixed patrol height (set at spawn)
        var p = GetTree().GetFirstNodeInGroup("player") as CharacterController;
        // With no player at hand, the universal fighter's (Shared/Fighter.json).
        float groundAccel = p != null ? p.GroundAccel
            : Units.Px(Balance.Section<BodyNumbers>(SharedFighterNumbers.Path, "body").GroundAccelMps2);
        _flightAccel = groundAccel / N.Flight.TurnAccelDivisor;   // FOES §4: turn accel = player ground accel / 3
    }

    // ── Patrol: fixed height, turn at its reach from spawn (or on a wall) ─────────────
    protected override void UpdatePatrol(float dt)
    {
        if (_dash != DashPhase.None) return;   // dash owns movement while active
        float off = GlobalPosition.X - _spawnX;
        float reach = Units.Px(N.Flight.PatrolReachM);
        if (off >= reach) Dir = -1f;
        else if (off <= -reach) Dir = 1f;
        if (IsOnWall()) Dir = -Dir;            // arena is narrower than 100 m → wall-turn
        Steer(Dir * CurrentMoveSpeed, dt);
        HoldHeight();
    }

    // ── Aggro: accelerate toward player's X, keep height ────────────────────────────
    protected override void UpdateAggro(float dt, CharacterController player)
    {
        if (_dash != DashPhase.None) return;
        float dx = player.GlobalPosition.X - GlobalPosition.X;
        Dir = Mathf.Sign(dx == 0f ? Dir : dx);
        Steer(Dir * CurrentMoveSpeed, dt);
        HoldHeight();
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
            if (_dashTimer <= 0f) _dash = DashPhase.None;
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

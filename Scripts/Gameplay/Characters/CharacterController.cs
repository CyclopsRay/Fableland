using Godot;
using System;
using System.Collections.Generic;
using Fableland.Debug;
using Fableland.Data;
using Fableland.Run;

/// <summary>
/// Base class for playable characters — a Godot port of the Unity
/// CharacterController, trimmed to what the prototype needs and structured so
/// individual characters (Pomegraknight, and later Pixolotl/PumpKing/Cleopastar)
/// subclass it and override the ability hooks.
///
/// A fighter is on one <see cref="CombatSide"/> and reads its input from
/// <see cref="Controls"/>, never from the Input singleton: the player's keys by default,
/// a boss brain's virtual pad when the same kit fights on the Foe side (FOES.gdd §8).
///
/// Provides: movement + double-jump (with coyote time), HP/lives, i-frames,
/// knockback, death/respawn, a generic Burning status (DoT for non-immune
/// targets; a passive trigger for those who are), the hazard-driven OnFire/Frozen/Toxic
/// statuses (stackable, self-decaying — see <see cref="DecayingDebuff"/>), a
/// post-swing move-speed penalty, a melee cone helper, and a debug-draw hook that
/// subclasses use to visualize skill ranges.
///
/// Feedback (<c>Docs/Feedback.gdd</c>): the body raises its own cues on <see cref="CueBus"/>
/// (spawn, jump, land, death, statuses, one <see cref="HitCue"/> per hit taken), holds still
/// for hit-stop, and owns one hit-flash channel — it never names an effect, a sound or a
/// shake, and never calls a director.
///
/// ── ADDING A CHARACTER ────────────────────────────────────────────────
///   1. Subclass CharacterController.
///   2. Override InitCharacter() for stats / immunities.
///   3. Override HandleBA / HandleSkill1 / HandleSkill2 / HandleSkillUlt.
///   4. Override DrawDebug() to telegraph ranges.
///   5. (Later) override UpdateAnimator() once real animations exist.
/// ──────────────────────────────────────────────────────────────────────
/// </summary>
public partial class CharacterController : CharacterBody2D, ICombatTarget, IFeedbackBody
{
	// ── The body (T60, v0.16) ─────────────────────────────────────────────────────────
	// Set in _Ready, before InitCharacter, from this fighter's numeric file's `body`
	// (Data/Balance/<NumbersPath>.json, merged over Shared/Fighter.json): the one home of these
	// numbers. From then on they are the body's live state — a run's max HP, PumpKing's pumps
	// and a boss's row write them. Pixels per second here; metres in the file.
	/// <summary>Max HP: the file's <c>body.hp</c>, then a run's bonuses or a boss's row.</summary>
	public float MaxHP;
	public int MaxLives;
	/// <summary>Every kit's ult ring unless its file says otherwise: <c>Shared/Fighter.json</c>'s
	/// <c>body.ultChargeMax</c>, what Testing's ult % is a share of (Docs/TestingMode.gdd §3.3).</summary>
	public static float DefaultMaxUltCharge => Balance.Section<BodyNumbers>(SharedFighterNumbers.Path, "body").UltChargeMax;
	public float MaxUltCharge;
	public float UltChargeDealtRate;     // charge per point of damage dealt
	public float UltChargeReceivedRate;  // charge per point of damage received
	/// <summary>Charge gained every second the body is alive. 0 for protagonists; a boss's row
	/// sets its own (+10, Realms.gdd §13) through <c>BossSetup.ApplyRow</c>.</summary>
	public float UltChargePerSecond;

	public float MoveSpeed;          // px/s: body.moveSpeedMps
	public int MaxJumps;            // jumps before touching down again
	public float JumpCooldown;       // s: the universal least gap between jumps
	public float CoyoteTime;         // s: grace window after leaving a surface
	public float GroundAccel;        // px/s²: intent horizontal accel on ground
	public float AirAccel;           // …in the air
	public float GroundFriction;     // intent decel when no input, grounded
	public float AirFriction;        // …in the air
	public float ExternalDamping;    // decay of external (knockback) velocity

	[ExportGroup("Movement")]
	// The physical model, not balance: Units' axioms (a 2 m body, an 8 m jump in 1 s).
	[Export] public float JumpVelocity = -Units.JumpSpeed; // -2048 px/s (8 m jump)
	[Export] public float Gravity = Units.Gravity;         // 4096 px/s²

	[ExportGroup("Debug")]
	[Export] public bool ShowDebugRanges = true;

	// Events — GameManager/Hud subscribe to drive HUD and the life flow.
	public event Action<float, float, float, float> HpChanged;   // (curHP, maxHP, shield, tempHP)
	public event Action<float, float> UltChargeChanged; // (current, max)
	public event Action Died;
	/// <summary>Post-mitigation direct enemy damage that reached normal HP after shields/temp HP.
	/// Item reactions subscribe while held; hazards and DoT deliberately do not raise it.</summary>
	public event Action<float> DirectDamageTaken;
	/// <summary>Post-mitigation damage dealt by a melee-cone hit. The foe parameter identifies the
	/// target so a held reaction can bounce damage without re-triggering the melee event.</summary>
	public event Action<ICombatTarget, float> MeleeDamageDealt;
	/// <summary>Post-mitigation damage caused by this player. Projectiles and area skills report
	/// through <see cref="ReportDamageDealt"/> so omni-vamp-style held items are not melee-only.</summary>
	public event Action<float> DamageDealt;

	// Single-player prototype: lets Enemy credit ult charge for damage dealt
	// without needing a reference back to the player (mirrors ShakeCamera2D.Instance).
	// Only a Player-side body ever claims it.
	public static CharacterController LocalPlayer { get; private set; }

	/// <summary>Which side this fighter is on. The player's protagonists are on the Player
	/// side; a BOSS variant overrides this to <see cref="CombatSide.Foe"/> and from then on
	/// the base treats the body as an opponent: it joins the group the player's attacks
	/// iterate, sits on the Foes collision layer, owns no camera, never reads the keyboard,
	/// and its own attacks look for the player.</summary>
	public virtual CombatSide Side => CombatSide.Player;

	/// <summary>Where this body reads its input. Kits ask this — never <c>Input</c> or the
	/// mouse — so the same kit can be worn by the player or driven by an AI.</summary>
	public ICharacterControls Controls { get; private set; } = PlayerControls.Instance;

	/// <summary>Hand this body to another controller (a boss brain's pad, a test).</summary>
	public void UseControls(ICharacterControls controls) =>
		Controls = controls ?? (Side == CombatSide.Player ? PlayerControls.Instance : new VirtualPad());

	/// <summary>Radius of the circle the other side's hit tests treat this body as
	/// (KNOWLEDGE v0.1.5) — between the half-width and half-height of the 48×64 class shape.
	/// A body drawn larger (<see cref="SetBodyScale"/>) is a larger circle.</summary>
	public float HitRadius { get => _hitRadius * BodyScale; protected set => _hitRadius = value; }
	private float _hitRadius = Units.PlayerHeightPx * 0.45f;

	/// <summary>How many times its scene's size this body is (1 for every protagonist). A boss in a
	/// protagonist's body is drawn and stands larger (FOES.gdd §8.2): the whole node scales — the
	/// picture, the collision box and every child — the way the boss crab does.</summary>
	public float BodyScale { get; private set; } = 1f;

	/// <summary>Grow (or shrink) this body to <paramref name="size"/> times its scene's size, its feet
	/// where they stood. Its numbers do not change: reach, speed and every hit box a kit builds from
	/// its file stay in metres. Call after it is placed (a boss: in <c>BeginFight</c>).</summary>
	public void SetBodyScale(float size)
	{
		if (size <= 0f || Mathf.IsEqualApprox(size, BodyScale)) return;
		Vector2 feet = Feet;
		BodyScale = size;
		Scale = Vector2.One * size;
		GlobalPosition = feet - _feetOffset * size;
	}

	/// <summary>Every write passes the HP hold's gate (<c>CharacterController.Rewind.cs</c>,
	/// <see cref="IHpHold"/>): while her ultimate holds this body's HP, a change is banked.</summary>
	public float CurrentHP { get => _hpNow; private set => _hpNow = HeldHp(value); }
	private float _hpNow;
	public bool HasFrozenStatus => _frozenDebuff.Active;
	public bool HasOnFireStatus => _fire.Active;
	public bool HasToxicStatus => _toxic.Active;
	/// <summary>The points each hazard status holds now (0 when it is off) — read-only, for
	/// checks and tooling.</summary>
	public float OnFireStack => _fire.Stack;
	public float FrozenStack => _frozenDebuff.Stack;
	public float ToxicStack => _toxic.Stack;
	public Vector2 FacingDirection => new(Facing, 0f);

	/// <summary>Subclass hook: expose a shield pool for the HUD. Base returns 0;
	/// characters with a shield (e.g. PumpKing) override this.</summary>
	public virtual float Shield => 0f;

	/// <summary>Temporary HP granted by items/buffs. Absorbed before normal HP
	/// when taking damage. Shown in green on the HP bar.</summary>
	public float TempHP { get; protected set; }
	public float UltCharge { get; private set; }
	/// <summary>World seconds since this protagonist last dealt valid damage or received a
	/// valid damaging hit. Shared passives and wonder items use this single out-of-combat
	/// clock instead of maintaining drift-prone duplicate timers.</summary>
	public float CombatInactivitySeconds { get; private set; }
	public int LivesRemaining { get; private set; }
	public bool ControlsLocked { get; set; }
	/// <summary>Root status: blocks self-directed movement/jumps and new knockback, but not skills.</summary>
	public bool Trapped => _trappedTimer > 0f;
	/// <summary>Combat-side damage gate. Unlike the short post-hit i-frame timer, it also
	/// suppresses hazards, statuses and DoT. Held by named sources (golden rule 7): this
	/// property sets and clears the body's own (<see cref="KitInvincibleSource"/> — a skill
	/// such as Pixolotl's Shift, a boss standing down); the arena's end of a mission holds
	/// <see cref="ResolvedInvincibleSource"/>, which no kit can clear (audit v0.11.1 #13). A
	/// respawn clears every source.</summary>
	public bool Invincible
	{
		get => _invincibleSources.Count > 0;
		set => SetInvincible(KitInvincibleSource, value);
	}

	/// <summary>The body's own invincibility: what <see cref="Invincible"/>'s setter holds.</summary>
	public const string KitInvincibleSource = "kit";
	/// <summary>The terminal gate a resolved mission puts on the player's body.</summary>
	public const string ResolvedInvincibleSource = "mission.resolved";

	public void SetInvincible(string source, bool on)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (on) _invincibleSources.Add(source);
		else _invincibleSources.Remove(source);
	}

	public bool IsInvincibleFrom(string source) => _invincibleSources.Contains(source);

	/// <summary>Per-character cooldown state for the HUD's skill icons. Base has
	/// nothing to report; characters with a Shift/E override these.</summary>
	public virtual (float Remaining, float Max) ShiftCooldown => (0f, 0f);
	public virtual (float Remaining, float Max) ESkillCooldown => (0f, 0f);
	/// <summary>External arena actions honour this while a character is committed to a skill state.</summary>
	public virtual bool CanSwitchProtagonist => !ControlsLocked;
	/// <summary>Whether the arena may activate this body's held item this frame.</summary>
	public virtual bool CanUseHeldItem => !ControlsLocked;
	/// <summary>Freeze the body's world position without discarding a subclass-owned
	/// velocity snapshot. Temporal rewinds use this while their own state machine moves
	/// between historical positions.</summary>
	public virtual bool LocksPhysicalMotion => false;
	/// <summary>Relative simulation rate for this body. The default keeps existing protagonists unchanged.</summary>
	public virtual float LocalTimeRate => LocalTime.DefaultRate;
	/// <summary>Convert a world delta into this character's simulation delta.</summary>
	public float GetActDelta(float worldDelta) => LocalTime.ActDelta(worldDelta, LocalTimeRate);

	// Frozen = no self-directed action (control lock, death, or a gain-no window).
	private bool Frozen => ControlsLocked || _dead || _stunTimer > 0f;

	// Facing: +1 right, -1 left. Local-space, so debug draws and fire points read from it.
	protected float Facing = 1f;

	// Status shared across characters.
	protected bool IsBurning;
	protected bool BurnImmune;             // set in InitCharacter (Pomegraknight = true)
	protected float BurnDotPerSecond = 12f;

	/// <summary>1 + sum of active damage-dealt bonuses (e.g. OnFire → +0.2, Toxic → −0.2). Multiple
	/// sources add rather than multiply, so a 0.2 and a 0.3 bonus together give 0.5. Never below
	/// 0: penalties that add up past the whole blow leave a blow that deals nothing, not one that heals.</summary>
	protected float DamageDealtMultiplier
	{
		get
		{
			float sum = 0f;
			foreach (float v in _dealtDmgBonuses.Values) sum += v;
			return Mathf.Max(0f, 1f + sum);
		}
	}

	/// <summary>What this fighter's damage is multiplied by right now — read-only, for
	/// checks and tooling (a boss's is its row's share × the day's ATK multiplier).</summary>
	public float DamageDealtScale => DamageDealtMultiplier;

	/// <summary>Defense → damage-taken multiplier: dmg = 100/(100+defense). Aggregatable
	/// by source (e.g. Frozen → +30); base is 0, so no status means no mitigation.</summary>
	private float DefenseMultiplier
	{
		get
		{
			float defense = 0f;
			foreach (float v in _defenseBonuses.Values) defense += v;
			return 100f / (100f + Mathf.Max(-99f, defense));
		}
	}

	// OnFire's/Frozen's move-speed change. Multiplicative (not aggregated) since
	// only these two named statuses ever touch it. Only MoveSpeed is scaled —
	// accel/friction are left alone so this doesn't complicate momentum tuning.
	private float MoveMultiplier
	{
		get
		{
			float m = 1f;
			if (_fire.Active) m *= 1.2f;
			if (_frozenDebuff.Active) m *= 0.8f;
			return m;
		}
	}

	protected Sprite2D Sprite;
	protected AnimationPlayer Anim;        // may be null until animations are authored
	protected Node2D FirePoint;            // optional projectile origin
	protected ShakeCamera2D CameraShake;   // optional; present on the player

	private Vector2 _spriteRestScale = Vector2.One;
	private float _spriteFit = 1f;

	/// <summary>How many times larger than the scene's <c>Sprite2D</c> scale the clip on show
	/// is drawn. A fighter whose sheets draw the body at more than one size (a Rika clip draws
	/// it 192 px tall in its 256 px frame) keys this RATIO in every clip, the ones at 1 too: a
	/// player does not put back a track the next clip lacks. No clip keys
	/// <c>Sprite2D:scale</c>, which is in world units and is changed by whatever changes the
	/// world's scale (<c>Docs/Art/RikaAnimation.md</c> §8). Pixolotl, PumpKing and Sifu Pangda
	/// key it.</summary>
	[Export]
	public float SpriteFit
	{
		get => _spriteFit;
		set
		{
			_spriteFit = value;
			if (Sprite != null) Sprite.Scale = _spriteRestScale * value;
		}
	}

	/// <summary>The scene's <c>Sprite2D</c> scale: world pixels per pixel of the reference
	/// clip's sheet, whatever clip is on show.</summary>
	protected Vector2 SpriteRestScale => _spriteRestScale;

	// Hazard-driven statuses (distinct from the kit-level Burn status above):
	// OnFire boosts move + damage dealt while decaying itself as damage; Frozen
	// slows + grants defense the same way. Both are stackable "points" (max 99).
	private readonly DecayingDebuff _fire = new();
	private readonly DecayingDebuff _frozenDebuff = new();
	// Toxic (the acid's): the same stack with its own cap, and a weaker blow while it lasts —
	// no speed, no defense. Its numbers are Shared/Statuses.json's (ToxicStatus).
	private readonly DecayingDebuff _toxic = ToxicStatus.NewStack();
	// Aggregatable damage-dealt bonuses by source name (e.g. "OnFire" → +0.2, "Toxic" → −0.2);
	// total multiplier = 1 + sum of all active entries.
	private readonly Dictionary<string, float> _dealtDmgBonuses = new();
	// Aggregatable defense bonuses by source name (e.g. "Frozen" → +30).
	private readonly Dictionary<string, float> _defenseBonuses = new();
	private readonly Dictionary<string, float> _fireDurationExtensions = new();
	private readonly Dictionary<string, float> _frozenDurationExtensions = new();
	// Poise: how much of an incoming hit's knockback / gain-no window this body takes.
	// Multiplicative by source (a boss's poise × an item's), 1 when nothing is set — so a
	// protagonist is byte-for-byte unaffected. Set by BossTable rows today.
	private readonly Dictionary<string, float> _knockbackTakenScales = new();
	private readonly Dictionary<string, float> _stunTakenScales = new();
	// HP no hit, hazard or tick can take this body below, by source (Māra's lock); and rules
	// that may swallow a discrete hit before it lands (Māra's Devour). Empty on every
	// protagonist, so a fighter without them is byte-for-byte unaffected.
	private readonly Dictionary<string, float> _hpFloors = new();
	private readonly HashSet<string> _invincibleSources = new();
	private readonly Dictionary<string, Func<HitInfo, Vector2, bool>> _hitFilters = new();
	// ── Feedback (Docs/Feedback.gdd): hit-stop, merged hurt ticks, status loops, hit flash ──
	private HitStopClock _hitStop;
	private readonly HurtTickMeter _hurtTicks = new();
	private readonly BodyFlash _flash = new();
	// how the body is drawn on a slope: its pictures lowered to the ground under its middle (SlopeStance)
	private readonly SlopeStance _stance = new();
	/// <summary>How far down the body's pictures are drawn right now, px (0 off a slope).</summary>
	public float SlopeDropPx => _stance.DropPx;
	private FeedbackState _statusLoops;    // which status loops are started on the cue bus
	private string _feedbackId;
	private bool _spawnCueRaised;
	private bool _jumpBuffered;            // Jump pressed while the body was held by a stop
	private int _jumpOrdinal;              // which jump of this airtime the next one is
	private bool _wasOnFloor;
	// Where the bottom of this body's collision shape is, relative to its origin: its feet.
	private Vector2 _feetOffset = new(0f, Units.PlayerHeightPx * 0.5f);
	// Continuous environmental movement contributions (e.g. Cleopastar Blackholes).
	// Unlike _externalVel impulses, these are source-keyed target velocities and do not
	// decay. The owning field refreshes/clears its own key every physics tick.
	private readonly Dictionary<string, Vector2> _continuousExternalVelocity = new();
	protected Vector2 ContinuousExternalVelocity
	{
		get
		{
			Vector2 total = Vector2.Zero;
			foreach (Vector2 value in _continuousExternalVelocity.Values) total += value;
			return total;
		}
	}
	/// <summary>Velocity expressed in this body's local simulation seconds. Temporal
	/// projectiles inherit this value, then apply their own Local Time Rate exactly once.</summary>
	protected Vector2 LocalMotionVelocity => _intentVel + _externalVel + ContinuousExternalVelocity;

	/// <summary>Shared basic-attack magazine. Characters configure it in InitCharacter;
	/// the base owns ticking, persistence, reset, and item-facing speed modifiers.</summary>
	protected AmmoController Ammo { get; private set; }
	// The active scene node is a view of this run-state record. Keeping the binding lets
	// a projectile that outlives a Tab switch persist a just-triggered reload safely.
	private ProtagonistState _boundAmmoState;

	private float _burnTimer;
	private float _speedPenaltyTimer;
	private float _speedPenaltyMult = 1f;
	private float _invulnTimer;
	private int _jumpsRemaining;
	private float _airborneTimer;      // time since last touching a surface
	private bool _coyoteConsumed;      // whether the coyote-time jump loss already fired
	private bool _jumpedSinceGrounded; // whether a manual jump has used the grace window
	private bool _dead;
	protected bool Dead => _dead;
	/// <summary>In a soft volume that is swum in (water), and alive: what a swim clip reads.</summary>
	protected bool Swimming => _softVolumes.Swims && !_dead;
	private bool _dropping;
	private float _dropReleaseTimer;
	private float _jumpCdTimer;
	private float _stunTimer;          // gain-no window: no control; the pose holds or plays the stun clip
	private float _trappedTimer;
	// Every go-inside volume this body is in — its ground point inside (2026-12-14) — (a current
	// inside a sea, kelp in water), and what they add up to: resistance, buoyancy, carry.
	private readonly SoftVolumeSet _softVolumes = new();
	private readonly List<SoftVolume> _softEntered = new(), _softExited = new();
	protected const string SoftVolumeFlowSource = "softvolume.flow";
	// MapObjects.gdd §7a: where a moving block and another meet at this body, the one drawn in front decides.
	private readonly OverlapRule _overlap = new();
	/// <summary>The overlap rule as this body feels it now: what is left out for it (checks, the DBG overlay).</summary>
	public OverlapRule Overlap => _overlap;
	// Where the top of this body's own collision shape is, relative to its origin: its head.
	private Vector2 _crownOffset = new(0f, -Units.PlayerHeightPx * 0.5f);
	private Vector2 _intentVel;        // self-directed velocity (input/gravity/jump/field)
	private Vector2 _externalVel;      // impulses (knockback/wind/…); decays over time
	private Vector2 _spawnPoint;
	private Color _baseTint = Colors.White;

	public override void _EnterTree()
	{
		if (Side == CombatSide.Player)
		{
			LocalPlayer = this;
			return;
		}

		// A Foe-side fighter is built from a protagonist's scene, which carries the player's
		// view. Take the camera out before it enters the tree: once inside it would claim
		// ShakeCamera2D.Instance and could become the current camera. Children enter after
		// their parent, so this is the last moment it is still inert.
		Camera2D camera = GetNodeOrNull<Camera2D>("Camera2D");
		if (camera != null)
		{
			RemoveChild(camera);
			camera.QueueFree();
		}
		// Never the keyboard, not even for the frame before a brain is attached.
		if (Controls is PlayerControls) Controls = new VirtualPad();
	}

	public override void _ExitTree()
	{
		// Leaving mid-status (a Tab switch, a scene change): end the loops this body started.
		_statusLoops = StatusLoops.Sync(this, _statusLoops, FeedbackState.None);
		_flash.Clear();
		if (LocalPlayer == this) LocalPlayer = null;
	}

	public override void _Ready()
	{
		Sprite = GetNode<Sprite2D>("Sprite2D");
		_spriteRestScale = Sprite.Scale;   // the scene's scale, written for the reference clip
		SpriteFit = _spriteFit;
		Anim = GetNodeOrNull<AnimationPlayer>("AnimationPlayer");   // room for animation
		FirePoint = GetNodeOrNull<Node2D>("FirePoint");
		CameraShake = GetNodeOrNull<ShakeCamera2D>("Camera2D");
		_spawnPoint = GlobalPosition;

		foreach (Node child in GetChildren())
		{
			if (child is not CollisionShape2D { Shape: not null } body) continue;
			Rect2 box = body.Shape.GetRect();
			_crownOffset = body.Position + new Vector2(box.GetCenter().X, box.Position.Y);
			_feetOffset = body.Position + new Vector2(box.GetCenter().X, box.End.Y);
			break;
		}

		ApplyBodyNumbers();
		CurrentHP = MaxHP;
		LivesRemaining = MaxLives;
		if (Side == CombatSide.Player)
		{
			AddToGroup(CombatTargets.PlayerGroup);
		}
		else
		{
			// "enemy" = the player's attacks iterate me. Deliberately not "foe": that group
			// is the ambient spawn cap and the missions' foe sweeps (KNOWLEDGE v0.5.0).
			AddToGroup(CombatTargets.EnemyGroup);
			CollisionLayer = 0;
			SetCollisionLayerValue(Units.LayerFoes, true);      // player projectiles find it here
			CollisionMask = 0;
			SetCollisionMaskValue(Units.LayerGround, true);
			SetCollisionMaskValue(Units.LayerPlatform, true);
		}
		// Keep a walking body on a slope instead of stepping off it every tick (Units.cs).
		FloorSnapLength = Mathf.Max(FloorSnapLength, Units.FloorSnapPx);

		InitCharacter();
		_jumpsRemaining = MaxJumps + ExtraJumps;
		NotifyHpChanged();
		UltChargeChanged?.Invoke(UltCharge, MaxUltCharge);
	}

	/// <summary>Override for per-character stats, immunities, ammo config.</summary>
	protected virtual void InitCharacter() { }

	/// <summary>
	/// Where this fighter's numeric file is, under <c>res://Data/Balance/</c> (T60 §4): by default
	/// the protagonist file <see cref="CharacterTable"/> names for this kit's class, and
	/// <c>Shared/Fighter</c> for a body with no file of its own (Boss PumpKing until his kit's file
	/// lands). A kit overrides it to say so outright (a zone-6 boss reads its row's); a boss subclass
	/// overrides it to play the same kit code with its own file's numbers.
	/// </summary>
	protected virtual string NumbersPath => CharacterTable.RowOfKit(GetType().Name)?.NumbersPath ?? SharedFighterNumbers.Path;

	/// <summary>The body this fighter was built with: its file's <c>body</c>, read in _Ready.</summary>
	public BodyNumbers Body { get; private set; }

	/// <summary>Plays the file's <c>body</c>, and its <c>magazine</c> when it has one, before
	/// <see cref="InitCharacter"/> runs: a kit's own setup still has the last word (one that sets
	/// the same value again is harmless until its kit migrates).</summary>
	private void ApplyBodyNumbers()
	{
		string path = NumbersPath;
		Body = Balance.Section<BodyNumbers>(path, "body");
		MaxHP = Body.Hp;
		MaxLives = Body.Lives;
		MoveSpeed = Units.Px(Body.MoveSpeedMps);
		MaxJumps = Body.MaxJumps;
		JumpCooldown = Body.JumpCooldownSec;
		CoyoteTime = Body.CoyoteTimeSec;
		GroundAccel = Units.Px(Body.GroundAccelMps2);
		AirAccel = Units.Px(Body.AirAccelMps2);
		GroundFriction = Units.Px(Body.GroundFrictionMps2);
		AirFriction = Units.Px(Body.AirFrictionMps2);
		ExternalDamping = Units.Px(Body.ExternalDampingMps2);
		MaxUltCharge = Body.UltChargeMax;
		UltChargeDealtRate = Body.UltChargePerDamageDealt;
		UltChargeReceivedRate = Body.UltChargePerDamageTaken;
		if (Balance.HasSection(path, "magazine"))
			ConfigureAmmo(Balance.Section<MagazineNumbers>(path, "magazine")
				.ToAmmoDef(CharacterTable.RowOfPath(path)?.Id ?? BossTable.RowOfPath(path)?.Id ?? path), path);
	}

	/// <summary>Set an authored base HP during <see cref="InitCharacter"/> without leaving
	/// the pre-initialized current HP above the new maximum. Run hydration may replace this later.</summary>
	protected void SetBaseMaxHP(float maxHp)
	{
		MaxHP = Mathf.Max(1f, maxHp);
		CurrentHP = Mathf.Min(CurrentHP, MaxHP);
	}

	/// <summary>Configure this character's one shared BA magazine from its protagonist file's
	/// <c>magazine</c> (the base already did, from <see cref="NumbersPath"/>).</summary>
	protected void ConfigureAmmo(string characterId)
	{
		CharacterTable.TryGetAmmo(characterId, out CharacterAmmoDef def);
		ConfigureAmmo(def, characterId);
	}

	/// <summary>Configure the magazine from a definition the kit resolved itself (a BOSS
	/// variant's own row). <paramref name="what"/> only names it in the error.</summary>
	protected void ConfigureAmmo(CharacterAmmoDef def, string what)
	{
		if (def == null)
		{
			GD.PushError($"CharacterController: no ammo definition for '{what}'.");
			return;
		}
		Ammo = new AmmoController(def);
		Ammo.ReloadCompleted += OnAmmoReloaded;
		// The rules of a place outlive a magazine swap (a BOSS installs its own row's).
		foreach (KeyValuePair<string, float> scale in _reloadScales) Ammo.SetReloadMultiplier(scale.Key, scale.Value);
		foreach (KeyValuePair<string, float> scale in _placeAttackIntervalScales) Ammo.SetAttackIntervalMultiplier(scale.Key, scale.Value);
	}

	/// <summary>Subclass hook for visual/combo state that changes when a reload completes.</summary>
	protected virtual void OnAmmoReloaded(int restored) { }

	protected bool TryConsumeAmmo(int amount = 1)
	{
		bool consumed = Ammo != null && Ammo.TryConsume(amount);
		if (consumed) Ammo.Save(_boundAmmoState);
		return consumed;
	}
	protected void StartAmmoAttackInterval()
	{
		Ammo?.StartAttackInterval();
		Ammo?.Save(_boundAmmoState);
	}
	protected void RequestAmmoReload()
	{
		Ammo?.RequestReload();
		Ammo?.Save(_boundAmmoState);
	}
	/// <summary>Set the stored self-directed horizontal velocity for a committed movement
	/// phase. This stays separate from external knockback and is applied by normal physics.</summary>
	protected void SetIntentHorizontalVelocity(float velocityPxPerSecond) => _intentVel.X = velocityPxPerSecond;
	protected void SetAttackIntervalMultiplier(string source, float multiplier) => Ammo?.SetAttackIntervalMultiplier(source, multiplier);
	protected void ClearAttackIntervalMultiplier(string source) => Ammo?.ClearAttackIntervalMultiplier(source);

	/// <summary>Set or refresh a named continuous environmental velocity source. Multiple
	/// sources add; callers must clear their key when their field no longer affects us.</summary>
	public void SetContinuousExternalVelocity(string source, Vector2 velocity)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		_continuousExternalVelocity[source] = velocity;
	}

	public void ClearContinuousExternalVelocity(string source)
	{
		if (!string.IsNullOrWhiteSpace(source)) _continuousExternalVelocity.Remove(source);
	}

	/// <summary>What one named source moves this body by now (zero if it does not): for checks and readers.</summary>
	public Vector2 ContinuousExternalVelocityOf(string source) =>
		source != null && _continuousExternalVelocity.TryGetValue(source, out Vector2 v) ? v : Vector2.Zero;

	// ── Rules of a place (Docs/Zone6.gdd §7): a realm's law, zone 6, the run's seals ────────
	// Source-keyed like every modifier (golden rule 7), set by orchestration (ArenaRulesApplier)
	// before or after the body is ready. A kit never reads the map or the run (T00): it only
	// finds itself lighter, jumping more often, slower to reload…  Respawn keeps them.
	private readonly Dictionary<string, float> _gravityScales = new();
	private readonly Dictionary<string, int> _extraJumps = new();
	private readonly Dictionary<string, float> _jumpHeightScales = new();
	private readonly Dictionary<string, float> _moveSpeedScales = new();
	private readonly Dictionary<string, float> _gaitScales = new();
	private readonly Dictionary<string, float> _cooldownScales = new();
	private readonly Dictionary<string, float> _reloadScales = new();
	private readonly Dictionary<string, float> _placeAttackIntervalScales = new();

	/// <summary>Share of gravity this body feels (all sources multiplied; 1 = Units.Gravity's).</summary>
	public float GravityScale => ScaleOf(_gravityScales);
	/// <summary>Jumps added on top of <see cref="MaxJumps"/>.</summary>
	public int ExtraJumps
	{
		get { int n = 0; foreach (int v in _extraJumps.Values) n += v; return n; }
	}
	/// <summary>Jumps this body has before touching down again, all rules counted.</summary>
	public int JumpCharges => MaxJumps + ExtraJumps;
	/// <summary>Jump charges left right now (for checks and tooling).</summary>
	public int JumpsRemaining => _jumpsRemaining;
	/// <summary>Share of a jump's height that is left; the launch speed is scaled by its root.</summary>
	public float JumpHeightScale => ScaleOf(_jumpHeightScales);
	public float JumpLaunchScale => Mathf.Sqrt(Mathf.Max(0f, JumpHeightScale));
	/// <summary>Share of move speed that is left (walking, running, swimming).</summary>
	public float MoveSpeedScale => ScaleOf(_moveSpeedScales);
	/// <summary>Share of its own pace a body moves at under its own power — running, in the air, a soul's
	/// flight — but not swimming, where the sea sets every body's pace (a slower swimmer could not rise
	/// against its drop). A body's trait, not a rule of the place: a boss in a hero's body is heavier
	/// (FOES.gdd §8.2, 0.6); every other body 1.</summary>
	public float GaitScale => ScaleOf(_gaitScales);
	/// <summary>Multiplier on every skill cooldown the kit starts (<see cref="ScaleCooldown"/>).</summary>
	public float CooldownScale => ScaleOf(_cooldownScales);
	/// <summary>Multiplier on the magazine's reload time.</summary>
	public float ReloadScale => ScaleOf(_reloadScales);
	/// <summary>The magazine's reload time and basic-attack interval as they stand, every
	/// rule counted (read-only: checks and tooling; 0 without a magazine).</summary>
	public float ReloadSeconds => Ammo?.EffectiveReloadDelay ?? 0f;
	/// <summary>The basic-attack magazine now, for the HUD's pips: shots in it, and its size.</summary>
	public (int Current, int Capacity) Magazine => Ammo != null ? (Ammo.Current, Ammo.Capacity) : (0, 0);
	public float AttackIntervalSeconds => Ammo?.EffectiveAttackIntervalSeconds ?? 0f;

	public void SetGravityScale(string source, float scale) => SetScale(_gravityScales, source, scale);
	public void SetJumpHeightScale(string source, float scale) => SetScale(_jumpHeightScales, source, scale);
	public void SetMoveSpeedScale(string source, float scale) => SetScale(_moveSpeedScales, source, scale);
	public void SetGaitScale(string source, float scale) => SetScale(_gaitScales, source, scale);
	public void SetCooldownScale(string source, float scale) => SetScale(_cooldownScales, source, scale);

	// ── Crowd control a skill lays on this body (ICombatTarget; the Black Prison) ─────────
	// Held by sources like every modifier here. Move and jump are the two scales above.
	private readonly HashSet<string> _silenceSources = new();
	private readonly Dictionary<string, float> _sightLimits = new();

	/// <summary>True while any source silences this body: Skill 1, Skill 2 and the ultimate
	/// are not read; the basic attack is, and a skill already under way runs its course.</summary>
	public bool Silenced => _silenceSources.Count > 0;
	public bool IsSilencedBy(string source) => _silenceSources.Contains(source);

	public void SetSilenced(string source, bool on)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (on && ShrugsOff(CrowdControl.Silence, 0f)) return;
		if (on) _silenceSources.Add(source);
		else _silenceSources.Remove(source);
	}

	/// <summary>The kinds of crowd control a kit can shrug off (<see cref="ShrugsOff"/>).</summary>
	public enum CrowdControl { Stun, Trap, Silence }

	/// <summary>Subclass hook: crowd control is about to take hold of this body — a hit's stun
	/// or a trap, <paramref name="seconds"/> long, or a silence (no length: its source lifts
	/// it). Return true to shrug it off: it does not land, and nothing else about what brought
	/// it changes — a hit still deals its damage and its shove. The base shrugs nothing off.
	/// (Pixolotl: her arrival bubble takes one; the tape has her while her Shift winds.)</summary>
	protected virtual bool ShrugsOff(CrowdControl kind, float seconds) => false;

	/// <summary>How far this body sees, in px from its centre: the nearest cap any source holds,
	/// +∞ with none. A boss brain does not find the player past it (<c>BossSenses</c>); for the
	/// player's own body, whatever laid the cap darkens the view past it.</summary>
	public float SightLimitPx
	{
		get
		{
			float limit = float.PositiveInfinity;
			foreach (float value in _sightLimits.Values) limit = Mathf.Min(limit, value);
			return limit;
		}
	}

	public void SetSightLimit(string source, float metres)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		_sightLimits[source] = Units.Px(Mathf.Max(0f, metres));
	}

	public void ClearSightLimit(string source)
	{
		if (!string.IsNullOrWhiteSpace(source)) _sightLimits.Remove(source);
	}

	/// <summary>Set or clear (0) a named number of extra jumps. Charges already in hand change
	/// with it, so a body given a law in mid-air gets its jump now, not after landing.</summary>
	public void SetExtraJumps(string source, int jumps)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		int before = ExtraJumps;
		if (jumps == 0) _extraJumps.Remove(source);
		else _extraJumps[source] = jumps;
		_jumpsRemaining = Mathf.Max(0, _jumpsRemaining + ExtraJumps - before);
	}

	public void SetReloadScale(string source, float scale)
	{
		SetScale(_reloadScales, source, scale);
		if (string.IsNullOrWhiteSpace(source)) return;
		if (_reloadScales.TryGetValue(source, out float stored)) Ammo?.SetReloadMultiplier(source, stored);
		else Ammo?.ClearReloadMultiplier(source);
	}

	/// <summary>A place's multiplier on the basic-attack interval (a seal), kept across a
	/// magazine swap — unlike a kit's own <see cref="SetAttackIntervalMultiplier"/>.</summary>
	public void SetAttackIntervalScale(string source, float scale)
	{
		SetScale(_placeAttackIntervalScales, source, scale);
		if (string.IsNullOrWhiteSpace(source)) return;
		if (_placeAttackIntervalScales.TryGetValue(source, out float stored)) Ammo?.SetAttackIntervalMultiplier(source, stored);
		else Ammo?.ClearAttackIntervalMultiplier(source);
	}

	/// <summary>The cooldown a kit starts, after the place's rules (a seal can lengthen it).
	/// Every kit calls this where it starts a skill cooldown — and nowhere else.</summary>
	protected float ScaleCooldown(float seconds) => seconds * CooldownScale;

	/// <summary>
	/// Hydrate the live character from its run-state (T30 §1) — called by GameManager after
	/// spawn. MaxHP scales by the permanent additive max-HP percentage points; current HP is
	/// the carried ratio; run ATK/DEF fold into the existing aggregatable source dictionaries
	/// keyed "run:atk" / "run:def" (ATK → +BonusAtk/100 damage-dealt, DEF → flat defense).
	/// Additive Phase-3 hook. Purely additive to the status pools, so OnFire/Frozen still stack.
	/// </summary>
	public void HydrateRun(float baseMaxHp, float maxHpPercentPoints, float hpRatio, int bonusAtk, int bonusDef)
	{
		MaxHP = baseMaxHp * (1f + maxHpPercentPoints / 100f);
		CurrentHP = Mathf.Clamp(hpRatio, 0f, 1f) * MaxHP;
		if (bonusAtk != 0) _dealtDmgBonuses["run:atk"] = bonusAtk / 100f;
		if (bonusDef != 0) _defenseBonuses["run:def"] = bonusDef;
			DebugManager.Instance?.LogSystem($"HydrateRun HP%+{maxHpPercentPoints} ATK+{bonusAtk} DEF+{bonusDef} hpRatio={hpRatio:F2}");
					NotifyHpChanged();
	}

	/// <summary>Change max HP mid-fight, keeping the share of it this body has (a Weird Mushroom
	/// eaten in combat grows max and current HP together — ITEMS.gdd §7.13).</summary>
	public void RescaleMaxHp(float newMaxHp)
	{
		if (newMaxHp <= 0f || MaxHP <= 0f) return;
		float ratio = HpRatio;
		MaxHP = newMaxHp;
		CurrentHP = ratio * MaxHP;
		NotifyHpChanged();
	}

	/// <summary>Current HP as a fraction of max — written back to ProtagonistState on scene exit.</summary>
	public float HpRatio => MaxHP > 0f ? CurrentHP / MaxHP : 0f;

	/// <summary>Write this character's current HP ratio back to a <see cref="ProtagonistState"/>
	/// (the run copy). Used both on scene exit and on mid-combat protagonist switch (NODES §3.3).</summary>
	public void WriteBackToState(ProtagonistState p)
	{
		if (p == null) return;
		p.HpRatio = HpRatio;
		if (_boundAmmoState != null) Ammo?.Save(p);
		SaveUltChargeToState(p);
	}

	// The ult ring belongs to the protagonist, not to the body (v0.12.13): each keeps its own,
	// from fight to fight. A body writes its ring back only into the record it was filled from,
	// so a debug-worn body never pours its ring into another character's.
	private ProtagonistState _boundUltState;

	/// <summary>Take this protagonist's ring from the run (on entering a fight or being switched
	/// in, after InitCharacter). Filling it this way is not "becoming ready": no cue.</summary>
	public void LoadUltChargeFromState(ProtagonistState p)
	{
		_boundUltState = p;
		float charge = p == null || !float.IsFinite(p.UltCharge) ? 0f : p.UltCharge;
		UltCharge = Mathf.Clamp(charge, 0f, MaxUltCharge);
		UltChargeChanged?.Invoke(UltCharge, MaxUltCharge);
	}

	/// <summary>Give the ring back to the record it came from (switch-out, fight end, quit).</summary>
	public void SaveUltChargeToState(ProtagonistState p)
	{
		if (p == null || !ReferenceEquals(p, _boundUltState)) return;
		p.UltCharge = UltCharge;
	}

	/// <summary>Restore persisted BA ammo after InitCharacter has configured it.</summary>
	public void LoadAmmoFromState(ProtagonistState p)
	{
		_boundAmmoState = p;
		Ammo?.Load(p);
	}

	/// <summary>Save this character's current skill cooldown remaining times to a
	/// <see cref="ProtagonistState"/> (called on switch-out). The base has no skills —
	/// subclasses with Shift/E cooldowns override this.</summary>
	public virtual void SaveCooldownsToState(ProtagonistState p)
	{
		if (p == null) return;
		p.ShiftCdRemaining = 0f;
		p.ESkillCdRemaining = 0f;
	}

	/// <summary>Restore this character's skill cooldown remaining times from a
	/// <see cref="ProtagonistState"/> (called on switch-in, after HydrateRun). The base
	/// has no skills — subclasses with Shift/E cooldowns override this.</summary>
	public virtual void LoadCooldownsFromState(ProtagonistState p)
	{
		// No-op in the base — no skill cooldowns to restore.
	}

	/// <summary>Prepare a manually debug-swapped body for immediate test input without
	/// writing that convenience state back into the real run.</summary>
	public virtual void ResetDebugCombatState()
	{
		Ammo?.ResetForRespawn();
		// A debug-selected body may share the active party record for HP hydration, but
		// its own test attacks must not overwrite that record with another character's
		// magazine definition or reload timer.
		_boundAmmoState = null;
		// Nor its ring: a debug body starts empty (the debug page fills it) and keeps it to itself.
		_boundUltState = null;
		UltCharge = 0f;
		UltChargeChanged?.Invoke(UltCharge, MaxUltCharge);
	}

	/// <summary>Copy the internal velocity channels from another character so the incoming
	/// protagonist continues the outgoing one's trajectory (mid-air switch — NODES §3.3).
	/// Must be called while <paramref name="other"/> is still alive (before QueueFree).</summary>
	public void InheritVelocityFrom(CharacterController other)
	{
		if (other == null) return;
		_intentVel = other._intentVel;
		_externalVel = other._externalVel;
		// The jump under way comes with it: the same finger is on the same key.
		_jumpRiseSpeed = other._jumpRiseSpeed;
		_releaseGravityMult = other._releaseGravityMult;
		Velocity = (_intentVel + _externalVel) * LocalTime.ClampRate(LocalTimeRate);
	}

	/// <summary>A map piece throws this body upward (a springboard, MapObjects.gdd §8): its own
	/// vertical velocity becomes <paramref name="upSpeed"/> px/s upward, as a jump's would, and it
	/// leaves the floor this tick. Not a kit's business — the map calls it.</summary>
	public void Launch(float upSpeed)
	{
		if (_dead || upSpeed <= 0f) return;
		_intentVel.Y = -upSpeed;
		EndJumpRise();   // the map's throw, not a jump: letting go of Jump does not cut it
		Velocity = (_intentVel + _externalVel) * LocalTime.ClampRate(LocalTimeRate);
	}

	/// <summary>Capture both velocity channels for a temporal rewind. A total Velocity alone
	/// loses the distinction between controllable intent and decaying external impulses.</summary>
	protected (Vector2 Intent, Vector2 External) CaptureMovementVelocityState() => (_intentVel, _externalVel);

	/// <summary>Restore a velocity snapshot captured by <see cref="CaptureMovementVelocityState"/>.</summary>
	protected void RestoreMovementVelocityState(Vector2 intent, Vector2 external)
	{
		_intentVel = intent;
		_externalVel = external;
		EndJumpRise();   // a velocity put back is not a jump under the finger
		Velocity = (_intentVel + _externalVel) * LocalTime.ClampRate(LocalTimeRate);
	}

	public override void _Process(double delta)
	{
		float dt = GetActDelta((float)delta);
		// What is only shown runs in world time, whatever the body's own clock is doing.
		_flash.Tick((float)delta);
		_hurtTicks.Tick((float)delta);
		_stance.Tick(this, (float)delta);
		if (_dead) { if (ShowDebugRanges) QueueRedraw(); return; }
		CombatInactivitySeconds += (float)delta;
		if (UltChargePerSecond > 0f) GainUltCharge(UltChargePerSecond * dt);

		// Every clock keeps running through a hit-stop — cooldowns, ammo, statuses, the
		// gain-no window — and abilities are still read, so a press during a stop is never
		// lost and no timing in a fight depends on how often it was stopped. A stop holds
		// motion (_PhysicsProcess) and the animation (below), nothing else.
		UpdateTimers(dt);
		Ammo?.Tick(dt);
		UpdateStatus(dt);
		if (!_dead) _statusLoops = StatusLoops.Sync(this, _statusLoops, StatusState());
		if (!Frozen) HandleAbilities();

		// The pose (the stun rule, Docs/Art/RikaAnimation.md §8). A hit-stop holds the frame on
		// show. A stun (gain-no) holds it too, unless the fighter has a stun clip and enough of
		// the stun is left to play it (StunPose). Either way the kit's animator is not asked for
		// a clip until the stun is over, and knockback and gravity still move the body. Decided
		// every frame, so the animator takes over on the frame the stun clears. A dead body
		// never gets here: a death clip starts from Died (KNOWLEDGE, v0.12.25).
		bool stunned = _stunTimer > 0f;
		bool holdFrame = _hitStop.Active || (stunned && !StunPose());
		if (Anim != null) Anim.SpeedScale = holdFrame ? 0f : LocalTime.ClampRate(LocalTimeRate);
		if (!stunned && !_hitStop.Active) UpdateAnimator(dt);

		if (ShowDebugRanges) QueueRedraw();
	}

	private void UpdateTimers(float dt)
	{
		if (_speedPenaltyTimer > 0f)
		{
			_speedPenaltyTimer -= dt;
			if (_speedPenaltyTimer <= 0f) _speedPenaltyMult = 1f;
		}
		if (_invulnTimer > 0f)
		{
			_invulnTimer -= dt;
			// The blink waits for the hit flash: 0.8 s of i-frames opens on the blink's "off"
			// half, which hid the body on the very frame it was hit — and the flash with it
			// (seen in the VFX pass's first captures, v0.11.6). Flash means "hit"; then blink.
			Sprite.Visible = _flash.Active || Mathf.PosMod(_invulnTimer, 0.12f) < 0.06f;
			if (_invulnTimer <= 0f) Sprite.Visible = true;
		}
		if (_stunTimer > 0f) _stunTimer -= dt;
		if (_trappedTimer > 0f) _trappedTimer -= dt;
	}

	private void UpdateStatus(float dt)
	{
		if (IsBurning)
		{
			_burnTimer -= dt;
			if (!BurnImmune) ApplyDotDamage(BurnDotPerSecond * dt, HurtSource.Burn);
			if (_burnTimer <= 0f) IsBurning = false;
		}

		float fireDmg = _fire.Tick(dt);
		if (fireDmg > 0f) ApplyDotDamage(fireDmg, HurtSource.OnFire);
		float frozenDmg = _frozenDebuff.Tick(dt);
		if (frozenDmg > 0f) ApplyDotDamage(frozenDmg, HurtSource.Frozen);
		float toxicDmg = _toxic.Tick(dt);
		if (toxicDmg > 0f) ApplyDotDamage(toxicDmg, HurtSource.Toxic);

		if (_fire.Active) _dealtDmgBonuses["OnFire"] = 0.2f;
		else _dealtDmgBonuses.Remove("OnFire");

		if (_frozenDebuff.Active) _defenseBonuses["Frozen"] = 30f;
		else _defenseBonuses.Remove("Frozen");

		if (_toxic.Active) _dealtDmgBonuses[ToxicStatus.Source] = ToxicStatus.DealtBonus;
		else _dealtDmgBonuses.Remove(ToxicStatus.Source);

		UpdateStatusTint();
	}

	/// <summary>The colour this body wears when no status is on show: white for every hero; a BOSS in a
	/// hero's body is given a darker one (<c>BossLook</c>). A status tint still replaces it while it lasts,
	/// so a burning or frozen boss reads as burning or frozen first.</summary>
	public void SetBaseTint(Color tint)
	{
		_baseTint = tint;
		if (Sprite != null) UpdateStatusTint();
	}

	/// <summary>The colour worn with no status on show (read-only, for checks).</summary>
	public Color BaseTint => _baseTint;

	// One owner of Sprite.SelfModulate: the status on show. Frozen first, then Burning or OnFire, then Toxic.
	private void UpdateStatusTint()
	{
		if (_frozenDebuff.Active) Sprite.SelfModulate = new Color(0.55f, 0.85f, 1f);
		else if (IsBurning || _fire.Active) Sprite.SelfModulate = new Color(1f, 0.55f, 0.35f);
		else if (_toxic.Active) Sprite.SelfModulate = ToxicStatus.Tint;
		else Sprite.SelfModulate = _baseTint;
	}

	public override void _PhysicsProcess(double delta)
	{
		// Where the last tick left the body: how far the ground lies under its middle, on a slope.
		_stance.Measure(this);
		// The first tick finds the body where its spawner put it (_Ready ran before that).
		if (!_spawnCueRaised)
		{
			_spawnCueRaised = true;
			CueBus.Emit(this, "spawn");
		}
		// Which soft volumes the body is in: those that hold its ground point (2026-12-14). Asked
		// every tick, held or not — geometry only — so the cues and what is read are always current.
		RefreshSoftVolumes();

		// Hit-stop: the body holds exactly where it is and keeps both velocity channels, so
		// it resumes with the motion it had (plus any knockback the hit added). Jump is an
		// edge read here, in the physics loop — remember a press that falls inside a stop.
		if (HoldForHitStop((float)delta))
		{
			if (Controls.JustPressed(ControlAction.Jump)) _jumpBuffered = true;
			return;
		}

		if (LocksPhysicalMotion)
		{
			// Do not integrate gravity, momentum, knockback, or continuous fields while a
			// kit has explicitly frozen this body. The stored channels are preserved so
			// the kit can restore its selected historical velocity when the lock ends.
			Velocity = Vector2.Zero;
			return;
		}

		float dt = GetActDelta((float)delta);
		float motionRate = LocalTime.ClampRate(LocalTimeRate);
		if (_jumpCdTimer > 0f) _jumpCdTimer -= dt;

		// Soft volumes (membership was refreshed at the top of the tick): let their currents carry
		// the body. Refreshed every tick (not on enter/exit) so a respawn inside a current keeps it.
		// Where a moving block and another meet at the body, the one drawn in front decides (MapObjects.gdd §7a):
		// before the carry, the swimming and the move read what the body is in and on.
		_overlap.Tick(this, _softVolumes, (float)delta);
		// A moving volume carries the body by its own velocity at the ground point: that is the point in it.
		Vector2 softFlow = _softVolumes.FlowAt(GroundPoint);
		if (softFlow != Vector2.Zero && !_dead) SetContinuousExternalVelocity(SoftVolumeFlowSource, softFlow);
		else ClearContinuousExternalVelocity(SoftVolumeFlowSource);

		// Inside a soft volume a fighter swims: Up and Down steer as Left and Right do, and
		// the volume's slow drop stands in for gravity (SoftVolumeSet.SwimVertical).
		// NOTE(animation): a swim clip reads `Swimming` (Pixolotl does); `rise` is the state a
		// float-up / sink clip would read, and has no accessor yet.
		bool controllable = !Frozen && !Trapped;
		bool swimming = Swimming;
		float swimSpeed = MoveSpeed * MoveMultiplier * MoveSpeedScale;
		float rise = 0f;   // −1 swims up, +1 swims down
		if (swimming && controllable)
		{
			// Through Controls, like every other button: a BOSS is this class on a brain's
			// pad, and the player's Up / Down must swim the player only (KNOWLEDGE v0.10.11).
			if (Controls.Held(ControlAction.MoveDown)) rise += 1f;
			// Up pushes only while the head is under. At the surface a swimmer settles with
			// its head there; a jump carries it out.
			if (Controls.Held(ControlAction.MoveUp) && _softVolumes.Covers(Crown)) rise -= 1f;
		}

		// Vertical intent: gravity accumulates (momentum); jump sets it. A passive body in a
		// buoyant medium keeps only part of gravity: buoyancy and gravity are simply added.
		if (!IsOnFloor())
		{
			if (swimming)
			{
				EndJumpRise();   // a body that swims is steered: nothing of a jump is left to cut
				_intentVel.Y = SwimVertical(rise, swimSpeed, dt);
			}
			else _intentVel.Y = AfterGravity(_intentVel.Y, Gravity * GravityScale * _softVolumes.GravityScale, dt);

			// Coyote time: leaving a surface doesn't cost a jump for CoyoteTime
			// seconds (so you can still edge-jump), but if that window elapses
			// without a manual jump, one jump is forfeited — this is what stops
			// a 1-jump character from jumping anytime mid-air after walking off
			// a ledge, while still allowing the edge jump itself.
			_airborneTimer += dt;
			if (!_jumpedSinceGrounded && !_coyoteConsumed && _airborneTimer >= CoyoteTime)
			{
				_coyoteConsumed = true;
				_jumpsRemaining = Mathf.Max(0, _jumpsRemaining - 1);
			}
		}
		else
		{
			if (_intentVel.Y > 0f) _intentVel.Y = 0f;
			if (swimming && rise < 0f) _intentVel.Y = SwimVertical(rise, swimSpeed, dt);   // swim up off the bottom
			if (ShouldRefreshJumpsFromFloor())
				RefreshJumps();   // ordinary ground/platform support refreshes jumps
		}

		// A SoftVolume is not a physical floor, but its fable traversal contract grants
		// jump support while the body is inside: a jump there is a stroke, as often as the
		// universal JumpCooldown allows, on top of the swimming (cloud/tree jump chains).
		// Refresh before reading jump input so a charge can be used on this same physics tick.
		// Only a volume the body swims in refills: a kit volume (Cleopastar's star) must let her
		// run out, or the jump it exists to give is never asked for (audit v0.11.1 #17).
		if (_softVolumes.Swims && !_dead) RefreshJumps();

		float inputDir = 0f;
		if (controllable)
		{
			if (Controls.Held(ControlAction.MoveLeft)) inputDir -= 1f;
			if (Controls.Held(ControlAction.MoveRight)) inputDir += 1f;

			if ((Controls.JustPressed(ControlAction.Jump) || _jumpBuffered) && _jumpCdTimer <= 0f)
			{
				bool spentNormalJump = _jumpsRemaining > 0;
				// A character-specific support (Cleopastar's normal star) is asked
				// only when every ordinary jump charge has been spent.
				if (spentNormalJump || TryUseExhaustedJumpSupport())
				{
					// Off the ground (or its coyote grace) it is a ground jump; inside a soft
					// volume a stroke; anything else is an air jump.
					bool fromGround = IsOnFloor() || (!_jumpedSinceGrounded && !_coyoteConsumed);
					// A place may make every jump lower or higher: the launch scales by the
					// root of the height share (h = v²/2g), whatever the gravity here.
					float launch = JumpVelocity * JumpLaunchScale;
					_intentVel.Y = launch;
					// Jump height by hold (CharacterController.MoveFeel.cs): from here on, letting
					// go cuts this rise short — if this body's controls say a release counts (the
					// keyboard; a pad only when its driver opted in), and never for a stroke.
					BeginJumpRise(-launch);
					if (spentNormalJump) _jumpsRemaining--;
					_jumpCdTimer = JumpCooldown;
					_jumpedSinceGrounded = true;
					_jumpOrdinal++;
					CueBus.Emit(this, "jump", variant: _jumpOrdinal, magnitude: -launch,
						direction: Vector2.Up, tag: _softVolumes.InMedium ? "swim" : fromGround ? null : "air",
						at: Feet);
				}
			}

			UpdateDropThrough(Controls.Held(ControlAction.MoveDown), dt);
		}
		_jumpBuffered = false;   // a press held over a stop is good for the tick after it only

		// Horizontal intent with momentum: accelerate toward the target, friction to stop.
		// OnFire/Frozen only scale MoveSpeed — accel/friction are untouched.
		float target = inputDir * MoveSpeed * _speedPenaltyMult * MoveMultiplier * MoveSpeedScale * GaitScale;
		float rate = Mathf.Abs(inputDir) > 0.01f ? (IsOnFloor() ? GroundAccel : AirAccel)
												 : (IsOnFloor() ? GroundFriction : AirFriction);
		_intentVel.X = Mathf.MoveToward(_intentVel.X, target, rate * dt);

		if (swimming) _intentVel = _softVolumes.Swim(_intentVel, swimSpeed, dt);
		else if (!_dead) _intentVel = _softVolumes.Resist(_intentVel, swimSpeed, dt);

		// External velocity (knockback/wind/…) decays independently; a SoftVolume only
		// damps it harder.
		float damping = ExternalDamping * _softVolumes.ExternalDampingMult;
		_externalVel = _externalVel.MoveToward(Vector2.Zero, damping * dt);

		// Intent/external velocity is stored in local-time units. Godot integrates its
		// Velocity over the world physics tick, so output must be rate-scaled as well.
		Velocity = LocalMotionVelocity * motionRate;
		float fallSpeed = Velocity.Y;
		// The move, then its tolerance (CharacterController.MoveFeel.cs): a low lip is stepped
		// over and a clipped ceiling corner passed, where the plain slide would have stopped.
		SlideWithTolerance((float)delta);
		ReconcileCollisions();

		bool onFloor = IsOnFloor();
		if (onFloor && !_wasOnFloor && fallSpeed >= FeedbackTable.LandCueMinSpeed && !_dead)
			CueBus.Emit(this, "land", magnitude: fallSpeed, direction: Vector2.Down, at: Feet);
		_wasOnFloor = onFloor;

		if (inputDir > 0.01f) { Facing = 1f; Sprite.FlipH = false; }
		else if (inputDir < -0.01f) { Facing = -1f; Sprite.FlipH = true; }
		else if (!Frozen) FaceByHint();
	}

	/// <summary>A controller may turn a standing fighter (a boss watching the player). A
	/// player's facing only ever follows their movement keys: their hint is always 0.</summary>
	protected void FaceByHint()
	{
		float hint = Controls.FacingHint;
		if (hint > 0.01f) { Facing = 1f; Sprite.FlipH = false; }
		else if (hint < -0.01f) { Facing = -1f; Sprite.FlipH = true; }
	}

	/// <summary>Full jump refresh + reset of the coyote-time bookkeeping, called
	/// whenever a solid surface (ground/platform) or active SoftVolume supports a jump.</summary>
	private void RefreshJumps()
	{
		_jumpsRemaining = MaxJumps + ExtraJumps;
		_airborneTimer = 0f;
		_coyoteConsumed = false;
		_jumpedSinceGrounded = false;
		_jumpOrdinal = 0;
	}

	/// <summary>Most solid floors restore jump charges. A character may opt out for a
	/// transient support surface that should be consumed only by an exhausted jump.</summary>
	protected virtual bool ShouldRefreshJumpsFromFloor() => true;

	/// <summary>Optional last-resort support, considered only after normal jump charges
	/// are exhausted. Returning true authorizes the normal jump launch for this input.</summary>
	protected virtual bool TryUseExhaustedJumpSupport() => false;

	/// <summary>Zero the velocity channels that ran into a surface, so gravity/knockback
	/// don't accumulate against a wall or floor.</summary>
	private void ReconcileCollisions()
	{
		if (IsOnFloor() && _externalVel.Y > 0f) _externalVel.Y = 0f;
		// Godot's flags are the plain slide's: a ceiling corner the body was nudged past, or a lip
		// it was lifted over, still reads as a ceiling or a wall until the next move.
		if (HitCeiling)
		{
			if (_intentVel.Y < 0f) _intentVel.Y = 0f;
			if (_externalVel.Y < 0f) _externalVel.Y = 0f;
		}
		if (BlockedByWall) _externalVel.X = 0f;
	}

	/// <summary>
	/// Press-down drop-through for one-way platforms. Starting a drop removes the
	/// Platform layer from our collision mask so we fall through; holding down
	/// keeps it off (fall further — "how long you press decides how far"), and
	/// releasing re-solidifies so the next platform below catches us. Ground is a
	/// separate layer and stays solid, so this never drops us through the ground.
	/// </summary>
	private void UpdateDropThrough(bool wantDrop, float dt)
	{
		if (wantDrop && IsOnFloor() && !_dropping)
		{
			_dropping = true;
			_dropReleaseTimer = 0.25f;
			SetCollisionMaskValue(Units.LayerPlatform, false);
		}
		if (_dropping)
		{
			_dropReleaseTimer = wantDrop ? 0.25f : _dropReleaseTimer - dt;
			if (_dropReleaseTimer <= 0f)
			{
				_dropping = false;
				SetCollisionMaskValue(Units.LayerPlatform, true);
			}
		}
	}

	// ── SoftVolumes: swimming ─────────────────────────────────────────────
	/// <summary>The top of this body's head, in world space.</summary>
	private Vector2 Crown => GlobalPosition + _crownOffset * BodyScale;

	private float SwimVertical(float rise, float swimSpeed, float dt) =>
		_softVolumes.SwimVertical(_intentVel.Y, rise, swimSpeed * _speedPenaltyMult, swimSpeed,
			AirAccel, AirFriction, Gravity * GravityScale, dt);

	/// <summary>The body's ground point (the ground point rule, 2026-12-14; <see cref="GroundPointRule"/>): the middle of
	/// the bottom of its box, a hand's breadth up. It is in a soft volume while this point is inside the volume.</summary>
	public Vector2 GroundPoint => GroundPointRule.FromSoles(Feet);

	/// <summary>True while the body is in <paramref name="volume"/> (its ground point inside; checks, a kit's support).</summary>
	public bool InSoftVolume(SoftVolume volume) => _softVolumes.Contains(volume);

	/// <summary>The soft volumes the body is in now (read-only: checks, the DBG overlay).</summary>
	public IReadOnlyList<SoftVolume> SoftVolumesInside => _softVolumes.Inside;

	/// <summary>The soft volumes the body's box touches now — the ones it may be in (read-only: checks).</summary>
	public IReadOnlyList<SoftVolume> SoftVolumesNear => _softVolumes.Near;

	/// <summary>The engine says the body's box touches <paramref name="v"/>: it is near it, and is in it once the volume
	/// holds its ground point (<see cref="RefreshSoftVolumes"/>, the next tick).</summary>
	public void EnterSoftVolume(SoftVolume v) => _softVolumes.Approach(v);

	/// <summary>The engine says the body's box has left <paramref name="v"/> (or a kit takes its volume away): the body is
	/// not in it.</summary>
	public void ExitSoftVolume(SoftVolume v)
	{
		bool wasInside = _softVolumes.InMedium;
		if (_softVolumes.Leave(v) && wasInside && !_softVolumes.InMedium) SoftVolume.RaiseCrossing(this, v, entered: false);
	}

	/// <summary>
	/// The ground point rule, once a tick: of the volumes the body's box touches it is in those that hold its ground point
	/// (<see cref="SoftVolumeSet.Refresh"/>). A volume newly in is offered to the overlap rule first (left out from its
	/// first moment if the body stands on a one-way drawn in front of it, MapObjects.gdd §7a), then one cue is raised for
	/// going into a medium or out of every medium — not one per tile.
	/// </summary>
	protected void RefreshSoftVolumes()
	{
		_softVolumes.Prune();
		bool wasInside = _softVolumes.InMedium;
		_softVolumes.Refresh(GroundPoint, GroundPointRule.EdgeMarginPx, _softEntered, _softExited);
		if (_softEntered.Count == 0 && _softExited.Count == 0) return;
		foreach (SoftVolume v in _softEntered) _overlap.Admit(this, _softVolumes, v);
		if (!wasInside && _softVolumes.InMedium) SoftVolume.RaiseCrossing(this, CrossedMedium(_softEntered), entered: true);
		else if (wasInside && !_softVolumes.InMedium) SoftVolume.RaiseCrossing(this, CrossedMedium(_softExited), entered: false);
		// Cancel any in-progress platform drop so we don't leave the mask off.
		if (_softEntered.Count > 0 && _dropping) { _dropping = false; SetCollisionMaskValue(Units.LayerPlatform, true); }
	}

	/// <summary>The volume a crossing cue is tagged with: the first medium of those crossed, else the first.</summary>
	private static SoftVolume CrossedMedium(List<SoftVolume> crossed)
	{
		foreach (SoftVolume v in crossed) if (IsInstanceValid(v) && v.IsMedium) return v;
		return crossed.Count > 0 ? crossed[0] : null;
	}

	// ── Ability hooks ─────────────────────────────────────────────────────
	private void HandleAbilities()
	{
		if (Controls.JustPressed(ControlAction.Attack)) HandleBA();
		// A silence takes the skills and leaves the basic attack (Docs/PumpKing.gdd, the Black
		// Prison). A press made while silenced is gone, not saved for later.
		if (Silenced) return;
		if (Controls.JustPressed(ControlAction.Skill1)) HandleSkill1();
		if (Controls.JustPressed(ControlAction.Skill2)) HandleSkill2();
		if (Controls.JustPressed(ControlAction.Ult)) HandleSkillUlt();
	}

	protected virtual void HandleBA() { }
	protected virtual void HandleSkill1() { }
	protected virtual void HandleSkill2() { }
	protected virtual void HandleSkillUlt() { }

	/// <summary>No-op until real animations exist; override and drive Anim here.</summary>
	protected virtual void UpdateAnimator(float dt) { }

	/// <summary>The clip a stunned fighter plays, when its library has one (the stun rule:
	/// <c>Docs/Art/RikaAnimation.md</c> §8).</summary>
	public const string StunClip = "stun";

	/// <summary>How much of a stun, in the body's own seconds, must be left when no hit-stop
	/// holds the body any more for its <see cref="StunClip"/> to start: three frames of a
	/// 10 fps loop. A shorter stun holds the frame on show, which reads as a jolt; one or two
	/// frames of a loop read as a twitch.</summary>
	public const float StunClipMinSeconds = 0.3f;

	/// <summary>Whether this body's stun may show its <see cref="StunClip"/> now. A kit answers
	/// false while it wears a form the clip does not draw (PumpKing's soul): a stun then holds
	/// the frame on show, as it does for a fighter without the clip.</summary>
	protected virtual bool CanPlayStunClip => true;

	/// <summary>The gain-no window is open: the body cannot act, and its pose follows the stun
	/// rule.</summary>
	protected bool Stunned => _stunTimer > 0f;

	/// <summary>Whether a stunned body that no hit-stop holds shows its <see cref="StunClip"/>
	/// this frame, rather than holding the frame on show. A clip already started plays to the
	/// end of the stun; one not started starts only if <see cref="StunClipMinSeconds"/> of the
	/// stun is left. A fighter without the clip holds its frame for every stun, as before, and
	/// so does one whose form has no stun pose (<see cref="CanPlayStunClip"/>).</summary>
	private bool StunPose()
	{
		if (Anim == null || !CanPlayStunClip || !Anim.HasAnimation(StunClip)) return false;
		if (LastAnim == StunClip) return true;
		if (_stunTimer < StunClipMinSeconds) return false;
		PlayAnim(StunClip, restart: true);
		return true;
	}

	/// <summary>Subclass hook: absorb incoming damage (e.g. a shield pool) after the
	/// defense multiplier, before HP loss. Returns the damage that remains.
	/// Base implementation absorbs from TempHP first; subclasses that override this
	/// should call base.AbsorbDamage() to preserve that ordering.</summary>
	protected virtual float AbsorbDamage(float damage)
	{
		if (TempHP > 0f)
		{
			float absorbed = Mathf.Min(TempHP, damage);
			TempHP -= absorbed;
			damage -= absorbed;
			NotifyHpChanged();
		}
		return damage;
	}

	/// <summary>Fire HpChanged with the current values of all four HP-related
	/// properties. Call this instead of invoking the event directly.</summary>
	protected void NotifyHpChanged() => HpChanged?.Invoke(CurrentHP, MaxHP, Shield, TempHP);

	/// <summary>Grant temporary HP (green bar). Absorbed before normal HP and shield
	/// when taking damage. Does not persist across death.</summary>
	public void GainTempHP(float amount)
	{
		if (_dead || amount <= 0f) return;
		TempHP += amount;
		NotifyHpChanged();
	}

	/// <summary>Last animation name requested via <see cref="PlayAnim"/>. Godot clears
	/// <c>AnimationPlayer.CurrentAnimation</c> back to "" once a non-looping clip
	/// finishes, so the automata needs its own memory of what it last asked for
	/// (e.g. to hold jump/dead's final frame without replaying, or to know a
	/// one-shot is still "in flight").</summary>
	protected string LastAnim { get; private set; } = "";

	/// <summary>Request an animation by library name. No-ops on scenes without an
	/// AnimationPlayer/library (keeps characters without authored animations valid).
	/// <paramref name="restart"/> forces a replay even if it's already the current
	/// clip (Play() alone won't restart a same-name animation); otherwise it only
	/// switches when the requested clip differs from what's already playing.</summary>
	protected void PlayAnim(string name, bool restart = false)
	{
		if (Anim == null || !Anim.HasAnimation(name)) return;
		if (restart)
		{
			Anim.Stop();
			Anim.Play(name);
		}
		else if (Anim.CurrentAnimation != name)
		{
			Anim.Play(name);
		}
		LastAnim = name;
	}

	// ── Shared combat helpers ─────────────────────────────────────────────

	/// <summary>
	/// Damage every enemy inside a cone in front of the character.
	/// Returns the number of enemies hit. Damage timing here stands in for the
	/// Unity animation-event trigger; when animations land, call this from the
	/// AnimationPlayer "call method" track instead.
	/// </summary>
	/// <para>Feedback: every hit carries <c>From(this, cueAction, cueVariant)</c>, and the
	/// swing holds its attacker ONCE — for the heaviest hit it landed, never per victim
	/// (<c>Docs/Feedback.gdd</c> §4).</para>
	protected int MeleeCone(float range, float halfAngleDeg, float damage,
							float knockbackSpeed, bool applyBurn, float burnDuration,
							float stun = -1f, string cueAction = null, int cueVariant = 0,
							HitWeight weight = HitWeight.Auto)
	{
		int hits = 0;
		Vector2 origin = GlobalPosition;
		Vector2 aim = new Vector2(Facing, 0f);
		float halfRad = Mathf.DegToRad(halfAngleDeg);
		float scaledDamage = damage * DamageDealtMultiplier;
		HitInfo blow = new HitInfo(scaledDamage, Vector2.Zero, stun).From(this, cueAction, cueVariant, weight);
		var swing = new SwingStop();

		foreach (ICombatTarget e in CombatTargets.HostileTo(GetTree(), Side))
		{
			// Treat the foe as a circle of radius HitRadius and test whether the
			// cone overlaps it at all — so a glancing clip still counts, not just
			// a hit dead-on the foe's center.
			Vector2 to = e.GlobalPosition - origin;
			float dist = to.Length();
			float r = e.HitRadius;
			if (dist - r > range) continue;                       // nearest point out of reach
			if (dist > 0.01f)
			{
				// Widen the cone by the angle the foe's radius subtends at this distance.
				float angTol = dist > r ? Mathf.Asin(Mathf.Clamp(r / dist, 0f, 1f)) : Mathf.Pi;
				if (to.Normalized().Dot(aim) < Mathf.Cos(halfRad + angTol)) continue;
			}

			blow.Knockback = new Vector2(Facing, -0.35f).Normalized() * knockbackSpeed;
			float dealt = e.TakeHit(blow, origin);   // origin feeds crab Soft Shell
			swing.Landed(e, dealt, weight);
			if (applyBurn) e.SetBurning(burnDuration);
			if (dealt > 0f)
			{
				MeleeDamageDealt?.Invoke(e, dealt);
				ReportDamageDealt(dealt);
			}
			hits++;
		}
		ApplyHitStop(swing.AttackerStop());
		return hits;
	}

	/// <summary>
	/// What one swing of a body's own attack landed, for the attacker's share of hit-stop:
	/// feed it every victim the swing hit, then hold the attacker once for
	/// <see cref="AttackerStop"/>. A kit with its own melee shape (a box, a dash) uses this
	/// exactly as <see cref="MeleeCone"/> does. Projectiles, fields and ticks do not: a
	/// ranged hit never holds its owner.
	/// </summary>
	protected struct SwingStop
	{
		private HitWeight _weight;
		private float _score;
		private bool _killed;

		/// <summary>Note a victim this swing hit and the damage <c>TakeHit</c> returned.</summary>
		public void Landed(ICombatTarget victim, float dealt, HitWeight named = HitWeight.Auto)
		{
			if (victim == null || dealt <= 0f) return;   // a hit with no damage holds nobody
			float score = FeedbackTable.ImpactScore(dealt, victim.Side == CombatSide.Player, victim.MaxHP);
			HitWeight weight = FeedbackTable.Resolve(named, score);
			if (weight > _weight || (weight == _weight && score > _score))
			{
				_weight = weight;
				_score = score;
			}
			if (victim.CurrentHp <= 0f) _killed = true;
		}

		/// <summary>Seconds to hold the attacker for this swing (0 if it landed nothing).</summary>
		public readonly float AttackerStop() => _weight == HitWeight.Auto
			? 0f
			: FeedbackTable.AttackerStop(_weight, _score, _killed, FeedbackSettings.HitStop);
	}

	/// <summary>Report a melee blow a kit lands with its own hit shape (not <see cref="MeleeCone"/>,
	/// which reports its own): held melee reactions (The Forgotten Kashaya) hear it, and so does
	/// everything that listens to damage dealt (audit v0.11.1 #14).</summary>
	protected void ReportMeleeDamageDealt(ICombatTarget target, float dealt)
	{
		if (dealt <= 0f) return;
		MeleeDamageDealt?.Invoke(target, dealt);
		ReportDamageDealt(dealt);
	}

	/// <summary>Report a non-melee hit dealt by this protagonist. Projectile and persistent-skill
	/// owners call this with the actual post-mitigation result returned by <see cref="BaseFoe.TakeHit"/>.</summary>
	public void ReportDamageDealt(float dealt)
	{
		if (dealt <= 0f) return;
		MarkCombatActivity();
		DamageDealt?.Invoke(dealt);
	}

	/// <summary>Reset the common out-of-combat clock after a valid damage exchange.</summary>
	protected void MarkCombatActivity() => CombatInactivitySeconds = 0f;

	protected void ApplyMovePenalty(float mult, float duration)
	{
		_speedPenaltyMult = mult;
		_speedPenaltyTimer = duration;
	}

	/// <summary>Set the character on fire. For BurnImmune characters this is a
	/// pure passive trigger (no damage); for others it deals DoT.</summary>
	public void SetBurning(float duration)
	{
		if (Invincible) return;
		IsBurning = true;
		_burnTimer = Mathf.Max(_burnTimer, duration);
		Sprite.SelfModulate = new Color(1f, 0.55f, 0.35f);
	}

	/// <summary>Convenience for a hit with default (damage-linked) gain-no window.</summary>
	public void TakeDamage(float amount, Vector2 knockback) => TakeHit(new HitInfo(amount, knockback));

	/// <summary>Apply a fully-authored hit: damage, delta-v knockback, and a gain-no
	/// (hitstun) window during which control is off and the pose holds its frame or plays
	/// the stun clip (<see cref="StunClip"/>).</summary>
	public void TakeHit(HitInfo hit) => TakeHit(hit, GlobalPosition);

	/// <summary>
	/// The one intake for a discrete hit from the other side (<see cref="ICombatTarget"/>,
	/// T10 §4). Returns the damage the hit dealt after defense — what a shield then soaked
	/// still counts as dealt, exactly as it reads on the attacker's side.
	///
	/// A Player-side body is protected by its post-hit i-frames (0.8 s after a hit that
	/// shoved it). A Foe-side body has none — parity with <see cref="BaseFoe"/>: the player
	/// must never be gated to one hit per window — and credits the player's ult charge for
	/// the damage, as every foe does.
	/// </summary>
	public float TakeHit(HitInfo hit, Vector2 sourcePos)
	{
		bool playerSide = Side == CombatSide.Player;
		if (_dead || Invincible || (playerSide && _invulnTimer > 0f)) return 0f;
		// A rule may take the hit whole before it lands (Devour swallows a projectile at his
		// front). A swallowed hit deals nothing, shoves nothing and raises no hit cue.
		foreach (Func<HitInfo, Vector2, bool> swallows in _hitFilters.Values)
			if (swallows(hit, sourcePos)) return 0f;
		if (hit.Damage > 0f) MarkCombatActivity();

		float dealt = hit.Damage * DefenseMultiplier;
		float toHp = AbsorbDamage(dealt);
		if (toHp > 0f) DirectDamageTaken?.Invoke(toHp);
		if (playerSide) DebugManager.Instance?.LogPlayerDmgReceived(hit.Damage, toHp, "foe");
		else DebugManager.Instance?.LogPlayerDmgDealt(dealt, GetType().Name);
		CurrentHP = HpAfterLoss(toHp);
		NotifyHpChanged();
		float shown = playerSide ? toHp : dealt;
		PopNumber(shown, heal: false);
		GainUltCharge(toHp * UltChargeReceivedRate);

		Vector2 knockback = Trapped ? Vector2.Zero : hit.Knockback * ScaleOf(_knockbackTakenScales);
		AddImpulse(knockback);
		float stun = hit.ResolveStun() * ScaleOf(_stunTakenScales);
		if (stun > 0f && !ShrugsOff(CrowdControl.Stun, stun)) _stunTimer = Mathf.Max(_stunTimer, stun);

		if (playerSide)
		{
			if (hit.Knockback != Vector2.Zero) _invulnTimer = 0.8f;
			// The fighter who landed it fills their own ring for the damage dealt, at their own
			// rate (a boss's +5 a point, Realms.gdd §13). A foe with no ring (a crab) is not one.
			if (hit.Attacker is CharacterController striker && striker != this && GodotObject.IsInstanceValid(striker))
				striker.GainUltCharge(dealt * striker.UltChargeDealtRate);
		}
		else
		{
			// Single-player prototype: damage a Foe-side body takes came from the player.
			CharacterController player = LocalPlayer;
			player?.GainUltCharge(dealt * player.UltChargeDealtRate);
		}

		// Feedback (T10 §4 stage 6): resolve how heavy the hit was, hold this body for it,
		// and raise ONE cue. Shake, flash and everything else seen or heard is a listener's
		// business; nothing below reads anything back. A body that dies is not held — it has
		// its own exit.
		bool killed = CurrentHP <= 0f;
		float score = FeedbackTable.ImpactScore(dealt, playerSide, MaxHP);
		HitWeight weight = FeedbackTable.Resolve(hit.Weight, score);
		float held = killed ? 0f
			: ApplyHitStop(FeedbackTable.VictimStop(weight, score, playerSide, FeedbackSettings.HitStop));
		CueBus.EmitHit(new HitCue(this, hit, weight, shown, knockback, sourcePos, killed, held));

		if (killed) Die();
		return dealt;
	}

	private static float ScaleOf(Dictionary<string, float> sources)
	{
		float scale = 1f;
		foreach (float value in sources.Values) scale *= value;
		return scale;
	}

	/// <summary>The HP no hit, hazard tick or damage over time can take this body below: the
	/// highest floor any source has set, 0 with none (Māra's lock, Docs/Mara.gdd §7.2). Damage
	/// past it is lost, and an execute does nothing while one holds.</summary>
	public float HpFloor
	{
		get
		{
			float floor = 0f;
			foreach (float value in _hpFloors.Values) floor = Mathf.Max(floor, value);
			return floor;
		}
	}

	/// <summary>Set (hp &gt; 0) or clear a named HP floor. Setting one above the body's HP heals
	/// nothing: it only stops further loss.</summary>
	public void SetHpFloor(string source, float hp)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (hp > 0f) _hpFloors[source] = hp;
		else _hpFloors.Remove(source);
	}

	public void ClearHpFloor(string source) => _hpFloors.Remove(source);

	/// <summary>Set or clear (null) a named rule that sees every discrete hit before it lands
	/// (<see cref="TakeHit(HitInfo, Vector2)"/>, not hazards or ticks) and returns true to
	/// swallow it whole. A rule must not set or clear rules itself.</summary>
	public void SetHitFilter(string source, Func<HitInfo, Vector2, bool> swallows)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (swallows != null) _hitFilters[source] = swallows;
		else _hitFilters.Remove(source);
	}

	public void ClearHitFilter(string source) => _hitFilters.Remove(source);

	/// <summary>Where HP stands after losing <paramref name="loss"/>: never below 0 nor below a
	/// floor — and a floor above the body's HP never raises it.</summary>
	private float HpAfterLoss(float loss)
	{
		float floor = Mathf.Min(HpFloor, CurrentHP);
		return Mathf.Max(floor, CurrentHP - loss);
	}

	/// <summary>Set or clear (scale 1) a named share of incoming knockback this body
	/// takes. Sources multiply. A boss's poise is one source; an item can be another.</summary>
	public void SetKnockbackTakenScale(string source, float scale) => SetScale(_knockbackTakenScales, source, scale);
	/// <summary>The share of a blow's knockback this body takes (its poise), for a shove that is
	/// not a hit (PumpKing's Tab landing).</summary>
	public float KnockbackTakenScale => ScaleOf(_knockbackTakenScales);

	/// <summary>Set or clear (scale 1) a named share of incoming gain-no (hitstun).</summary>
	public void SetStunTakenScale(string source, float scale) => SetScale(_stunTakenScales, source, scale);

	private static void SetScale(Dictionary<string, float> sources, string source, float scale)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (Mathf.IsEqualApprox(scale, 1f)) sources.Remove(source);
		else sources[source] = Mathf.Max(0f, scale);
	}

	/// <summary>Environmental hazard tick: damage + knockback that bypasses the
	/// combat i-frame gate. Hazards reapply every ~0.25s — far faster than the
	/// post-hit invuln window — so standing in one should keep hurting you.</summary>
	public void ApplyHazard(float damage, Vector2 knockback)
	{
		if (_dead || Invincible) return;

		// Respawn invincibility also blocks hazard damage
		if (_invulnTimer > 0f) return;

		if (damage > 0f)
		{
			MarkCombatActivity();
			float dealt = damage * DefenseMultiplier;
			dealt = AbsorbDamage(dealt);
			DebugManager.Instance?.LogHazardDmg(dealt, Side == CombatSide.Player ? "player" : GetType().Name);
			CurrentHP = HpAfterLoss(dealt);
			NotifyHpChanged();
			PopNumber(dealt, heal: false);
			GainUltCharge(dealt * UltChargeReceivedRate);
			_hurtTicks.Add(this, HurtSource.Hazard, damage * DefenseMultiplier);   // a tick stops nobody
		}
		if (knockback != Vector2.Zero) AddImpulse(knockback);
		if (CurrentHP <= 0f) Die();
	}

	/// <summary>Add integer "points" to the stackable OnFire hazard debuff (decays
	/// itself as damage over time; see <see cref="DecayingDebuff"/>).</summary>
	public void AddFireStack(float amount)
	{
		if (Invincible) return;
		_fire.AddStack(amount, StatusDurationExtension(_fireDurationExtensions));
		DebugManager.Instance?.LogStatus("OnFire", amount);
	}

	/// <summary>Add integer "points" to the stackable Frozen hazard debuff.</summary>
	public void AddFrozenStack(float amount)
	{
		if (Invincible) return;
		_frozenDebuff.AddStack(amount, StatusDurationExtension(_frozenDurationExtensions));
		DebugManager.Instance?.LogStatus("Frozen", amount);
	}

	/// <summary>Add integer "points" to the stackable Toxic hazard debuff (the acid's): the stack
	/// stops at its cap (<see cref="ToxicStatus.MaxStack"/>), decays itself as damage like the other
	/// two, and while it lasts this body deals less damage.</summary>
	public void AddToxicStack(float amount)
	{
		if (Invincible) return;
		_toxic.AddStack(amount);
		DebugManager.Instance?.LogStatus(ToxicStatus.Source, amount);
	}

	/// <summary>Set/clear a named, aggregatable defense contribution (e.g. a skill's
	/// temporary damage mitigation). Defense is the only damage-taken lever — there's
	/// no separate flat "damage reduction" multiplier alongside it.</summary>
	public void SetDefenseSource(string source, float defense) => _defenseBonuses[source] = defense;
	public void ClearDefenseSource(string source) => _defenseBonuses.Remove(source);

	/// <summary>Set/clear a named, aggregatable damage-dealt bonus (+0.5 = half again as
	/// much; bonuses add, so 0.2 and 0.3 give 1.5×). OnFire and run ATK are sources already;
	/// a boss's level scaling is another.</summary>
	public void SetDamageDealtBonus(string source, float bonus)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (Mathf.IsZeroApprox(bonus)) _dealtDmgBonuses.Remove(source);
		else _dealtDmgBonuses[source] = bonus;
	}

	public void ClearDamageDealtBonus(string source) => _dealtDmgBonuses.Remove(source);

	/// <summary>Give this body a new maximum and fill it — a boss sized by its table row
	/// and the day's foe level. (A run's protagonist is sized by <see cref="HydrateRun"/>.)</summary>
	public void SetFullHealth(float maxHp)
	{
		MaxHP = Mathf.Max(1f, maxHp);
		CurrentHP = MaxHP;
		NotifyHpChanged();
	}

	// ── ICombatTarget (what the other side's attacks see) ─────────────────────
	float ICombatTarget.MaxHP => MaxHP;
	float ICombatTarget.CurrentHp => CurrentHP;
	public ulong TargetId => GetInstanceId();

	/// <summary>An authored execute (Cleopastar's Blackhole under 10% HP). Only a Foe-side
	/// body can be executed: nothing on the Foe side executes the player in this slice. Not
	/// while an HP floor holds: the floor is a rule of the fight, not a share of HP.</summary>
	public void Execute()
	{
		if (_dead || Invincible || Side == CombatSide.Player || HpFloor > 0f) return;
		Die();
	}

	/// <summary>Set or clear a held item's extension for future OnFire applications. Extensions
	/// are source-keyed and additive, following the modifier-stack rule.</summary>
	public void SetFireDurationExtension(string source, float seconds)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (seconds > 0f) _fireDurationExtensions[source] = seconds;
		else _fireDurationExtensions.Remove(source);
	}

	public void ClearFireDurationExtension(string source) => _fireDurationExtensions.Remove(source);

	/// <summary>Set or clear a held item's extension for future Frozen applications.</summary>
	public void SetFrozenDurationExtension(string source, float seconds)
	{
		if (string.IsNullOrWhiteSpace(source)) return;
		if (seconds > 0f) _frozenDurationExtensions[source] = seconds;
		else _frozenDurationExtensions.Remove(source);
	}

	public void ClearFrozenDurationExtension(string source) => _frozenDurationExtensions.Remove(source);

	private static float StatusDurationExtension(Dictionary<string, float> sources)
	{
		float total = 0f;
		foreach (float seconds in sources.Values) total += seconds;
		return total;
	}

	/// <summary>Apply the canonical Trapped root. Unlike stun, this still permits skills.
	/// New external impulses are rejected while trapped; gravity remains active.</summary>
	public void ApplyTrapped(float duration)
	{
		if (_dead || Invincible || duration <= 0f || ShrugsOff(CrowdControl.Trap, duration)) return;
		_trappedTimer = Mathf.Max(_trappedTimer, duration);
		_externalVel.X = 0f;
	}

	/// <summary>Add a delta-v impulse to the external-velocity channel (knockback/wind/…).</summary>
	public void AddImpulse(Vector2 impulse)
	{
		if (Trapped) return;
		_externalVel += impulse;
	}

	private void ApplyDotDamage(float amount, HurtSource source)
	{
		if (_dead || Invincible) return;
		if (amount > 0f) MarkCombatActivity();
		float dealt = amount * DefenseMultiplier;
		_hurtTicks.Add(this, source, dealt);
		dealt = AbsorbDamage(dealt);
		DebugManager.Instance?.LogDotDmg(dealt, DotLabel(source));
		CurrentHP = HpAfterLoss(dealt);
		NotifyHpChanged();
		GainUltCharge(dealt * UltChargeReceivedRate);
		if (CurrentHP <= 0f) Die();
	}

	/// <summary>The debug log's word for a tick of damage over time: the status that dealt it
	/// (two can run at once, so it is read from the tick, not from what the body is under).</summary>
	private static string DotLabel(HurtSource source) => source switch
	{
		HurtSource.Burn => "Burn",
		HurtSource.OnFire => "OnFire",
		HurtSource.Frozen => "Frozen",
		HurtSource.Toxic => ToxicStatus.Source,
		_ => "Hazard",
	};

	/// <summary>Add ult charge (clamped to MaxUltCharge) and notify the HUD. Enemy
	/// credits the rate for damage dealt via <see cref="LocalPlayer"/>; this
	/// character credits the rate for damage it receives itself (see TakeHit/
	/// ApplyHazard/ApplyDotDamage above).</summary>
	/// <summary>Take ult charge away (clamped at 0) — a toll, like the Ferryman's obols
	/// (Docs/Zone6.gdd §4.1) — and tell the HUD.</summary>
	public void DrainUltCharge(float amount)
	{
		if (amount <= 0f || UltCharge <= 0f) return;
		UltCharge = Mathf.Max(0f, UltCharge - amount);
		UltChargeChanged?.Invoke(UltCharge, MaxUltCharge);
	}

	public void GainUltCharge(float amount)
	{
		if (_dead || amount <= 0f) return;
		bool wasReady = UltCharge >= MaxUltCharge;
		UltCharge = Mathf.Min(MaxUltCharge, UltCharge + amount);
		UltChargeChanged?.Invoke(UltCharge, MaxUltCharge);
		if (!wasReady && UltCharge >= MaxUltCharge) CueBus.Emit(this, "ult.ready");
	}

	/// <summary>Restore HP (green damage number). No source uses it yet, but the
	/// system is wired for pickups/regen.</summary>
	public void Heal(float amount)
	{
		if (_dead || amount <= 0f) return;
		DebugManager.Instance?.LogHeal(amount, "combat");
		CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
		NotifyHpChanged();
		PopNumber(amount, heal: true);
		CueBus.Emit(this, "heal", magnitude: amount);
	}

	private void PopNumber(float amount, bool heal) =>
		DamageNumberManager.Instance?.Pop(
			GlobalPosition + new Vector2(0f, -Units.PlayerHeightPx * 0.5f), amount, heal);

	/// <summary>NOTE(feedback): the pre-cue way a kit shook the camera itself. The base no
	/// longer uses it — hits shake through <see cref="CueBus"/> and the feel director — and
	/// each remaining call (Pixolotl, Sifu Pangda) goes when that kit is given its cues
	/// (<c>Docs/Instructions/20-ENGINEERING.md</c> §4, "give an attack its feedback").</summary>
	protected void ShakeCamera(float amount) => CameraShake?.AddTrauma(amount);

	private void Die()
	{
		_dead = true;
		LivesRemaining = Mathf.Max(0, LivesRemaining - 1);
		Sprite.Modulate = new Color(0.4f, 0.4f, 0.4f);
		Velocity = _intentVel = _externalVel = Vector2.Zero;
		// _Process stops at a dead body, so a stun clip would loop on: hold its frame, as a body
		// killed in a held stun is held. A kit with a death clip starts it from Died, after this.
		if (Anim != null && LastAnim == StunClip) Anim.SpeedScale = 0f;
		_stunTimer = 0f;
		_trappedTimer = 0f;
		IsBurning = false;
		_fire.Clear();
		_frozenDebuff.Clear();
		_toxic.Clear();
		_dealtDmgBonuses.Clear();
		_defenseBonuses.Clear();
		_fireDurationExtensions.Clear();
		_frozenDurationExtensions.Clear();
		_continuousExternalVelocity.Clear();
		_hpFloors.Clear();
		_hitFilters.Clear();
		TempHP = 0f;
		_hitStop.Clear();
		_hurtTicks.Clear();
		_jumpBuffered = false;
		// The flash of the blow that killed is left to run out: it is the last thing the
		// body shows before its exit.
		_statusLoops = StatusLoops.Sync(this, _statusLoops, FeedbackState.None);
		CueBus.Emit(this, "death");
		Died?.Invoke();
		if (Side == CombatSide.Foe) OnDefeated();
	}

	/// <summary>Foe side only — the body's own exit once its HP is gone. There are no
	/// lives and no respawn on this side: it fades and frees itself. Whoever staged the
	/// fight listens to <see cref="Died"/>; nobody else has to clean the body up.</summary>
	protected virtual void OnDefeated()
	{
		// Nothing more can hit it. Deferred: the killing blow usually arrives inside a physics
		// callback (a projectile's body_entered), where collision state must not change.
		SetDeferred(CollisionObject2D.PropertyName.CollisionLayer, 0u);
		Tween fade = CreateTween();
		fade.TweenProperty(this, "modulate:a", 0f, DefeatFadeSeconds);
		fade.TweenCallback(Callable.From(QueueFree));
	}

	protected const float DefeatFadeSeconds = 1.2f;

	/// <summary>True once this fighter's HP is gone (until a Player-side respawn).</summary>
	public bool IsDefeated => _dead;

	/// <summary>
	/// Re-anchor the respawn point after an external spawner/swapper has placed this body.
	/// _Ready latches _spawnPoint, but _Ready runs synchronously inside AddChild — BEFORE the
	/// caller sets GlobalPosition — so anything that instances a character at runtime (debug
	/// protagonist swap) must call this after positioning, or Respawn() teleports to the
	/// character scene's own origin. Same bug class as the seagull patrol anchor (KNOWLEDGE.md).
	/// </summary>
	public void SetSpawnPoint(Vector2 point) => _spawnPoint = point;

	/// <summary>Brought back by GameManager after a death (if lives remain).</summary>
	public void Respawn()
	{
		_dead = false;
		_invincibleSources.Clear();
		CurrentHP = MaxHP;
		GlobalPosition = _spawnPoint;
		Velocity = _intentVel = _externalVel = Vector2.Zero;
		_stunTimer = 0f;
		_trappedTimer = 0f;
		_invulnTimer = 2f;
		_fire.Clear();
		_frozenDebuff.Clear();
		_toxic.Clear();
		_dealtDmgBonuses.Clear();
		_defenseBonuses.Clear();
		_fireDurationExtensions.Clear();
		_frozenDurationExtensions.Clear();
		_continuousExternalVelocity.Clear();
		Ammo?.ResetForRespawn();
		TempHP = 0f;
		Sprite.Modulate = Colors.White;
		Sprite.SelfModulate = _baseTint;
		Sprite.Visible = true;
		_hitStop.Clear();
		_flash.Clear();
		_wasOnFloor = false;
		NotifyHpChanged();
		CueBus.Emit(this, "respawn");
	}

	// ── Feedback: identity, hit-stop, flash (Docs/Feedback.gdd §2, §4, §5) ───────────

	/// <summary>The content id this body's cues are raised under — snake_case, the key a
	/// director's table uses for its look and sound. Defaults to the class name; a kit states
	/// its own (a BOSS variant inherits its protagonist's: same kit, same style).</summary>
	public virtual string FeedbackId => _feedbackId ??= FeedbackIds.FromTypeName(GetType().Name);

	/// <summary>What this body's cues fall back to: a protagonist on the player's side is a
	/// <c>fighter</c>, the same class on the Foe side a <c>boss</c>.</summary>
	public virtual string FeedbackClass => Side == CombatSide.Player ? CueOwners.Fighter : CueOwners.Boss;

	public Vector2 FeedbackCenter => GlobalPosition;
	public float FeedbackRadius => HitRadius;
	/// <summary>Where this body's feet are, in world space (dust, landings).</summary>
	public Vector2 Feet => GlobalPosition + _feetOffset * BodyScale;

	/// <summary>True while hit-stop holds this body: it does not move and its animation
	/// keeps its frame; every clock and every button still runs.</summary>
	public bool InHitStop => _hitStop.Active;

	/// <summary>What the body is under right now — computed on request, never cached.</summary>
	public FeedbackState FeedbackState
	{
		get
		{
			if (_dead) return FeedbackState.Dead;
			FeedbackState state = StatusState();
			if (Shield > 0f || TempHP > 0f) state |= FeedbackState.Shielded;
			if (CurrentHP <= MaxHP * FeedbackTable.LowHpRatio) state |= FeedbackState.LowHp;
			if (!IsOnFloor()) state |= FeedbackState.Airborne;
			if (_softVolumes.InMedium) state |= FeedbackState.Submerged;
			if (Invincible || _invulnTimer > 0f) state |= FeedbackState.Invulnerable;
			return state;
		}
	}

	/// <summary>The statuses that run as loops on the cue bus (<see cref="StatusLoops"/>).</summary>
	private FeedbackState StatusState()
	{
		FeedbackState state = FeedbackState.None;
		if (IsBurning) state |= FeedbackState.Burning;
		if (_fire.Active) state |= FeedbackState.OnFire;
		if (_frozenDebuff.Active) state |= FeedbackState.Frozen;
		if (_toxic.Active) state |= FeedbackState.Toxic;
		if (_trappedTimer > 0f) state |= FeedbackState.Trapped;
		if (_stunTimer > 0f) state |= FeedbackState.Stunned;
		return state;
	}

	/// <summary>
	/// Hold this body still for a moment — hit-stop. GAMEPLAY, not presentation: only the
	/// body itself (its hit intake, its own melee helper) may call it, never a cue listener.
	/// Stops take the max, a body just out of one is not stopped again at once, and a stream
	/// of them is budgeted (<see cref="HitStopClock"/>). Returns the seconds the body is held
	/// from now (0 if it is free).
	/// </summary>
	public float ApplyHitStop(float seconds) => _dead ? 0f : _hitStop.Request(seconds);

	/// <summary>
	/// Counts the hit-stop down by one physics tick of WORLD time and says whether the body
	/// must hold still for it. The base calls it first thing in <c>_PhysicsProcess</c>. A kit
	/// that moves the body WITHOUT going through the base that tick (PumpKing's Soul Form)
	/// calls it itself and returns when it says true; a kit that moves the body AFTER calling
	/// the base (Sifu Pangda's dive and dash) reads <see cref="HitStopHeld"/> instead — never
	/// both, or the stop runs out twice as fast.
	/// </summary>
	protected bool HoldForHitStop(float worldDelta)
	{
		if (!_hitStop.Tick(worldDelta)) return false;
		// Clocks keep running while the body holds: the jump cooldown is one of them.
		if (_jumpCdTimer > 0f) _jumpCdTimer -= GetActDelta(worldDelta);
		// It is not moving, and says so to whoever reads its Velocity; the two channels it
		// resumes from (_intentVel, _externalVel) are untouched.
		Velocity = Vector2.Zero;
		return true;
	}

	/// <summary>Whether this physics tick was held by hit-stop (set by <see cref="HoldForHitStop"/>).</summary>
	protected bool HitStopHeld => _hitStop.Held;

	/// <summary>Show the whole body in one colour for a moment and hand it back as it was.
	/// It writes neither <c>Modulate</c>, <c>SelfModulate</c> nor <c>Visible</c>: those stay
	/// with the status tints, the i-frame blink and the defeat fade.</summary>
	public void FlashTint(Color tint, float seconds) => _flash.Flash(this, tint, seconds);

	/// <summary>The arena swapped this body in for another (Tab): it arrives as
	/// <c>switch.in</c>, not as a fresh <c>spawn</c>.</summary>
	public void NotifySwitchedIn()
	{
		_spawnCueRaised = true;
		CueBus.Emit(this, "switch.in");
		OnSwitchedIn();
	}

	/// <summary>A kit's own arrival on a Tab switch — the "landing effect" each protagonist's
	/// GDD left as a TODO (v0.15). Runs once, right after the <c>switch.in</c> cue: the body is
	/// in the tree, placed where the outgoing one stood and carrying its velocity, but the
	/// arena has not yet hydrated its HP and cooldowns from the run (that follows). Not called
	/// for a fight's first <c>spawn</c>. The base does nothing.</summary>
	protected virtual void OnSwitchedIn() { }

	/// <summary>The arena is about to swap this body out.</summary>
	public void NotifySwitchedOut() => CueBus.Emit(this, "switch.out");

	// ── Debug range drawing ───────────────────────────────────────────────
	public override void _Draw()
	{
		if (ShowDebugRanges) DrawDebug();
	}

	/// <summary>Override to draw skill ranges/telegraphs in local space
	/// (origin = character center). Facing gives left/right.</summary>
	protected virtual void DrawDebug() { }

	/// <summary>Draw a filled-outline cone (two edge lines + an arc) in front of
	/// the character. <paramref name="centerAngleRad"/> is measured from +X.</summary>
	protected void DrawConeLocal(float radius, float centerAngleRad, float halfAngleRad,
								 Color color, float width = 2f)
	{
		float a0 = centerAngleRad - halfAngleRad;
		float a1 = centerAngleRad + halfAngleRad;
		Vector2 p0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius;
		Vector2 p1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius;
		DrawLine(Vector2.Zero, p0, color, width);
		DrawLine(Vector2.Zero, p1, color, width);
		DrawArc(Vector2.Zero, radius, a0, a1, 24, color, width);
	}
}

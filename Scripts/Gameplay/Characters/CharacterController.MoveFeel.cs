using Godot;

/// <summary>
/// How a fighter's movement feels under the hand (<c>Docs/Gameplay.gdd</c> §A.2.4, v0.22): a jump
/// whose height follows the hold, and the tolerance that lets a body past a low lip in the ground
/// or a ceiling corner it only clipped. Both belong to the body, so the player's protagonists and
/// a BOSS in a protagonist's class get them alike; the three numbers are the body's
/// (<c>Shared/Fighter.json</c>, <see cref="Fableland.Data.BodyNumbers"/>).
///
/// JUMP HEIGHT BY HOLD (v0.22.4, the owner's "the short jump feels odd"). A held Jump is the whole
/// jump, unchanged. Letting go while it still rises makes the rest of the rise heavier: from the
/// release to the top, gravity is multiplied by one constant, the one that brings a jump let go at
/// once to exactly the full height's <c>jumpTapHeightShare</c> (0.6). So a tap is one smooth,
/// steeper arc, a later release lands between the tap and the whole jump, and no tick of any rise
/// decelerates harder than that constant (×1.70 at 60 ticks a second) — Super Mario Bros.' rule,
/// with our held gravity kept as it is. At the top plain gravity takes over: the fall is an uncut
/// jump's. The constant is derived from the share, never a number of its own. It is chosen ONCE,
/// on the tick the release is seen, and it lives in the intent channel alone (the jump's own speed
/// says how much of its rise is left), so a knockback on top of a short jump is neither cut nor
/// mistaken for height. WHO gets it is the controls' word, not the body's:
/// <see cref="ICharacterControls.ReleaseCutsJump"/>.
///
/// TOLERANCE. After the plain slide, two snags are forgiven, each by moves a body could have made
/// itself, every one of them swept (so never through a wall, never onto a ledge taller than the
/// tolerance, never down through a one-way platform):
///   • a lip: stopped sideways by something whose top is no more than <c>lipToleranceM</c> above
///     the feet, the body is lifted, carried on over it and set down;
///   • a ceiling corner: a rise stopped by level ceiling that overlaps the body by no more than
///     <c>ceilingCornerToleranceM</c>, sideways, moves the body aside by that overlap and goes on.
/// </summary>
public partial class CharacterController
{
	// ── Jump height by hold ───────────────────────────────────────────────
	private float _jumpRiseSpeed;        // px/s: launch speed of the jump still rising that a release may cut (0: none)
	private float _releaseGravityMult;   // the gravities a let-go rise takes until its top (0: not let go yet)

	/// <summary>True from the tick Jump was let go under a rising jump until that rise ends
	/// (read-only, for checks).</summary>
	public bool JumpCutShort => _releaseGravityMult > 0f;

	/// <summary>A jump has just been launched at <paramref name="launchSpeed"/> px/s upward.</summary>
	private void BeginJumpRise(float launchSpeed)
	{
		_releaseGravityMult = 0f;
		// Who: the controls say whether their releases count (the keyboard's do; a pad's only when
		// its driver opted in — ICharacterControls.ReleaseCutsJump has the reason).
		// What: a jump in the open. Inside a medium a jump is a stroke, and tapping is how a
		// swimmer climbs (Gameplay.gdd §A.2, "a jump inside a volume is a stroke"): never cut.
		_jumpRiseSpeed = Controls.ReleaseCutsJump && !_softVolumes.InMedium ? launchSpeed : 0f;
	}

	/// <summary>Nothing of a jump is left for a release to cut: the rise ended, or something else
	/// took the vertical speed over (swimming, a springboard, a velocity put back).</summary>
	private void EndJumpRise()
	{
		_jumpRiseSpeed = 0f;
		_releaseGravityMult = 0f;
	}

	/// <summary>
	/// One tick of gravity on the vertical intent <paramref name="vy"/> (px/s, up is negative).
	/// Under a rising jump that Jump no longer holds, the tick takes the heavier release gravity
	/// instead, until the top: on the tick the top falls in, the heavier gravity takes what was left
	/// of the rise and plain gravity the rest of the tick, so the fall starts as an uncut jump's does.
	/// </summary>
	private float AfterGravity(float vy, float gravity, float dt)
	{
		float natural = vy + gravity * dt;
		if (_jumpRiseSpeed <= 0f) return natural;
		if (vy >= 0f || gravity <= 0f) { EndJumpRise(); return natural; }
		// Held is a level, not an edge: a release that fell inside a hit-stop, or between two
		// ticks, is seen on the next tick that runs.
		if (_releaseGravityMult <= 0f && !Controls.Held(ControlAction.Jump))
			_releaseGravityMult = ReleaseGravityMult(_jumpRiseSpeed, gravity, dt, Body.JumpTapHeightShare);
		if (_releaseGravityMult <= 1f) return natural;
		float heavy = gravity * _releaseGravityMult;
		if (vy + heavy * dt < 0f) return vy + heavy * dt;
		return gravity * (dt + vy / heavy);
	}

	/// <summary>
	/// The gravities a let-go rise takes until its top: the one constant that brings a jump let go
	/// at once — seen on the tick after its launch, the earliest a release can be — to exactly
	/// <paramref name="tapShare"/> of the whole jump. Heights are counted the way the body moves:
	/// each tick its speed is cut first and it is moved after, and the launch tick moves it at the
	/// whole launch speed v. So a whole jump rises v²/2g + v·dt/2 (8.27 m for the 8 m of the model)
	/// and a jump under k·g from its launch v²/2kg + v·dt/2: k = (v²/2g) / (share·(v²/2g + v·dt/2)
	/// − v·dt/2) — 1.705 for the file's 0.6 at 60 ticks a second (1/share, 1.667, would land the tap
	/// 0.11 m high). A share too small for even the launch tick's rise stops the rise at once.
	/// </summary>
	private static float ReleaseGravityMult(float launchSpeed, float gravity, float dt, float tapShare)
	{
		if (launchSpeed <= 0f || gravity <= 0f || tapShare >= 1f) return 1f;
		float arc = launchSpeed * launchSpeed / (2f * gravity);   // what gravity alone takes of the rise
		float half = launchSpeed * dt * 0.5f;                       // the launch tick's extra half tick
		float tapArc = tapShare * (arc + half) - half;              // what the tap's own arc may rise
		return tapArc > 0f ? Mathf.Max(1f, arc / tapArc) : float.PositiveInfinity;
	}

	// ── Tolerance ─────────────────────────────────────────────────────────
	// Engine margins, not balance: how far over a lip a body must get to stand on it, how slow a
	// push no longer counts as moving into something, and how level a ceiling must be for its
	// corner to be one (along a sloped ceiling a body would be handed sideways tick after tick).
	private static readonly float FootholdPx = Units.Px(1f / 32f);
	private static readonly float SnagSpeedPx = Units.Px(0.25f);
	private const float LevelCeilingNormalY = 0.985f;   // within ten degrees of level

	private readonly KinematicCollision2D _sweepHit = new();
	private bool _steppedOverLip;       // this tick's move was stopped by a lip and lifted over it
	private bool _passedCeilingCorner;  // this tick's rise clipped a ceiling corner and was moved past it

	/// <summary>A wall stopped this body's last move. Ask this, not <c>IsOnWall()</c>: Godot's flag
	/// is the plain slide's, and still says "wall" on the tick a lip was stepped over.</summary>
	public bool BlockedByWall => IsOnWall() && !_steppedOverLip;

	/// <summary>A ceiling stopped this body's last rise (not one whose corner it was moved past).</summary>
	public bool HitCeiling => IsOnCeiling() && !_passedCeilingCorner;

	/// <summary>How many lips this body has been lifted over, and how many ceiling corners it has
	/// been moved past, since it was made (read-only: a check attributes a pass to its rule).</summary>
	public int LipsSteppedOver { get; private set; }
	public int CeilingCornersPassed { get; private set; }

	/// <summary>
	/// The body's move for this tick: Godot's slide of <c>Velocity</c>, then the tolerance. A kit
	/// state that moves the body itself calls this in place of <c>MoveAndSlide()</c> to get the
	/// same forgiveness.
	/// </summary>
	protected void SlideWithTolerance(float delta)
	{
		_steppedOverLip = _passedCeilingCorner = false;
		Vector2 wanted = Velocity;        // what the body set out to do this tick
		Vector2 from = GlobalPosition;
		MoveAndSlide();
		if (IsOnCeiling() && wanted.Y < 0f) _passedCeilingCorner = TryPassCeilingCorner(wanted, from, delta);
		else if (IsOnWall() && Mathf.Abs(wanted.X) > SnagSpeedPx) _steppedOverLip = TryStepOverLip(wanted, from, delta);
	}

	/// <summary>Sweeps this body's shape from <paramref name="at"/> along <paramref name="motion"/>
	/// and leaves <paramref name="at"/> where it gets to. True when something stopped it.</summary>
	private bool Sweep(ref Transform2D at, Vector2 motion)
	{
		if (!TestMove(at, motion, _sweepHit, SafeMargin))
		{
			at.Origin += motion;
			return false;
		}
		at.Origin += _sweepHit.GetTravel();
		return true;
	}

	/// <summary>
	/// A wall stopped the move. If its top is within the lip tolerance of the feet, go over it:
	/// up by the tolerance, on by what was left of this tick's move, down again — three sweeps, the
	/// path of a hop a pixel or two high. A real wall stops the second; a ledge taller than the
	/// tolerance does too; a one-way platform is never crossed downward, because "down" is a sweep.
	/// Grounded or in the air alike: a run into a bump, a dash, a shove along the floor, a jump
	/// that reaches a ledge a few pixels short.
	/// </summary>
	private bool TryStepOverLip(Vector2 wanted, Vector2 from, float delta)
	{
		float tolerance = Units.Px(Body.LipToleranceM);
		if (tolerance <= 0f) return false;
		float dir = Mathf.Sign(wanted.X);
		if (GetWallNormal().X * dir > -0.5f) return false;   // not the wall this move ran into

		// A hair over the tolerance, so a lip of exactly that height passes; less under a low ceiling.
		float hair = SafeMargin * 3f;
		Transform2D at = GlobalTransform;
		float startY = at.Origin.Y;
		Sweep(ref at, new Vector2(0f, -(tolerance + hair)));
		float lift = startY - at.Origin.Y;
		if (lift <= hair) return false;

		// On, at that height: what this tick still owed, and at least a foothold.
		float owed = Mathf.Abs(wanted.X) * delta - Mathf.Abs(GlobalPosition.X - from.X);
		float startX = at.Origin.X;
		Sweep(ref at, new Vector2(dir * Mathf.Max(owed, FootholdPx), 0f));
		if (Mathf.Abs(at.Origin.X - startX) < FootholdPx) return false;   // a wall, or a ledge above the tolerance

		// Down, never below where it started, onto ground a body stands on (or nothing: a spike it cleared).
		if (Sweep(ref at, new Vector2(0f, lift)) && _sweepHit.GetNormal().AngleTo(UpDirection) > FloorMaxAngle + 0.01f)
			return false;

		GlobalPosition = at.Origin;
		Velocity = new Vector2(wanted.X, Velocity.Y);   // the slide zeroed it against the wall
		LipsSteppedOver++;
		return true;
	}

	/// <summary>
	/// A level ceiling stopped the rise. If it overlaps the body by no more than the corner
	/// tolerance on one side, move the body aside by exactly that overlap and let the rise go on.
	/// Each side is asked with sweeps: sideways as far as the tolerance (a wall may be nearer), up
	/// from there (still blocked: the ceiling covers more than the tolerance), and back at that
	/// height to find where the corner's side is. The smaller move wins.
	/// </summary>
	private bool TryPassCeilingCorner(Vector2 wanted, Vector2 from, float delta)
	{
		float tolerance = Units.Px(Body.CeilingCornerToleranceM);
		if (tolerance <= 0f || !HitLevelCeiling()) return false;

		// What this tick's rise still owed, and at least a foothold: the room that must be free.
		float owed = -wanted.Y * delta - (from.Y - GlobalPosition.Y);
		float room = Mathf.Max(owed, FootholdPx);
		float right = CornerNudge(1f, tolerance, room);
		float left = CornerNudge(-1f, tolerance, room);
		if (right < 0f && left < 0f) return false;
		float nudge = left < 0f || (right >= 0f && (right < left || (Mathf.IsEqualApprox(right, left) && wanted.X >= 0f))) ? right : -left;

		// The move itself, asked once more as it will be made: aside by that much, then up.
		Transform2D moved = GlobalTransform;
		moved.Origin += new Vector2(nudge, 0f);
		if (Sweep(ref moved, new Vector2(0f, -room))) return false;

		GlobalPosition += new Vector2(nudge, 0f);
		if (owed > 0f) MoveAndCollide(new Vector2(0f, -owed));   // the rest of this tick's rise
		Velocity = new Vector2(Velocity.X, wanted.Y);            // the slide zeroed it against the ceiling
		CeilingCornersPassed++;
		return true;
	}

	/// <summary>How far to the <paramref name="dir"/> side (px, 0 or more) this body must move to
	/// rise <paramref name="room"/> px past the ceiling it is under; below 0 when no move within
	/// <paramref name="tolerance"/> does it.</summary>
	private float CornerNudge(float dir, float tolerance, float room)
	{
		float hair = SafeMargin * 3f;
		Vector2 here = GlobalPosition;
		Transform2D at = GlobalTransform;
		Sweep(ref at, new Vector2(dir * (tolerance + hair), 0f));
		float reach = Mathf.Abs(at.Origin.X - here.X);
		if (reach <= hair) return -1f;                              // a wall on that side
		Transform2D up = at;
		if (Sweep(ref up, new Vector2(0f, -room))) return -1f;      // the ceiling covers more than the tolerance
		// Just above the ceiling's underside, back toward where the body was: it stops at the corner's side.
		Transform2D back = at;
		back.Origin += new Vector2(0f, -FootholdPx);
		Sweep(ref back, new Vector2(-dir * reach, 0f));
		return Mathf.Min(Mathf.Abs(back.Origin.X - here.X) + hair, reach);
	}

	private bool HitLevelCeiling()
	{
		for (int i = 0; i < GetSlideCollisionCount(); i++)
			if (GetSlideCollision(i).GetNormal().Y > LevelCeilingNormalY) return true;
		return false;
	}
}

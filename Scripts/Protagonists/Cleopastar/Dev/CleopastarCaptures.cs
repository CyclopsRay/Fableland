namespace Fableland.Protagonists.Dev;

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Fableland.Missions;
using Fableland.Run;
using Fableland.Realms;

/// <summary>
/// The windowed half of <see cref="CleopastarCheck"/> (<c>-- --shots=/abs/dir</c>): the real Arena on
/// a Palace of LOOING map, Cleopastar driven by a pad, each v0.15 piece photographed — her landing,
/// the Eye of Ra absorbing and growing and flaring, the Duat Gate drifting, a rider's starlight and
/// white hole, the inside view with its windows, the laser's warning and hit from inside and outside,
/// her own way out with five stars.
/// </summary>
public static class CleopastarCaptures
{
    private const string MapPath = "res://Maps/loongs_nest_low_ground.json";

    private static Node2D _check;
    private static string _dir;
    private static List<string> _problems;
    private static readonly List<CrabFoe> Held = new();
    private static VirtualPad _pad;

    private static float M(float metres) => Units.Px(metres);

    public static async Task Run(Node2D check, string shots, List<string> problems)
    {
        _check = check;
        _dir = shots;
        _problems = problems;
        Directory.CreateDirectory(shots);
        SceneTree tree = check.GetTree();
        tree.PhysicsFrame += HoldCrabs;
        tree.ProcessFrame += StepPad;
        try { await Stage(); }
        catch (System.Exception e) { problems.Add("captures threw: " + e); GD.PrintErr(e.ToString()); }
        finally
        {
            tree.PhysicsFrame -= HoldCrabs;
            tree.ProcessFrame -= StepPad;
        }
        GD.Print(problems.Count == 0 ? $"CleopastarCaptures: OK — pictures in {shots}" : $"CleopastarCaptures: {problems.Count} problem(s)");
    }

    private static void HoldCrabs()
    {
        foreach (CrabFoe crab in Held) if (GodotObject.IsInstanceValid(crab) && !crab.IsQueuedForDeletion()) crab.ApplyTrapped(1f);
        _pad?.StepPhysics();
    }

    private static void StepPad() => _pad?.StepProcess();

    private static async Task Wait(float seconds) =>
        await _check.ToSignal(_check.GetTree().CreateTimer(seconds, processAlways: true, processInPhysics: false, ignoreTimeScale: false), SceneTreeTimer.SignalName.Timeout);

    private static async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await _check.ToSignal(_check.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static async Task Shot(string name)
    {
        await _check.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Image image = _check.GetViewport().GetTexture().GetImage();
        string path = Path.Combine(_dir, name + ".png");
        image.SavePng(path);
        GD.Print("  shot     " + path);
    }

    private static CrabFoe Crab(Node parent, Vector2 at, ulong seed)
    {
        var crab = ResourceLoader.Load<PackedScene>("res://Scenes/Foes/CrabFoe.tscn").Instantiate<CrabFoe>();
        crab.Rng = new RandomNumberGenerator { Seed = seed };
        parent.AddChild(crab);
        crab.GlobalPosition = at;
        crab.Init(1);
        crab.OverrideMaxHp(5000f);
        Held.Add(crab);
        return crab;
    }

    /// <summary>A camera of the check's own, on the battlefield, for a look from outside while she
    /// is inside her Duat.</summary>
    private static Camera2D Outside(Vector2 at)
    {
        var eye = new Camera2D { Name = "OutsideEye", Zoom = Units.ViewZoomVector, Enabled = true };
        _check.AddChild(eye);
        eye.GlobalPosition = at;
        eye.MakeCurrent();
        return eye;
    }

    private static async Task Stage()
    {
        var arena = ResourceLoader.Load<PackedScene>("res://Scenes/Arena.tscn").Instantiate<GameManager>();
        arena.DebugMission = MissionType.Collection;
        arena.DebugNodeLevel = 1;
        arena.DebugCombatMapPath = ProjectSettings.GlobalizePath(MapPath);
        arena.PreCombatCountdownSeconds = 900f;          // nothing spawns while we compose
        // Her, in the placeholder's place, under her own id (the realm preload reads it).
        Node placeholder = arena.GetNodeOrNull("Pixolotl");
        var cleo = ResourceLoader.Load<PackedScene>("res://Scenes/Cleopastar.tscn").Instantiate<Cleopastar>();
        cleo.Name = "Cleopastar";
        if (placeholder != null)
        {
            int index = placeholder.GetIndex();
            arena.RemoveChild(placeholder);
            placeholder.Free();
            arena.AddChild(cleo);
            arena.MoveChild(cleo, index);
        }
        else arena.AddChild(cleo);
        _check.AddChild(arena);
        if (_check.GetNodeOrNull("/root/DebugManager") is Node debug)
        {
            if (debug is CanvasLayer layer) layer.Visible = false;
            else if (debug is CanvasItem item) item.Visible = false;
        }
        await Frames(10);
        cleo = CharacterController.LocalPlayer as Cleopastar ?? cleo;
        cleo.ShowDebugRanges = false;
        cleo.QueueRedraw();
        _pad = new VirtualPad();
        cleo.UseControls(_pad);
        Node entities = arena.GetNodeOrNull("Entities") ?? arena;

        // Five Glows, quickly.
        Engine.TimeScale = 5f;
        await Wait(8f);
        Engine.TimeScale = 1f;
        Vector2 home = cleo.GlobalPosition;

        // 1 — Heliacal Rising (round 2): a crab within 2 m is thrown back, five stars leave her.
        CrabFoe a = Crab(entities, home + new Vector2(M(1.5f), -M(0.5f)), 3);
        CrabFoe b = Crab(entities, home + new Vector2(-M(5f), -M(0.5f)), 5);
        await Wait(0.6f);
        Held.Clear();                                          // a trapped crab takes no shove
        cleo.NotifySwitchedIn();
        await Wait(0.08f);
        await Shot("01a_arrival_shove");
        await Wait(0.14f);
        await Shot("01b_arrival_five_stars");
        await Wait(0.8f);
        a.QueueFree(); b.QueueFree();
        await Wait(0.3f);

        // 2 — the Eye of Ra: a sun up and to her right, 8 m out; four more stars thrown to rest on
        // the same 8 m circle around her, 25° and 50° either side of it, are caught and drift in;
        // Shift feeds what is left; E flares it over a crab pulled to its heart.
        Vector2 muzzle = cleo.GetNode<Marker2D>("FirePoint").GlobalPosition;
        float sunAngle = Mathf.DegToRad(-22f);
        Vector2 Ray(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle));
        _pad.Aim = muzzle + Ray(sunAngle) * M(10f);
        _pad.Tap(ControlAction.Attack);
        await Wait(0.9f);
        _pad.Aim = muzzle + Ray(sunAngle) * M(8f);
        _pad.Tap(ControlAction.Skill2);
        await Wait(0.2f);
        CleoSun sun = cleo.Sun;
        if (sun == null) { _problems.Add("captures: no sun"); return; }
        foreach (float offset in new[] { 20f, -20f, -45f, -65f })
        {
            for (int i = 0; i < 120 && !cleo.CanThrow; i++) await Frames(1);
            _pad.Aim = muzzle + Ray(sunAngle + Mathf.DegToRad(offset)) * M(10f);
            _pad.Tap(ControlAction.Attack);
            await Wait(0.25f);
        }
        // A crab 12 m past it, for the shot (round 2), settling while the stars drift in.
        CrabFoe prey = Crab(entities, sun.GlobalPosition + new Vector2(M(12f), M(1f)), 9);
        await Wait(1.2f);
        await Shot($"02a_sun_catching_stars_level_{sun.Level}");
        // Round 2: Nut's Decree shoots it at the crab, inside its 8 s.
        _pad.Aim = prey.GlobalPosition;
        _pad.Tap(ControlAction.Skill1);
        await Wait(0.16f);
        await Shot($"02b_sun_shot_level_{sun.Level}");
        for (int i = 0; i < 120 && GodotObject.IsInstanceValid(sun) && sun.Shining; i++) await Frames(1);
        await Wait(0.12f);
        await Shot("02c_sun_flare_on_crab");
        await Wait(1.2f);
        prey.QueueFree(); Held.Clear();

        // 3 — the Duat Gate, aimed right along the ground; a crab walks into it.
        cleo.GainUltCharge(cleo.MaxUltCharge);
        await Wait(0.2f);
        _pad.Aim = cleo.GlobalPosition + new Vector2(M(10f), 0f);
        _pad.Tap(ControlAction.Ult);
        await Wait(0.5f);
        CleoBlackhole hole = cleo.Blackhole;
        if (hole == null) { _problems.Add("captures: no blackhole"); return; }
        CrabFoe rider = Crab(entities, hole.GlobalPosition + new Vector2(M(6f), -M(1f)), 11);
        await Wait(0.4f);
        await Shot("03a_blackhole_drifting");
        Vector2 landed = Vector2.Zero;
        RealmInstance hostRealm = hole.Duat;
        void Out(Node2D body, RealmExit reason, Vector2 spot) { if (body == rider) landed = spot; }
        if (hostRealm != null) hostRealm.Exited += Out;
        BodyPlacement.Teleport(rider, hole.GlobalPosition + new Vector2(M(1.5f), 0f));
        await Wait(1.8f);
        // From outside: the hole, and the rider's faint starlight where it is headed.
        Vector2 headed = hostRealm != null && hostRealm.IsOpen ? hostRealm.ToMain(rider.GlobalPosition) : rider.GlobalPosition;
        Camera2D look = Outside((headed + hole.GlobalPosition) * 0.5f);
        await Wait(0.02f);
        await Shot("04_rider_exit_starlight");
        for (int i = 0; i < 200 && Realm.Of(rider) != null; i++)
        {
            if (hostRealm != null && hostRealm.IsOpen && Realm.Of(rider) == hostRealm) look.GlobalPosition = (hostRealm.ToMain(rider.GlobalPosition) + hole.GlobalPosition) * 0.5f;
            await Frames(1);
        }
        if (hostRealm != null) hostRealm.Exited -= Out;
        look.GlobalPosition = landed;
        await Wait(0.1f);
        await Shot("05_white_hole");
        await Wait(0.8f);
        look.QueueFree();
        cleo.GetNode<Camera2D>("Camera2D").MakeCurrent();
        rider.QueueFree(); Held.Clear();

        // 4 — she walks in: the inside, its windows; she swims; she fires a laser at a crab.
        CrabFoe target = Crab(entities, hole.GlobalPosition + new Vector2(M(16f), -M(2f)), 13);
        await Wait(0.3f);
        BodyPlacement.Teleport(cleo, hole.GlobalPosition + new Vector2(-M(2.4f), 0f));
        await Wait(0.45f);
        RealmInstance duat = hole.Duat;
        if (duat == null || !duat.Holds(cleo)) { _problems.Add("captures: she did not fall in"); return; }
        await Shot("06a_inside_the_duat");
        // Round 3: she swims — the view follows her way out at once, its stripes ripple after it.
        await Wait(1.0f);
        await Shot("06a2_inside_settled");
        _pad.Hold(ControlAction.MoveRight);
        _pad.Hold(ControlAction.MoveUp);
        await Wait(0.6f);
        await Shot("06b_inside_moving");
        _pad.ReleaseHolds();
        _pad.Hold(ControlAction.MoveLeft);
        await Wait(0.35f);
        await Shot("06b2_inside_turning");
        _pad.ReleaseHolds();
        await Wait(0.5f);                                   // let her settle: her way out moves twice as fast as she does
        await Shot("06c_inside_still");
        // Round 2: the laser both ways — her way out put level with the crab, aimed at it.
        BodyPlacement.Teleport(cleo, new Vector2(cleo.GlobalPosition.X, duat.ToSub(target.GlobalPosition).Y));
        await Wait(0.05f);
        Vector2 aimDir = Vector2.Right;
        _pad.Aim = cleo.GlobalPosition + aimDir * M(10f);
        _pad.Tap(ControlAction.Attack);
        await Wait(0.25f);
        await Shot("07a_laser_warning_seen_inside");
        CleoLaser laser = null;
        foreach (Node node in cleo.GetParent().GetChildren()) if (node is CleoLaser found) laser = found;
        // A look from outside while she is in: the battlefield's sky is hidden for her (the view
        // inside shows its ground on the void), so show it for these two pictures.
        var sky = arena.GetNodeOrNull<CanvasItem>("Background");
        if (sky != null) sky.Visible = true;
        Camera2D outside = Outside(laser != null ? laser.Origin : target.GlobalPosition);
        await Wait(0.02f);
        await Shot("07b_laser_warning_outside");
        await Wait(0.45f);
        await Shot("08_laser_fires_outside");
        if (sky != null) sky.Visible = false;
        outside.QueueFree();
        cleo.GetNode<Camera2D>("Camera2D").MakeCurrent();

        // 5 — her way out: a white hole and her five stars.
        for (int i = 0; i < 300 && Realm.Of(cleo) != null; i++) await Frames(1);
        await Wait(0.1f);
        await Shot("09_her_white_hole_five_stars");
        await Wait(2f);
        target.QueueFree(); Held.Clear();
    }
}

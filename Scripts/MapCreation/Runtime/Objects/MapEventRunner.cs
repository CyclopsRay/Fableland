namespace Fableland.MapCreation.Runtime;

using System.Collections.Generic;
using Godot;
using Fableland.MapCreation.Data;

/// <summary>
/// MapObjects.gdd §9 — a map's rules, run in the Playtest and the arena alike. Today: `tsunami`,
/// fired by the CALM trigger (no protagonist took damage for `CalmSeconds`) or the LINGER trigger
/// (a protagonist stayed inside `LingerZone` — metres from the west edge — for `LingerSeconds`),
/// from the east, its top `SafeAboveM` metres above the main floor (below that line is hit), then
/// quiet for `CooldownSec` after the storm has passed. The existing storm sequence and
/// <see cref="TsunamiHazard"/> do the rest: the runner arms a <see cref="TsunamiTrigger"/> nobody can
/// walk into and fires it (<see cref="TsunamiTrigger.Fire"/>) through the arena's
/// <see cref="ArenaEnvironmentController"/> (group `arena_environment`).
/// </summary>
public partial class MapEventRunner : Node
{
    private const string TsunamiScenePath = "res://Scenes/TsunamiHazard.tscn";

    private readonly MapEventData _event;
    private readonly float _widthPx, _floorY;
    private TsunamiTrigger _trigger;
    private double _calm, _linger, _cooldown;
    private readonly Dictionary<ulong, float> _hp = new();

    /// <summary>How many times it has fired (checks).</summary>
    public int Fired { get; private set; }

    /// <summary>Seconds since a protagonist last took damage.</summary>
    public double Calm => _calm;

    public MapEventRunner(MapEventData e, float widthPx, float floorY)
    {
        _event = e;
        _widthPx = widthPx;
        _floorY = floorY;
        Name = "MapEvent_" + e.Type;
    }

    public override void _Ready() => CallDeferred(MethodName.Attach);

    private void Attach()
    {
        if (GetTree().GetFirstNodeInGroup("arena_environment") is not ArenaEnvironmentController env)
        {
            GD.PushWarning($"[MapEventRunner] no arena environment: the '{_event.Type}' event cannot run here.");
            return;
        }
        PackedScene wave = ResourceLoader.Load<PackedScene>(TsunamiScenePath);
        if (wave == null) { GD.PushError("[MapEventRunner] the tsunami scene does not load."); return; }

        // The wave's height decides what it hits: its top on the safe line.
        float waveH = Units.Px(8f);
        // The probe is freed whatever it is: the tsunami is an Area2D, not a Hazard, and a probe freed
        // only as a Hazard was leaked once a fight on every map with this event (Sunset Beach).
        Node probe = wave.Instantiate();
        if (probe is Hazard hazard) waveH = hazard.BoxSize.Y;
        probe?.Free();
        float safeY = _floorY - Units.Px(_event.SafeAboveM ?? 9f);
        _trigger = new TsunamiTrigger
        {
            Name = "CalmTsunamiTrigger",
            TsunamiScene = wave,
            BoxSize = new Vector2(1f, 1f),
            Position = new Vector2(-Units.Px(100f), -Units.Px(100f)),   // out of every body's reach
            SpawnPosition = new Vector2(_widthPx + Units.Px(8f), safeY + waveH * 0.5f),
        };
        AddChild(_trigger);
        env.RegisterTsunamiTrigger(_trigger);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_trigger == null || !IsInstanceValid(_trigger)) return;
        if (!_trigger.Armed) { _cooldown = _event.CooldownSec ?? 20f; _calm = 0; _linger = 0; return; }   // storm under way
        if (_cooldown > 0) { _cooldown -= delta; return; }

        bool hurt = false, lingering = false;
        float[] zone = _event.Trigger?.LingerZone;
        foreach (Node n in GetTree().GetNodesInGroup(CombatTargets.PlayerGroup))
        {
            if (n is not CharacterController c || !IsInstanceValid(c)) continue;
            ulong id = c.GetInstanceId();
            float hp = ((ICombatTarget)c).CurrentHp;
            if (_hp.TryGetValue(id, out float before) && hp < before) hurt = true;
            _hp[id] = hp;
            if (zone is { Length: >= 2 } && c.GlobalPosition.X >= Units.Px(zone[0]) && c.GlobalPosition.X <= Units.Px(zone[1])) lingering = true;
        }
        _calm = hurt ? 0 : _calm + delta;
        _linger = lingering ? _linger + delta : 0;

        float calmFor = _event.Trigger?.CalmSeconds ?? float.MaxValue;
        float lingerFor = _event.Trigger?.LingerSeconds ?? float.MaxValue;
        if (_calm >= calmFor || (zone != null && _linger >= lingerFor)) Fire();
    }

    /// <summary>Fires the event now (if the storm is not already under way).</summary>
    public bool Fire()
    {
        if (_trigger == null || !_trigger.Fire()) return false;
        Fired++;
        _calm = 0;
        _linger = 0;
        return true;
    }

    /// <summary>The runners a map's events need (§9). Unknown types are reported and skipped.</summary>
    public static List<MapEventRunner> For(MapDocument doc, float widthPx, float floorY, string logTag)
    {
        var runners = new List<MapEventRunner>();
        if (doc?.Events == null) return runners;
        foreach (MapEventData e in doc.Events)
        {
            if (e?.Type != "tsunami")
            {
                GD.PushWarning($"[{logTag}] unknown map event '{e?.Type}'; skipped.");
                continue;
            }
            runners.Add(new MapEventRunner(e, widthPx, floorY));
        }
        return runners;
    }
}

using System;
using System.Collections.Generic;

namespace Fableland.UI;

/// <summary>
/// One column of the editor Playtest's statistics window (<c>Docs/MapCreation.gdd</c> §7.1a): damage told
/// to it with the time it landed, read back as the damage of the last 5 s, of the last 10 s, and as DPS.
/// Pure C#, no Godot type: the window feeds it from the cue bus and gives it the time.
///
/// THE DEFINITIONS (the tooltip and the design doc say the same):
///   • "in 5 s" / "in 10 s" — the damage whose time is within the last 5 / 10 seconds: (now − 5, now].
///   • a BURST starts with the first damage after the column was clear and ends once
///     <see cref="BurstEndSeconds"/> (10 s) pass with no damage; then every number of the column reads 0
///     (the owner, 2026-12-13: "will be clear if not receiving damage in 10s").
///   • DPS — the burst's damage over the burst's length, from its first damage to its latest, but at least
///     <see cref="MinBurstSeconds"/> (1 s), so one blow reads as its damage per second and not as infinity.
///     Measured to the latest damage, not to now, so it holds still while the player reads it.
/// </summary>
public sealed class DamageMeter
{
    /// <summary>A burst ends once this long passes with no damage (a tool's number).</summary>
    public const double BurstEndSeconds = 10.0;
    /// <summary>The shortest length a burst is divided by.</summary>
    public const double MinBurstSeconds = 1.0;
    /// <summary>The two windows the column shows.</summary>
    public const double ShortWindow = 5.0, LongWindow = 10.0;

    // The last 10 s of damage, oldest first. Damage of one moment (one physics tick) is one entry, so a
    // damage over time that ticks every frame keeps at most 600 entries.
    private readonly Queue<Entry> _recent = new();
    private Entry _newest;
    private bool _hasNewest;
    private double _burstStart, _burstLatest;
    private double _burstDamage;
    private bool _inBurst;

    private struct Entry
    {
        public double Time;
        public double Damage;
    }

    /// <summary>True while a burst is on (damage within the last 10 s).</summary>
    public bool InBurst => _inBurst;

    /// <summary>The damage of the burst on now (0 between bursts).</summary>
    public double BurstDamage => _inBurst ? _burstDamage : 0.0;

    /// <summary>The burst's length so far, for DPS: first to latest damage, at least 1 s (0 between bursts).</summary>
    public double BurstSeconds => _inBurst ? Math.Max(MinBurstSeconds, _burstLatest - _burstStart) : 0.0;

    /// <summary>Tell the meter of damage that landed at <paramref name="now"/> (seconds, never going back).
    /// Nothing at or under 0 is damage.</summary>
    public void Add(double now, double damage)
    {
        if (!(damage > 0.0)) return;
        Roll(now);
        if (!_inBurst)
        {
            _inBurst = true;
            _burstStart = now;
            _burstDamage = 0.0;
        }
        _burstLatest = now;
        _burstDamage += damage;

        if (_hasNewest && _newest.Time == now)
        {
            _newest.Damage += damage;     // the same moment: one entry
            return;
        }
        if (_hasNewest) _recent.Enqueue(_newest);
        _newest = new Entry { Time = now, Damage = damage };
        _hasNewest = true;
    }

    /// <summary>The damage that landed within the last <paramref name="seconds"/> (at most 10) before now.</summary>
    public double Within(double now, double seconds)
    {
        Roll(now);
        double from = now - seconds, sum = 0.0;
        foreach (Entry e in _recent) if (e.Time > from) sum += e.Damage;
        if (_hasNewest && _newest.Time > from) sum += _newest.Damage;
        return sum;
    }

    /// <summary>The damage of the last 5 s.</summary>
    public double Last5(double now) => Within(now, ShortWindow);

    /// <summary>The damage of the last 10 s.</summary>
    public double Last10(double now) => Within(now, LongWindow);

    /// <summary>The burst's damage per second (see the class's definitions); 0 between bursts.</summary>
    public double Dps(double now)
    {
        Roll(now);
        return _inBurst ? _burstDamage / BurstSeconds : 0.0;
    }

    /// <summary>Forget everything.</summary>
    public void Clear()
    {
        _recent.Clear();
        _hasNewest = false;
        _inBurst = false;
        _burstDamage = 0.0;
    }

    /// <summary>Drop what is older than the long window, and end a burst that went quiet.</summary>
    private void Roll(double now)
    {
        double from = now - LongWindow;
        while (_recent.Count > 0 && _recent.Peek().Time <= from) _recent.Dequeue();
        if (_hasNewest && _recent.Count == 0 && _newest.Time <= from) _hasNewest = false;
        if (_inBurst && now - _burstLatest >= BurstEndSeconds)
        {
            _inBurst = false;
            _burstDamage = 0.0;
        }
    }

    /// <summary>The meter's arithmetic, without an engine. Empty when every rule holds.</summary>
    public static List<string> SelfTest()
    {
        var failures = new List<string>();
        void Near(double got, double want, string what)
        {
            if (Math.Abs(got - want) > 1e-6) failures.Add($"{what}: {got:0.###}, not {want:0.###}");
        }

        var m = new DamageMeter();
        Near(m.Last5(0), 0, "an empty meter's 5 s");
        Near(m.Dps(0), 0, "an empty meter's DPS");

        m.Add(100.0, 30);
        Near(m.Last5(100.0), 30, "one blow is in the 5 s window at once");
        Near(m.Last10(100.0), 30, "one blow is in the 10 s window at once");
        Near(m.Dps(100.0), 30, "one blow reads as its damage over the 1 s least length");

        m.Add(103.0, 20);
        Near(m.Last5(103.0), 50, "two blows 3 s apart: 5 s");
        Near(m.Dps(103.0), 50.0 / 3.0, "two blows 3 s apart: DPS is 50 over 3 s");

        Near(m.Last5(105.5), 20, "at +5.5 s the first blow has left the 5 s window");
        Near(m.Last10(105.5), 50, "at +5.5 s both are in the 10 s window");
        Near(m.Dps(107.0), 50.0 / 3.0, "DPS holds still when the blows stop (to the latest damage, not to now)");
        Near(m.Last10(110.5), 20, "at +10.5 s the first blow has left the 10 s window");
        Near(m.Last5(110.5), 0, "at +10.5 s the 5 s window is empty");
        Near(m.Dps(112.9), 50.0 / 3.0, "9.9 s after the latest blow the burst still counts");
        Near(m.Dps(113.0), 0, "10 s after the latest blow the burst has ended (DPS 0)");
        Near(m.Last10(113.0), 0, "10 s after the latest blow the 10 s window is empty");
        if (m.InBurst) failures.Add("the burst did not end 10 s after its latest damage");

        // A new burst starts from nothing.
        m.Add(120.0, 10);
        Near(m.Dps(120.0), 10, "a new burst does not remember the old one");

        // Many ticks in one moment are one entry; damage at or under 0 is nothing.
        var t = new DamageMeter();
        for (int i = 0; i < 5; i++) t.Add(1.0, 2);
        t.Add(1.0, 0);
        t.Add(1.0, -4);
        Near(t.Last5(1.0), 10, "five ticks in one moment add up, and nothing at or under 0 counts");

        // A steady stream: 1.25 eight times a second (10/s) for 20 s reads 50 / 100, and a DPS of its 161
        // pieces over 20 s. (Eighths of a second: times a double holds exactly.)
        var s = new DamageMeter();
        for (int i = 0; i <= 160; i++) s.Add(i * 0.125, 1.25);
        Near(s.Last5(20.0), 50, "a stream of 10/s: 5 s");
        Near(s.Last10(20.0), 100, "a stream of 10/s: 10 s");
        Near(s.Dps(20.0), 161 * 1.25 / 20.0, "a stream of 10/s for 20 s: DPS");

        s.Clear();
        Near(s.Last10(20.0) + s.Dps(20.0), 0, "Clear forgets everything");
        return failures;
    }
}

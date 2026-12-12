using Godot;

/// <summary>
/// A stackable, self-decaying "points" status shared by hazard-driven statuses
/// (Fire's "OnFire", Freeze's "Frozen", the acid's "Toxic"): every <see cref="TickInterval"/> seconds,
/// 10% of the current stack (rounded up, kept integer) burns off as damage. A new
/// hit adds flat points on top of whatever is left (capped at <see cref="MaxStack"/>),
/// so repeated exposure stacks.
/// </summary>
public class DecayingDebuff
{
    private const float TickInterval = 0.2f;
    private const float DecayFraction = 0.1f;
    /// <summary>The cap of a status that names none (OnFire, Frozen).</summary>
    public const float DefaultMaxStack = 99f;

    /// <summary>The most points this status holds, whatever is added: its own cap (Toxic's is
    /// its file's, <c>Shared/Statuses.json</c>).</summary>
    public float MaxStack { get; }

    public float Stack { get; private set; }
    public bool Active => Stack > 0f;

    private float _timer;
    // A status application may be extended by a held wonder item. This delays the next decay
    // sequence without changing the stack magnitude, so "+0.2 s" never becomes extra damage.
    private float _durationExtensionRemaining;

    public DecayingDebuff(float maxStack = DefaultMaxStack) => MaxStack = maxStack;

    public void AddStack(float amount, float durationExtension = 0f)
    {
        Stack = Mathf.Min(MaxStack, Mathf.Round(Stack + amount));
        if (amount > 0f && durationExtension > 0f)
            _durationExtensionRemaining += durationExtension;
    }

    /// <summary>Advance the tick clock; returns the damage dealt this call (0 if none).
    /// Loops in case <paramref name="dt"/> spans more than one tick.</summary>
    public float Tick(float dt)
    {
        if (Stack <= 0f) { _timer = 0f; _durationExtensionRemaining = 0f; return 0f; }

        if (_durationExtensionRemaining > 0f)
        {
            _durationExtensionRemaining = Mathf.Max(0f, _durationExtensionRemaining - dt);
            return 0f;
        }

        _timer += dt;
        float damage = 0f;
        while (_timer >= TickInterval && Stack > 0f)
        {
            _timer -= TickInterval;
            float reduction = Mathf.Min(Stack, Mathf.Ceil(Stack * DecayFraction));
            Stack -= reduction;
            damage += reduction;
        }
        return damage;
    }

    public void Clear()
    {
        Stack = 0f;
        _timer = 0f;
        _durationExtensionRemaining = 0f;
    }
}

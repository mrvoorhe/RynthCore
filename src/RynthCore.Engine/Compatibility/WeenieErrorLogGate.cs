namespace RynthCore.Engine.Compatibility;

/// <summary>
/// Which server refusals (WeenieError, WeenieErrorWithString, InventoryServerSaveFailed) the engine
/// log shows. It used to show the first 25 of a session and nothing after, so a refusal later in a
/// long session left no trace: R-20261206-170001-bc1f, -173554-1cac and R-20261211-144135-25a5
/// (buffing put both weapons away and the caster never came into hand) came 20 minutes to 36 hours
/// in, and whether the server refused the caster's wield couldn't be read. Now: the first
/// <see cref="FreeLines"/> as before; after them InventoryServerSaveFailed (it names the item
/// refused) at most one per <see cref="ItemQuietMs"/> and other refusals at most one per
/// <see cref="QuietMs"/>, the line saying how many
/// were left out since the last. Pure; the caller holds one instance and its lock.
/// </summary>
internal sealed class WeenieErrorLogGate
{
    public const int FreeLines = 25;
    public const long QuietMs = 10_000;
    public const long ItemQuietMs = 1_000;
    /// <summary>InventoryServerSaveFailed: the server refused an item move or wield, naming the item.</summary>
    public const uint ItemRefusalEvent = 0x00A0;

    private int _lines;
    private long _lastAt = long.MinValue, _lastItemAt = long.MinValue;
    private int _skipped;

    /// <summary>
    /// Whether to log the refusal carried by <paramref name="eventType"/> at <paramref name="nowMs"/>;
    /// <paramref name="skipped"/> = refusals left out since the last line (said on this one).
    /// </summary>
    public bool ShouldLog(uint eventType, long nowMs, out int skipped)
    {
        skipped = 0;
        bool log = _lines < FreeLines
                   || (eventType == ItemRefusalEvent && (_lastItemAt == long.MinValue || nowMs - _lastItemAt >= ItemQuietMs))
                   || _lastAt == long.MinValue
                   || nowMs - _lastAt >= QuietMs;
        if (!log) { _skipped++; return false; }
        _lines++;
        _lastAt = nowMs;
        if (eventType == ItemRefusalEvent) _lastItemAt = nowMs;
        skipped = _skipped;
        _skipped = 0;
        return true;
    }
}

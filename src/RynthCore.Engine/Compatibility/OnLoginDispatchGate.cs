namespace RynthCore.Engine.Compatibility;

/// <summary>What the OnLogin command runner does on one look at the plugins.</summary>
internal enum OnLoginDispatchStep
{
    /// <summary>The plugins are not up yet: look again shortly.</summary>
    Wait,
    /// <summary>The plugins are up and have had OnLoginComplete: send the commands.</summary>
    Dispatch,
    /// <summary>They never came up within the limit: send anyway, as before the gate.</summary>
    DispatchUnready,
}

/// <summary>
/// When the launcher's OnLogin commands may go out. They used to go a fixed wait after AC's
/// login complete, but the plugins start only once the engine's UI is up, which waits for the
/// game's first frames: with the window minimised or the device being reset that took 30 s in
/// R-20261209-100007-2ff5, so "/ra start" reached the chat parser with no RynthAi to take it
/// and the macro stayed off. The commands now also wait for the plugins (up to a limit).
/// Pure, so the offline tests can drive it.
/// </summary>
internal static class OnLoginDispatchGate
{
    /// <summary>The longest the runner waits for the plugins after its own delay.</summary>
    public const int MaxPluginWaitMs = 180_000;

    /// <summary>How often it looks.</summary>
    public const int PollMs = 250;

    public static OnLoginDispatchStep Next(bool pluginsReady, long waitedMs)
    {
        if (pluginsReady) return OnLoginDispatchStep.Dispatch;
        return waitedMs >= MaxPluginWaitMs ? OnLoginDispatchStep.DispatchUnready : OnLoginDispatchStep.Wait;
    }
}

namespace RynthCore.App.Avalonia;

/// <summary>
/// What an update check installs by itself. Plugins (and their companions) follow "Update plugins
/// automatically"; the RynthNav map follows "Update RynthNav map automatically", so a player who
/// updates plugins by hand still gets new map data. A rollback's hold stops both, and a map
/// download cancelled this session is not started again by itself. The Update plugins button
/// installs everything regardless (not decided here).
/// </summary>
public static class AutoUpdatePolicy
{
    public readonly record struct Plan(bool Plugins, bool NavData)
    {
        public bool Any => Plugins || NavData;
    }

    public static Plan Decide(bool autoPlugins, bool autoNavData, bool held,
                              bool pluginsPending, bool navDataPending, bool navDataCancelled)
    {
        if (held) return default;
        return new Plan(
            Plugins: autoPlugins && pluginsPending,
            NavData: autoNavData && navDataPending && !navDataCancelled);
    }
}

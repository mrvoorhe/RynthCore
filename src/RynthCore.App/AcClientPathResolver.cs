using System;
using System.IO;

namespace RynthCore.App;

internal enum AcClientPathSource
{
    Account,
    Decal,
    Global,
}

internal readonly record struct ResolvedAcClientPath(string Path, AcClientPathSource Source)
{
    public string SourceLabel => Source switch
    {
        AcClientPathSource.Account => "account",
        AcClientPathSource.Decal => "Decal",
        _ => "global",
    };
}

/// <summary>
/// Which acclient.exe an account launches: its own ClientPath when set; otherwise Decal's client
/// (PortalPath) for Decal and Decal + RynthCore accounts, then the launcher's AC client path.
/// </summary>
internal static class AcClientPathResolver
{
    public const string ClientExeName = "acclient.exe";

    public static ResolvedAcClientPath Resolve(LaunchAccountProfile account, string? globalPath, Func<string?> decalPortalClient)
    {
        ArgumentNullException.ThrowIfNull(account);
        string own = Clean(account.ClientPath);
        if (own.Length > 0)
            return new ResolvedAcClientPath(own, AcClientPathSource.Account);

        if (account.InjectionMode is InjectionMode.Decal or InjectionMode.DecalBridge &&
            Clean(decalPortalClient()) is { Length: > 0 } decal)
        {
            return new ResolvedAcClientPath(decal, AcClientPathSource.Decal);
        }

        return new ResolvedAcClientPath(Clean(globalPath), AcClientPathSource.Global);
    }

    /// <summary>
    /// Why <paramref name="path"/> can't be launched, or null when it can. An account's own path must
    /// also be named acclient.exe: clients are found by that process name.
    /// </summary>
    public static string? Problem(string? path, bool requireClientName = true)
    {
        string p = Clean(path);
        if (p.Length == 0 || !File.Exists(p))
            return "AC client path is missing or invalid" + (p.Length == 0 ? "." : $": {p}");
        if (requireClientName && !string.Equals(Path.GetFileName(p), ClientExeName, StringComparison.OrdinalIgnoreCase))
            return $"AC client must be named {ClientExeName} (the launcher tracks clients by that name): {p}";
        return null;
    }

    public static string? Problem(ResolvedAcClientPath resolved) =>
        Problem(resolved.Path, requireClientName: resolved.Source == AcClientPathSource.Account);

    public static string Clean(string? path) => (path ?? string.Empty).Trim().Trim('"');
}

// ============================================================================
//  RynthCore.Engine - UI/Data/Discord/DiscordNotify.cs
//  Ready-made relay routes a player switches on instead of building one from
//  channels and tabs: "Rare found" (the server's rare discovery line) and
//  "Town Crier" (what NPCs named Town Crier say or tell you). Asked for in a
//  2026-12-11 Discord report: these two notifications are what a player
//  needs on their phone.
//
//  Engine-free so tools/ChatDiscordTests can run it. The rare lines are a
//  table of templates ({name} = who found it, {item} = the rare); add a row
//  when a server words it differently.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace RynthCore.Engine.UI.Data.Discord;

/// <summary>One way a server announces a rare. <see cref="Template"/> uses {name} and {item}.</summary>
internal sealed class RareLinePattern
{
    public string Template { get; }

    /// <summary>The line is always about your own find (it says "You").</summary>
    public bool AlwaysOwn { get; }

    private readonly Regex _rx;

    public RareLinePattern(string template, bool alwaysOwn = false)
    {
        Template = template;
        AlwaysOwn = alwaysOwn;
        _rx = new Regex("^" + ToRegex(template) + "$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50));
    }

    /// <summary>True when <paramref name="text"/> is this line; who found it (empty for "You" lines) and the item.</summary>
    public bool TryMatch(string text, out string who, out string item)
    {
        who = item = string.Empty;
        Match m;
        try { m = _rx.Match(text); }
        catch (RegexMatchTimeoutException) { return false; }
        if (!m.Success) return false;
        who = m.Groups["name"].Success ? m.Groups["name"].Value.Trim() : string.Empty;
        item = m.Groups["item"].Success ? m.Groups["item"].Value.Trim() : string.Empty;
        return item.Length > 0 || !Template.Contains("{item}", StringComparison.Ordinal);
    }

    private static string ToRegex(string template)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (i < template.Length)
        {
            if (template.AsSpan(i).StartsWith("{name}")) { sb.Append("(?<name>[^!.?]+?)"); i += 6; continue; }
            if (template.AsSpan(i).StartsWith("{item}")) { sb.Append("(?<item>.+?)"); i += 6; continue; }
            int next = template.IndexOf('{', i + 1);
            if (next < 0) next = template.Length;
            sb.Append(Regex.Escape(template.Substring(i, next - i)));
            i = next;
        }
        return sb.ToString();
    }
}

internal static class DiscordNotify
{
    /// <summary>
    /// The rare discovery lines. Retail told the finder and broadcast the find to players around;
    /// emulators word it the same way or close to it. Add a row for another wording.
    /// </summary>
    public static readonly IReadOnlyList<RareLinePattern> RarePatterns = new[]
    {
        new RareLinePattern("You have discovered the {item}!", alwaysOwn: true),
        new RareLinePattern("You have discovered {item}!", alwaysOwn: true),
        new RareLinePattern("You found a rare {item}!", alwaysOwn: true),
        new RareLinePattern("{name} has discovered the {item}!"),
        new RareLinePattern("{name} has discovered {item}!"),
    };

    /// <summary>NPC names whose speech the Town Crier route takes (any case; a longer name containing one counts).</summary>
    public static readonly IReadOnlyList<string> TownCrierNames = new[] { "Town Crier" };

    /// <summary>
    /// True when <paramref name="parts"/> is a rare discovery line (server text, not something a
    /// player said). <paramref name="own"/>: the find is yours ("You ..." or your name,
    /// <paramref name="me"/>, which may be empty before login).
    /// </summary>
    public static bool TryMatchRare(in DiscordLineParts parts, string me, out string who, out string item, out bool own)
    {
        who = item = string.Empty;
        own = false;
        if (parts.Speech != null) return false;   // "Bob says, "X has discovered the Y!"" is chat, not a find
        string text = parts.Message.Trim();
        if (text.Length == 0 || text.Length > 300) return false;
        foreach (RareLinePattern p in RarePatterns)
        {
            if (!p.TryMatch(text, out who, out item)) continue;
            own = p.AlwaysOwn
                  || (me.Length > 0 && string.Equals(who.TrimStart('+'), me.TrimStart('+'), StringComparison.OrdinalIgnoreCase));
            return true;
        }
        return false;
    }

    /// <summary>True when the line is speech from an NPC named Town Crier.</summary>
    public static bool IsTownCrier(in DiscordLineParts parts)
    {
        if (parts.Speech == null || parts.Own || parts.Speaker.Length == 0) return false;
        foreach (string n in TownCrierNames)
            if (parts.Speaker.Contains(n, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>
    /// True when a ready-made route (<see cref="DiscordRoute.KindRare"/> / <see cref="DiscordRoute.KindTownCrier"/>)
    /// takes the line; <paramref name="label"/> is its tag in Discord. False for chat routes.
    /// </summary>
    public static bool Wants(DiscordRoute route, in DiscordLineParts parts, string me, out string label)
    {
        label = string.Empty;
        switch (route.Kind)
        {
            case DiscordRoute.KindRare:
                if (!TryMatchRare(parts, me, out _, out _, out bool own)) return false;
                if (!own && !route.RareEveryone) return false;
                label = "Rare";
                return true;
            case DiscordRoute.KindTownCrier:
                if (!IsTownCrier(parts)) return false;
                label = "Town Crier";
                return true;
            default:
                return false;
        }
    }
}

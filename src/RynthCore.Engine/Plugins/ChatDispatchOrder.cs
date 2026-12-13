// ============================================================================
//  RynthCore.Engine - Plugins/ChatDispatchOrder.cs
//
//  The order the plugins hear an incoming chat line in (PluginManager's two
//  OnChatWindowText loops). Every plugin shares one eat flag per line, and a
//  plugin sees only the eats of the plugins called before it.
//
//  RynthChat keeps a line for its chat window unless the flag is already set,
//  so it hears every line last: a plugin that hides the reply to its own
//  request must have eaten it before RynthChat looks. In load order RynthChat
//  came before the server plugins, so RynthConquest's every-minute /b reply
//  (the Lum/hr bank read) was eaten out of AC's window but still shown in
//  RynthChat's, every minute (R-20261213-161613-6015).
//
//  Pure (no engine state), so tools\ChatHoldTests compiles it in.
// ============================================================================

using System;

namespace RynthCore.Engine.Plugins;

internal static class ChatDispatchOrder
{
    /// <summary>The passes over the plugin list: 0 = every plugin but the chat window, 1 = the chat window.</summary>
    public const int Passes = 2;

    /// <summary>True for the plugin that shows chat in its own window (RynthChat), by its name or its DLL.</summary>
    public static bool ShowsChat(string? displayName, string? fileName)
    {
        if (string.Equals(displayName?.Trim(), "RynthChat", StringComparison.OrdinalIgnoreCase))
            return true;
        string file = fileName ?? string.Empty;
        return file.Equals("RynthCore.Plugin.RynthChat.dll", StringComparison.OrdinalIgnoreCase)
            || file.Equals("RynthCore.Plugin.RynthChat", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The pass in which this plugin hears chat lines (see <see cref="Passes"/>).</summary>
    public static int PassOf(string? displayName, string? fileName) => ShowsChat(displayName, fileName) ? 1 : 0;
}

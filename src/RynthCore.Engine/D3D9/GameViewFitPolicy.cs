// =============================================================================
//  RynthCore.Engine - D3D9/GameViewFitPolicy.cs
//  The rules for GameViewFit: when AC's 3D view counts as stuck smaller than the
//  frame it draws in, when to fit it, and the one-line layout that does it.
//  No AC, no D3D: tools/GameViewFitTests compiles this file in.
// =============================================================================

using System;

namespace RynthCore.Engine.D3D9;

/// <summary>
/// AC keeps a screen layout per character. Its <c>&lt;SBOX&gt;</c> entry sizes the 3D view. When the
/// display mode drops (another client going exclusive full screen at 800x600), AC shrinks the
/// 3D view with it, never grows it back, and the small size is saved with the character: every
/// later login draws the world in an 800x600 corner of a 1920x1080 window, black around it
/// (2026-12-04). AC's own <c>@loadui &lt;name&gt;</c> reads <c>&lt;name&gt;.txt</c> from its
/// UserPreferences folder and resizes each element the file names; one <c>&lt;SBOX&gt;</c> line at
/// the frame's size puts the 3D view back (tried by hand first, on the client that had it).
/// </summary>
internal static class GameViewFitPolicy
{
    /// <summary>Pixels the 3D view may fall short of the frame on a side before it counts.</summary>
    public const int SlackPx = 8;

    /// <summary>How long the view must stay short before a fit: past AC's own layout load at login.</summary>
    public const long HoldMs = 5_000;

    /// <summary>Between two tries for the same frame size.</summary>
    public const long RetryMs = 10_000;

    /// <summary>Tries in a row that leave the view short before giving up until the next login.</summary>
    public const int MaxTries = 3;

    /// <summary>The layout file's name for <c>@loadui</c>; AC refuses a name over 16 characters.</summary>
    public const string LayoutName = "rynthfit";

    /// <summary>
    /// True when AC's 3D view (the viewport at the end of its frame) starts at the frame's top-left
    /// corner, is smaller than the frame by more than <see cref="SlackPx"/> on a side, and is a
    /// display-mode size (<see cref="IsDisplayModeSize"/>). A view at
    /// another spot is not AC's 3D view (a paperdoll, a portrait), and a view bigger than the frame
    /// is not one we can fit.
    /// </summary>
    public static bool IsShort(int viewX, int viewY, int viewW, int viewH, int frameW, int frameH)
    {
        if (viewX != 0 || viewY != 0) return false;
        if (viewW <= 0 || viewH <= 0) return false;
        if (frameW < 640 || frameH < 480) return false;
        if (viewW > frameW || viewH > frameH) return false;
        if (frameW - viewW <= SlackPx && frameH - viewH <= SlackPx) return false;
        return IsDisplayModeSize(viewW, viewH);
    }

    /// <summary>
    /// Display-mode sizes AC shrinks the 3D view to when the display mode drops, plus UI-Default's
    /// 1600x900. Any other size is one the player dragged the view to on purpose
    /// (R-20261206-183440-489f: a 1615x953 view refitted every few seconds), and is left alone.
    /// </summary>
    private static readonly (int W, int H)[] ModeSizes =
    {
        (640, 480), (800, 600), (1024, 768), (1152, 864), (1280, 720), (1280, 768), (1280, 800),
        (1280, 960), (1280, 1024), (1360, 768), (1366, 768), (1440, 900), (1600, 900), (1600, 1200),
        (1680, 1050), (1920, 1080), (1920, 1200), (2560, 1440),
    };

    public static bool IsDisplayModeSize(int w, int h)
    {
        foreach (var (mw, mh) in ModeSizes)
            if (mw == w && mh == h) return true;
        return false;
    }

    /// <summary>The layout file's text: only the 3D view, so every panel keeps its place.</summary>
    public static string LayoutText(int frameW, int frameH) =>
        $"<SBOX> X:0 Y: 0 W: {frameW} H: {frameH}\r\n";

    /// <summary>The chat line that loads it.</summary>
    public static string Command => "@loadui " + LayoutName;

    public enum Step { Wait, Fit, GiveUp, PlayersLayout }

    /// <summary>What one client remembers between samples.</summary>
    public sealed class State
    {
        public long ShortSinceMs = -1;
        public int FrameW, FrameH;
        public int Tries;
        public long LastTryMs;
        public bool GaveUp;
        /// <summary>The view was the full frame at this frame size since the login (or our fit made it so).</summary>
        public bool SawFull;
        /// <summary>The player loaded a screen layout of their own (@loadui) at this frame size.</summary>
        public bool PlayerLayout;
        /// <summary>The short view was left as the player's; said once.</summary>
        public bool LeftAlone;

        public void Reset()
        {
            ShortSinceMs = -1;
            FrameW = FrameH = 0;
            Tries = 0;
            LastTryMs = 0;
            GaveUp = false;
            SawFull = false;
            PlayerLayout = false;
            LeftAlone = false;
        }
    }

    /// <summary>
    /// True for a chat line that loads a screen layout of the player's own (<c>@loadui name</c>,
    /// also <c>/loadui</c>), not ours.
    /// </summary>
    public static bool IsPlayerLayoutLoad(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;
        string t = line.Trim();
        if (t.Length < 7 || (t[0] != '@' && t[0] != '/')) return false;
        if (!t.Substring(1).StartsWith("loadui", StringComparison.OrdinalIgnoreCase)) return false;
        if (t.Length == 7 || !char.IsWhiteSpace(t[7])) return false;   // "@loaduix" is another command
        string name = t.Substring(7).Trim();
        return name.Length > 0 && !string.Equals(name, LayoutName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The player loaded their own layout: whatever size it gives the view is theirs.</summary>
    public static void PlayerLoadedLayout(State s) => s.PlayerLayout = true;

    /// <summary>
    /// One sample. <paramref name="inWorld"/> false (logged out, at character select) forgets
    /// everything; <paramref name="busy"/> (portal space, a world transition) only restarts the
    /// wait. A view that is no longer short ends a run of tries. A view that goes short at a frame
    /// size it was already full at (the player loaded their own UI: a 2026-12-10 report, a standard UI
    /// with a smaller 3D view was refitted to the whole window), or after the player's own
    /// @loadui, is the player's and left alone until the frame size changes or the next login.
    /// The stuck case this exists for (a saved layout short from the login, or a display-mode
    /// drop that resets the frame) is still fitted.
    /// </summary>
    public static Step Next(State s, long nowMs, bool inWorld, bool busy, bool isShort, int frameW, int frameH)
    {
        if (!inWorld)
        {
            s.Reset();
            return Step.Wait;
        }
        if (busy)
        {
            s.ShortSinceMs = -1;
            return Step.Wait;
        }
        if (frameW != s.FrameW || frameH != s.FrameH)
        {
            // A new frame size (a Reset): AC may size its view to it by itself, so the wait starts over,
            // and what the player chose at the old size no longer holds.
            s.FrameW = frameW;
            s.FrameH = frameH;
            s.Tries = 0;
            s.GaveUp = false;
            s.SawFull = false;
            s.PlayerLayout = false;
            s.LeftAlone = false;
            s.ShortSinceMs = isShort ? nowMs : -1;
            if (!isShort) s.SawFull = true;
            return Step.Wait;
        }
        if (!isShort)
        {
            s.ShortSinceMs = -1;
            s.Tries = 0;
            s.GaveUp = false;
            s.SawFull = true;
            s.LeftAlone = false;
            return Step.Wait;
        }
        if (s.SawFull || s.PlayerLayout)
        {
            s.ShortSinceMs = -1;
            if (s.LeftAlone) return Step.Wait;
            s.LeftAlone = true;
            return Step.PlayersLayout;
        }
        if (s.GaveUp) return Step.Wait;
        if (s.ShortSinceMs < 0)
        {
            s.ShortSinceMs = nowMs;
            return Step.Wait;
        }
        if (nowMs - s.ShortSinceMs < HoldMs) return Step.Wait;
        if (s.Tries > 0 && nowMs - s.LastTryMs < RetryMs) return Step.Wait;
        if (s.Tries >= MaxTries)
        {
            s.GaveUp = true;
            return Step.GiveUp;
        }
        s.Tries++;
        s.LastTryMs = nowMs;
        return Step.Fit;
    }
}

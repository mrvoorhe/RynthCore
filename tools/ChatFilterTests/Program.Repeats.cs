using RynthCore.Engine.UI.Data;

namespace ChatFilterTests;

// "Collapse repeated lines" (ChatRepeats.cs, 2026-12-11; players on Discord 2026-12-09/10: a repeated
// line should flash instead of piling up). A line again within the window replaces its earlier copy
// with a count; player chat never folds; the pump's own list of arrivals is left whole.
internal static partial class Program
{
    private static long _repeatId = 1000;

    private static ChatLine RepeatLine(string text, long at, int type = 0x05, string chan = "System") =>
        new(++_repeatId, "12:00:00", chan, type, null, text) { ArrivedMs = at };

    private static void CollapseRepeatedLines()
    {
        Case("repeats: the same line again folds into one line with a count");
        var busy1 = RepeatLine("You're too busy!", 1_000);
        var other = RepeatLine("Your spell fizzled.", 1_500);
        var kept = new[] { busy1, other };
        var busy2 = RepeatLine("You're too busy!", 3_000);
        var (left, publish) = ChatRepeats.Fold(kept, new List<ChatLine> { busy2 });
        Check(left.Length == 1 && left[0] == other, "the earlier copy leaves the scrollback, the line between stays");
        Check(publish.Count == 1 && publish[0] == busy2 && busy2.Repeat == 2, "the new arrival is kept, with the count 2");
        Check(ChatDisplay.Text(busy2, compact: false) == "You're too busy!  ×2", "shown with ×2 after it");
        Check(busy2.Text == "You're too busy!", "its text (what the rules match) is unchanged");
        ChatSpan[]? spans = ChatDisplay.Spans(busy2, compact: false, null);
        Check(spans is { Length: 1 } && spans[0].Start == "You're too busy!".Length && spans[0].Argb == ChatRepeats.CountArgb,
              "the count has its own colour, after the text");

        var busy3 = RepeatLine("You're too busy!", 5_000);
        (left, publish) = ChatRepeats.Fold(new[] { other, busy2 }, new List<ChatLine> { busy3 });
        Check(busy3.Repeat == 3 && left.Length == 1 && publish.Count == 1, "a third time: ×3, still one line");

        Case("repeats: several in one batch");
        var a = RepeatLine("Your attack missed.", 10_000);
        var b = RepeatLine("Your attack missed.", 10_000);
        var c = RepeatLine("Your attack missed.", 10_000);
        var batch = new List<ChatLine> { a, b, c };
        (left, publish) = ChatRepeats.Fold(Array.Empty<ChatLine>(), batch);
        Check(publish.Count == 1 && publish[0] == c && c.Repeat == 3, "three in one poll: one line, ×3");
        Check(batch.Count == 3, "the arrivals list (the chat log, the Discord relay) still has all three");

        Case("repeats: what doesn't fold");
        var old = RepeatLine("You're too busy!", 1_000);
        var late = RepeatLine("You're too busy!", 1_000 + ChatRepeats.WindowMs + 1);
        (left, publish) = ChatRepeats.Fold(new[] { old }, new List<ChatLine> { late });
        Check(left.Length == 1 && publish.Count == 1 && late.Repeat == 1, "outside the window: a new line");
        var t1 = RepeatLine("Bob tells you, \"hi\"", 1_000, type: 0x03, chan: "Chat");
        var t2 = RepeatLine("Bob tells you, \"hi\"", 1_100, type: 0x03, chan: "Chat");
        Check(t1.IsPlayerChat, "a tell is player chat");
        (left, publish) = ChatRepeats.Fold(new[] { t1 }, new List<ChatLine> { t2 });
        Check(left.Length == 1 && publish.Count == 1 && t2.Repeat == 1, "player chat never folds");
        var sys = RepeatLine("Your spell fizzled.", 1_000, type: 0x05);
        var mag = RepeatLine("Your spell fizzled.", 1_100, type: 0x07, chan: "Combat");
        (left, publish) = ChatRepeats.Fold(new[] { sys }, new List<ChatLine> { mag });
        Check(left.Length == 1 && mag.Repeat == 1, "another chat type or channel: not the same line");
        var far = RepeatLine("You're too busy!", 1_000);
        var between = new List<ChatLine> { far };
        for (int i = 0; i < ChatRepeats.LookBack; i++) between.Add(RepeatLine("filler " + i, 1_000));
        var again = RepeatLine("You're too busy!", 1_200);
        (left, publish) = ChatRepeats.Fold(between.ToArray(), new List<ChatLine> { again });
        Check(left.Length == between.Count && again.Repeat == 1, $"more than {ChatRepeats.LookBack} lines back: a new line");
        var same = new[] { RepeatLine("x", 1) };
        (left, _) = ChatRepeats.Fold(same, new List<ChatLine> { RepeatLine("y", 2) });
        Check(ReferenceEquals(left, same), "nothing folded: the same array");

        Case("repeats: the flash fades");
        Check(ChatRepeats.FlashStrength(0) == 1f && ChatRepeats.FlashStrength(ChatRepeats.FlashMs) == 0f, "full at once, gone after FlashMs");
        Check(ChatRepeats.FlashStrength(ChatRepeats.FlashMs / 2) is > 0.4f and < 0.6f, "half way: half");
        Check(ChatRepeats.FlashArgb(0f) >> 24 == 0 && ChatRepeats.FlashArgb(1f) >> 24 > 0, "a transparent band at the end");

        Case("repeats: with compact combat lines");
        const string Hit = "Tusker Guard grazes your foot for 4 points of fire damage!";
        var h1 = RepeatLine(Hit, 1_000, type: 0x15, chan: "Combat");
        var h2 = RepeatLine(Hit, 1_500, type: 0x15, chan: "Combat");
        ChatRepeats.Fold(new[] { h1 }, new List<ChatLine> { h2 });
        Check(ChatDisplay.Text(h2, compact: true) == "← Tusker Guard 4 fire  ×2", "the compact line, then the count");
        spans = ChatDisplay.Spans(h2, compact: true, null);
        Check(spans is { Length: 2 } && spans[1].Argb == ChatRepeats.CountArgb, "the element's colour, then the count's");

        Case("repeats: the setting (rynthchat_settings.json collapseRepeats)");
        string json = System.Text.Json.JsonSerializer.Serialize(new RynthChatSettingsDto(), RynthChatJsonContext.Default.RynthChatSettingsDto);
        Check(!json.Contains("collapseRepeats"), "left out while on (the default)");
        var off = new RynthChatSettingsDto { CollapseRepeats = false };
        json = System.Text.Json.JsonSerializer.Serialize(off, RynthChatJsonContext.Default.RynthChatSettingsDto);
        Check(json.Contains("\"collapseRepeats\":false"), "saved when off");
    }
}

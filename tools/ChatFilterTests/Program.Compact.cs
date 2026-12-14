using RynthCore.Engine.UI.Data;

namespace ChatFilterTests;

// "Compact combat lines" (ChatCompact.cs, 2026-12-11; players on Discord 2026-12-09/10 asked to
// shorten combat output and colour it by element). A display transform only: the line keeps
// the game's text for the rules, and anything that isn't a damage line is left alone.
internal static partial class Program
{
    private const int CombatSelf = 0x16, CombatEnemy = 0x15, Magic = 0x07, Say = 0x02;

    private static void CompactCombatLines()
    {
        Case("compact combat: the game's damage lines shortened");
        ChatCompactLine? c = ChatCompact.Format("You eradicate Ancient Sandshark for 5579 points with Incantation of Nether Bolt.", Magic);
        Check(c?.Text == "→ Ancient Sandshark 5579 (Nether Bolt)", $"outgoing spell: '{c?.Text}'");
        Check(c != null && SpanText(c, 0) == "5579" && SpanText(c, 1) == "Nether Bolt", "the number and the spell are coloured");
        Check(c != null && c.Spans.All(s => s.Argb == ChatCompact.ElementArgb(ChatCompact.Element.Nether)), "in nether's colour");

        c = ChatCompact.Format("Mosswart Worshipper bashes you for 38 points of fire damage!", CombatEnemy);
        Check(c?.Text == "← Mosswart Worshipper 38 fire", $"incoming hit: '{c?.Text}'");
        Check(c != null && c.Spans.Length == 1 && SpanText(c, 0) == "38 fire"
              && c.Spans[0].Argb == ChatCompact.ElementArgb(ChatCompact.Element.Fire), "'38 fire' in fire's colour");

        // Real lines from the logs (the Lines list above): a body part, a critical hit.
        c = ChatCompact.Format("Tusker Guard grazes your foot for 4 points of bludgeoning damage!", CombatEnemy);
        Check(c?.Text == "← Tusker Guard 4 blunt", $"a body part: '{c?.Text}'");
        Check(c != null && c.Spans.Length == 0, "physical damage keeps the line's colour");
        c = ChatCompact.Format("Critical hit! Olthoi Swarm Nymph nicks your head for 21 points of piercing damage!", CombatEnemy);
        Check(c?.Text == "← Olthoi Swarm Nymph 21 pierce crit", $"a critical hit: '{c?.Text}'");

        c = ChatCompact.Format("You slash Drudge Skulker for 1,204 points of electric damage!", CombatSelf);
        Check(c?.Text == "→ Drudge Skulker 1,204 lightning", $"electric is 'lightning', commas kept: '{c?.Text}'");
        c = ChatCompact.Format("Critical hit! You obliterate the Frost Golem for 900 points with Frost Bolt VII. Sneak Attack!", Magic);
        Check(c?.Text == "→ Frost Golem 900 (Frost Bolt VII) crit Sneak Attack!", $"crit, 'the', and the rest kept: '{c?.Text}'");
        Check(c != null && c.Spans[0].Argb == ChatCompact.ElementArgb(ChatCompact.Element.Cold), "Frost Bolt is cold");
        c = ChatCompact.Format("Ancient Sandshark scorches you for 300 points with Incantation of Flame Bolt.", Magic);
        Check(c?.Text == "← Ancient Sandshark 300 (Flame Bolt)", $"incoming spell: '{c?.Text}'");

        Case("compact combat: everything else is left alone");
        foreach (string raw in Lines)
            if (!raw.Contains(" for ", StringComparison.Ordinal))
                Check(ChatCompact.Format(raw, CombatEnemy) == null, $"'{raw}' unchanged");
        Check(ChatCompact.Format("Mosswart Worshipper bashes you for 38 points of fire damage!", Say) == null, "not a combat chat type");
        Check(ChatCompact.Format("Bob says, \"I hit you for 5 points of fire damage!\"", Say) == null, "player speech");
        Check(ChatCompact.Format("You heal yourself for 120 points with Heal Self VII.", Magic) == null, "a heal on yourself");
        Check(ChatCompact.Format("Bob heals you for 80 points with Heal Other VII.", Magic) == null, "someone healing you");
        Check(ChatCompact.Format("You drain 40 points of health from Drudge.", Magic) == null, "a drain");
        Check(ChatCompact.Format("", CombatSelf) == null && ChatCompact.Format(null, CombatSelf) == null, "empty and null");

        Case("compact combat: elements of spells and damage types");
        Check(ChatCompact.ElementOfSpell("Acid Streak VI") == ChatCompact.Element.Acid, "acid");
        Check(ChatCompact.ElementOfSpell("Lightning Volley VII") == ChatCompact.Element.Lightning, "lightning");
        Check(ChatCompact.ElementOfSpell("Shock Wave VII") == ChatCompact.Element.Bludgeon, "Shock Wave is bludgeoning");
        Check(ChatCompact.ElementOfSpell("Whirling Blade VII") == ChatCompact.Element.Slash, "blade");
        Check(ChatCompact.ElementOfSpell("Force Bolt VII") == ChatCompact.Element.Pierce, "force");
        Check(ChatCompact.ElementOfSpell("Incantation of Corrosion") == ChatCompact.Element.Nether, "corrosion is nether");
        Check(ChatCompact.ElementOfDamage("cold") == ChatCompact.Element.Cold && ChatCompact.ElementOfDamage("acid") == ChatCompact.Element.Acid,
              "damage types");
        Check(ChatCompact.ShortSpell("Incantation of Nether Bolt") == "Nether Bolt" && ChatCompact.ShortSpell("Flame Bolt VI") == "Flame Bolt VI",
              "only 'Incantation of' goes");

        Case("compact combat: a display transform (the line's text and the rules are the game's)");
        const string Raw = "You eradicate Ancient Sandshark for 5579 points with Incantation of Nether Bolt.";
        var line = new ChatLine(1, "12:00:00", "Combat", Magic, null, Raw);
        Check(ChatDisplay.Text(line, compact: false) == Raw, "off: the game's line");
        Check(ChatDisplay.Text(line, compact: true) == "→ Ancient Sandshark 5579 (Nether Bolt)", "on: the compact line");
        Check(line.Text == Raw, "ChatLine.Text is unchanged");
        Check(ReferenceEquals(ChatDisplay.CompactOf(line), ChatDisplay.CompactOf(line)), "worked out once per line");
        var hide = new ChatFilterRule { Pattern = "^You eradicate", Action = ChatRuleAction.Hide };
        hide.Recompile();
        var router = new ChatRouter(new[] { hide }, null, "", countHits: false);
        Check(router.Evaluate(line, null).Hidden, "a rule on the game's text still matches the line");
        var plain = new ChatLine(2, "12:00:01", "System", 0x05, null, "Your spell fizzled.");
        Check(ChatDisplay.Text(plain, compact: true) == "Your spell fizzled." && ChatDisplay.CompactOf(plain) == null, "a line with no compact form");

        Case("compact combat: the setting (rynthchat_settings.json compactCombat)");
        var dto = new RynthChatSettingsDto();
        string json = System.Text.Json.JsonSerializer.Serialize(dto, RynthChatJsonContext.Default.RynthChatSettingsDto);
        Check(!json.Contains("compactCombat"), "left out while off");
        dto.CompactCombat = true;
        json = System.Text.Json.JsonSerializer.Serialize(dto, RynthChatJsonContext.Default.RynthChatSettingsDto);
        var back = System.Text.Json.JsonSerializer.Deserialize(json, RynthChatJsonContext.Default.RynthChatSettingsDto);
        Check(json.Contains("\"compactCombat\":true") && back?.CompactCombat == true, "saved and read back");
    }

    private static string SpanText(ChatCompactLine c, int i) =>
        i < c.Spans.Length ? c.Text.Substring(c.Spans[i].Start, c.Spans[i].Length) : "";
}

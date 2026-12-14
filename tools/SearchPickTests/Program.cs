using RynthCore.Engine.UI.Data;

namespace SearchPickTests
{
    internal static class Program
    {
        private static int _fails, _asserts;
        private static void Check(bool cond, string msg)
        {
            _asserts++;
            if (!cond) { _fails++; Console.WriteLine($"  [FAIL] {msg}"); }
        }
        private static void Eq<T>(T got, T want, string msg) => Check(EqualityComparer<T>.Default.Equals(got, want), $"{msg} (got {got}, want {want})");

        private static readonly string[] Navs = { "Aerlinthe loop", "Colier mine", "Direlands", "Graveyard", "mine shaft", "Town run" };

        private static List<int> Matches(string query)
        {
            var m = new List<int>();
            SearchPick.Filter(Navs, query, m);
            return m;
        }

        private static int Main()
        {
            Filtering();
            UpDown();
            EnterAndEscape();
            NewSearchKeepsHighlight();
            TypingThenKeys();
            FacesReadTheKeys();
            Console.WriteLine(_fails == 0 ? $"PASS ({_asserts} checks)" : $"FAIL: {_fails} of {_asserts} checks");
            return _fails == 0 ? 0 : 1;
        }

        private static void Filtering()
        {
            Eq(string.Join(",", Matches("")), "0,1,2,3,4,5", "empty search shows all");
            Eq(string.Join(",", Matches("  MINE ")), "1,4", "case and spaces ignored");
            Eq(Matches("zzz").Count, 0, "nothing matches");
            Check(SearchPick.Matches("anything", "   "), "a blank search matches");
        }

        private static void UpDown()
        {
            var all = Matches("");
            Eq(SearchPick.Move(all, -1, +1), 0, "Down from nothing: first");
            Eq(SearchPick.Move(all, -1, -1), 5, "Up from nothing: last");
            Eq(SearchPick.Move(all, 2, +1), 3, "Down: next");
            Eq(SearchPick.Move(all, 2, -1), 1, "Up: previous");
            Eq(SearchPick.Move(all, 5, +1), 5, "Down at the last stays");
            Eq(SearchPick.Move(all, 0, -1), 0, "Up at the first stays");

            var mine = Matches("mine");   // 1, 4
            Eq(SearchPick.Move(mine, 1, +1), 4, "Down skips hidden entries");
            Eq(SearchPick.Move(mine, 4, -1), 1, "Up skips hidden entries");
            Eq(SearchPick.Move(mine, 3, +1), 1, "a hidden highlight: Down goes to the first match");
            Eq(SearchPick.Move(mine, 3, -1), 4, "a hidden highlight: Up goes to the last match");
            Eq(SearchPick.Move(new List<int>(), 0, +1), -1, "no matches: no highlight");
        }

        private static void EnterAndEscape()
        {
            var mine = Matches("mine");
            Eq(SearchPick.EnterPick(mine, 4), 4, "Enter picks the highlight");
            Eq(SearchPick.EnterPick(mine, -1), 1, "Enter with nothing lit picks the first match");
            Eq(SearchPick.EnterPick(mine, 2), 1, "Enter with a hidden highlight picks the first match");
            Eq(SearchPick.EnterPick(new List<int>(), 0), -1, "Enter with no match picks nothing");

            var esc = SearchPick.Apply(SearchKey.Escape, mine, 4);
            Check(esc.Close && esc.Pick == -1, "Escape closes and picks nothing");
            var enter = SearchPick.Apply(SearchKey.Enter, mine, 4);
            Check(!enter.Close && enter.Pick == 4, "Enter picks");
            var down = SearchPick.Apply(SearchKey.Down, mine, 1);
            Check(down.Highlight == 4 && down.Pick == -1 && !down.Close, "Down moves only");
            var none = SearchPick.Apply(SearchKey.None, mine, 1);
            Check(none.Highlight == 1 && none.Pick == -1 && !none.Close, "no key: nothing changes");
        }

        private static void NewSearchKeepsHighlight()
        {
            Eq(SearchPick.Keep(Matches("mine"), 4), 4, "still a match: kept");
            Eq(SearchPick.Keep(Matches("mine"), 2), 1, "no longer a match: the first match");
            Eq(SearchPick.Keep(Matches("mine"), -1), 1, "nothing lit: the first match (what Enter picks)");
            Eq(SearchPick.Keep(Matches("zzz"), 4), -1, "no match: nothing lit");
        }

        // The way a face uses it: open on the loaded nav, type, arrow, Enter.
        private static void TypingThenKeys()
        {
            int hl = 3;                                    // opened on "Graveyard"
            var m = Matches("r");                          // Aerlinthe, Colier, Direlands, Graveyard, Town run
            hl = SearchPick.Keep(m, hl);
            Eq(hl, 3, "typing 'r' keeps Graveyard lit");
            hl = SearchPick.Apply(SearchKey.Down, m, hl).Highlight;
            Eq(hl, 5, "Down -> Town run (mine shaft hidden)");
            m = Matches("ra");                             // Graveyard only
            hl = SearchPick.Keep(m, hl);
            Eq(hl, 3, "typing 'ra' -> Graveyard, the only match");
            Eq(SearchPick.Apply(SearchKey.Enter, m, hl).Pick, 3, "Enter loads Graveyard");
        }

        // Each searchable dropdown reads the keys (FaceKit.ReadSearchKey) and acts through SearchPick.Apply.
        private static void FacesReadTheKeys()
        {
            string root = FindRoot();
            foreach (string face in new[] { "NavFace.cs", "FaceKit.cs", "SettingsRows.cs" })
            {
                string text = File.ReadAllText(Path.Combine(root, "src", "RynthCore.Engine", "ImGui", "Panels", face));
                Check(text.Contains("ReadSearchKey()"), $"{face} reads the search keys");
                Check(text.Contains("SearchPick.Apply("), $"{face} acts through SearchPick.Apply");
            }
        }

        private static string FindRoot()
        {
            string? d = AppContext.BaseDirectory;
            while (d != null && !File.Exists(Path.Combine(d, "src", "RynthCore.Engine", "RynthCore.Engine.csproj")))
                d = Path.GetDirectoryName(d);
            return d ?? throw new InvalidOperationException("RynthCore root not found");
        }
    }
}

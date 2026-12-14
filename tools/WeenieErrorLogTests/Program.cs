using RynthCore.Engine.Compatibility;

namespace WeenieErrorLogTests;

internal static class Program
{
    private static int _checks, _failed;
    private static string _case = "";
    private const uint WeenieError = 0x028A, ItemRefusal = 0x00A0;

    private static int Main()
    {
        Run("the first 25 refusals are all logged", FirstLinesFree);
        Run("after 25: one line per 10 s, saying how many were left out", QuietAfter);
        Run("after 25: item refusals (InventoryServerSaveFailed) are logged one per second", ItemRefusalsAlways);
        Console.WriteLine($"{_checks} check(s), {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        _case = name;
        int before = _failed;
        try { test(); }
        catch (Exception ex) { Fail($"threw {ex.GetType().Name}: {ex.Message}"); }
        Console.WriteLine($"[{(_failed == before ? "PASS" : "FAIL")}]  {name}");
    }

    private static void Check(bool ok, string what) { _checks++; if (!ok) Fail(what); }
    private static void Fail(string what) { _failed++; Console.WriteLine($"   FAIL {_case}: {what}"); }

    private static WeenieErrorLogGate Spent(long t)
    {
        var g = new WeenieErrorLogGate();
        for (int i = 0; i < WeenieErrorLogGate.FreeLines; i++) g.ShouldLog(WeenieError, t, out _);
        return g;
    }

    private static void FirstLinesFree()
    {
        var g = new WeenieErrorLogGate();
        int logged = 0;
        for (int i = 0; i < WeenieErrorLogGate.FreeLines; i++)
            if (g.ShouldLog(WeenieError, 1000, out int skipped) && skipped == 0) logged++;
        Check(logged == WeenieErrorLogGate.FreeLines, $"all 25 at the same moment logged (got {logged})");
    }

    private static void QuietAfter()
    {
        var g = Spent(1000);
        Check(!g.ShouldLog(WeenieError, 1000, out _), "the 26th at once: left out");
        Check(!g.ShouldLog(WeenieError, 1000 + WeenieErrorLogGate.QuietMs - 1, out _), "1 ms short of 10 s: left out");
        Check(g.ShouldLog(WeenieError, 1000 + WeenieErrorLogGate.QuietMs, out int skipped), "10 s on: logged");
        Check(skipped == 2, $"saying 2 were left out (got {skipped})");
        Check(!g.ShouldLog(WeenieError, 1000 + WeenieErrorLogGate.QuietMs + 5, out _), "right after: left out again");
        Check(g.ShouldLog(WeenieError, 1_000_000, out int s2) && s2 == 1, "much later: logged, 1 left out");
    }

    private static void ItemRefusalsAlways()
    {
        var g = Spent(1000);
        Check(g.ShouldLog(ItemRefusal, 1000, out _), "an item refusal at once: logged");
        Check(!g.ShouldLog(ItemRefusal, 1500, out _), "another half a second later: left out");
        Check(!g.ShouldLog(WeenieError, 1600, out _), "a plain refusal right after: left out");
        Check(g.ShouldLog(ItemRefusal, 2000, out int skipped) && skipped == 2, "an item refusal a second on: logged, saying 2 were left out");
    }
}

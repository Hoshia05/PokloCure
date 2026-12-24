using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class LabLogicTests
{
    static BenchPoint P(string w, double crowd, double boss, int level = 1) =>
        new() { Weapon = w, Level = level, CrowdDps = crowd, BossDps = boss };

    [Test]
    public void Median_OddAndEven()
    {
        Assert.AreEqual(2, LabLogic.Median(new double[] { 3, 1, 2 }));
        Assert.AreEqual(2.5, LabLogic.Median(new double[] { 4, 1, 2, 3 }));
    }

    [Test]
    public void Flags_NeedBothScenarios_AndAreJudgedPerLevel()
    {
        var flags = LabLogic.Flags(new List<BenchPoint>
        {
            P("a", 100, 100), P("b", 100, 100), P("c", 100, 100),
            P("weak", 49, 49), P("zero", 0, 0), P("strong", 201, 201),
            P("specialist", 500, 10), P("halfExactly", 50, 50), P("doubleExactly", 200, 200),
            P("a", 10, 10, 3), P("b", 10, 10, 3), P("weak", 100, 100, 3)
        });
        Assert.AreEqual(LabLogic.Weak, flags[("weak", 1)]);
        Assert.AreEqual(LabLogic.Weak, flags[("zero", 1)]);
        Assert.AreEqual(LabLogic.Strong, flags[("strong", 1)]);
        Assert.AreEqual(LabLogic.CrowdSpecialist, flags[("specialist", 1)]);
        Assert.IsFalse(flags.ContainsKey(("halfExactly", 1)));
        Assert.IsFalse(flags.ContainsKey(("doubleExactly", 1)));
        Assert.AreEqual(LabLogic.Strong, flags[("weak", 3)]);
    }

    [Test]
    public void Flags_StrongInOneScenarioAndWeakInTheOther_IsASpecialist()
    {
        var flags = LabLogic.Flags(new List<BenchPoint>
        {
            P("a", 100, 100), P("b", 100, 100), P("c", 100, 100), P("d", 100, 100),
            P("crowdOnly", 500, 10), P("bossOnly", 10, 500)
        });
        Assert.AreEqual(LabLogic.CrowdSpecialist, flags[("crowdOnly", 1)]);
        Assert.AreEqual(LabLogic.BossSpecialist, flags[("bossOnly", 1)]);
    }

    [Test]
    public void RelativeChange_AZeroBaselineCannotBeCompared()
    {
        Assert.AreEqual(0.1, LabLogic.RelativeChange(100, 110).Value, 1e-9);
        Assert.IsNull(LabLogic.RelativeChange(0, 0));
        Assert.IsNull(LabLogic.RelativeChange(0, 5));
    }

    [Test]
    public void Wasted_IsAnyHitOnAnEnemyAlreadyNearlyDead()
    {
        Assert.IsTrue(LabLogic.IsWasted(3f, 13f));
        Assert.IsFalse(LabLogic.IsWasted(13f, 13f), "a one-shot of a healthy enemy is not wasted");
        Assert.IsFalse(LabLogic.IsWasted(25f, 100f));
    }

    [Test]
    public void Resume_RefusesAFinishedRunMadeWithOtherSettings()
    {
        LabLogic.CheckSameSettings("r1", "step=0.1 code=abc", "step=0.1 code=abc");
        var error = Assert.Throws<System.InvalidOperationException>(
            () => LabLogic.CheckSameSettings("r1", "step=0.1 code=abc", "step=0.05 code=abc"));
        StringAssert.Contains("r1", error.Message);
        Assert.Throws<System.InvalidOperationException>(() => LabLogic.CheckSameSettings("r1", null, "step=0.05 code=abc"));
    }

    static RunTrace Run(string bot, float end, bool died, params float[] damage) =>
        new() { Bot = bot, EndTime = end, Died = died, DamagePerWindow = damage.ToList() };

    [Test]
    public void Jump_ByDeaths_NeedsAQuarterOfTheLivingRunsOfBothBots()
    {
        var runs = new List<RunTrace>
        {
            Run("A", 10, true), Run("A", 45, true), Run("A", 100, false), Run("A", 100, false), Run("A", 100, false),
            Run("B", 40, true), Run("B", 100, false), Run("B", 100, false), Run("B", 100, false),
        };
        var jumps = LabLogic.DifficultyJumps(runs);
        // window 1 (30-60 s): A loses 1 of 4 living, B 1 of 4. Window 0: only A loses (1 of 5).
        Assert.AreEqual(new[] { 1 }, jumps.Where(j => j.Deaths).Select(j => j.Window).ToArray());
        Assert.AreEqual(4, jumps.Single(j => j.Window == 1).FewestAlive);
    }

    [Test]
    public void Jump_ByDamage_NeedsDoublingForBothBots()
    {
        var runs = new List<RunTrace>
        {
            Run("A", 120, false, 10, 10, 25, 30), Run("B", 120, false, 10, 20, 40, 41),
        };
        // window 1: only B doubles. window 2: both double. A window after zero damage is not a doubling.
        Assert.AreEqual(new[] { 2 }, LabLogic.DifficultyJumps(runs).Where(j => j.Damage).Select(j => j.Window).ToArray());
        var fromZero = new List<RunTrace> { Run("A", 60, false, 0, 5), Run("B", 60, false, 0, 5) };
        Assert.IsEmpty(LabLogic.DifficultyJumps(fromZero));
    }

    [Test]
    public void Jump_IgnoresWindowsWhereABotHasNoLivingRun()
    {
        var runs = new List<RunTrace> { Run("A", 20, true, 5), Run("B", 100, false, 5, 50, 5, 5) };
        Assert.IsEmpty(LabLogic.DifficultyJumps(runs).Where(j => j.Window > 0));
    }

    [Test]
    public void ChooseStep_LargestWithinFivePercentForEveryWeapon_ElseBaseline()
    {
        var baseline = new Dictionary<string, double> { { "a", 100 }, { "b", 50 } };
        var table = new Dictionary<float, Dictionary<string, double>>
        {
            { 0.01f, baseline },
            { 0.02f, new() { { "a", 104 }, { "b", 48 } } },
            { 0.05f, new() { { "a", 96 }, { "b", 52 } } },
            { 0.1f, new() { { "a", 100 }, { "b", 40 } } },
        };
        Assert.AreEqual(0.05f, LabLogic.ChooseStep(table, 0.01f));
        table[0.02f]["a"] = 150; table[0.05f]["a"] = 150;
        Assert.AreEqual(0.01f, LabLogic.ChooseStep(table, 0.01f));
    }

    [Test]
    public void Pending_SkipsFinishedRuns_SplitsShards_AndStopsBetweenRuns()
    {
        var jobs = new[] { "r0", "r1", "r2", "r3", "r4", "r5" };
        var done = new HashSet<string> { "r0", "r3" };
        bool stop = false;
        Assert.AreEqual(new[] { "r2", "r4" }, LabLogic.Pending(jobs, 0, 2, done.Contains, () => stop).ToArray());
        Assert.AreEqual(new[] { "r1", "r5" }, LabLogic.Pending(jobs, 1, 2, done.Contains, () => stop).ToArray());

        var ran = new List<string>();
        foreach (string job in LabLogic.Pending(jobs, 0, 1, done.Contains, () => stop))
        {
            ran.Add(job);
            done.Add(job);
            stop = ran.Count == 2;
        }
        Assert.AreEqual(new[] { "r1", "r2" }, ran);
        stop = false;
        Assert.AreEqual(new[] { "r4", "r5" }, LabLogic.Pending(jobs, 0, 1, done.Contains, () => stop).ToArray());
    }

    static string Feed(StuckDetector d, int frames, System.Func<int, float> elapsed, string window = null, float scale = 1f, System.Func<int, int> level = null)
    {
        string result = null;
        for (int i = 0; i < frames && result == null; i++)
            result = d.Feed(elapsed(i), window, scale, level?.Invoke(i) ?? 1);
        return result;
    }

    [Test]
    public void Stuck_ClockStandingStillForTenSecondsOfFrames()
    {
        Assert.IsNull(Feed(new StuckDetector(0.1f), 500, i => i * 0.1f));
        Assert.IsNull(Feed(new StuckDetector(0.1f), 100, _ => 5f));
        StringAssert.Contains("clock", Feed(new StuckDetector(0.1f), 102, _ => 5f));
        Assert.IsNull(Feed(new StuckDetector(0.05f), 150, _ => 5f));
    }

    [Test]
    public void Stuck_PausedWithNoWindow()
    {
        StringAssert.Contains("paused", Feed(new StuckDetector(0.1f), 3, i => i, null, 0f));
        Assert.IsNull(Feed(new StuckDetector(0.1f), 1, i => i, null, 0f));
    }

    [Test]
    public void Stuck_LevelUpWindowThatNeverCloses_ButNotAChainOfLevelUps()
    {
        StringAssert.Contains("levelup", Feed(new StuckDetector(0.1f), 60, _ => 5f, "levelup", 0f));
        Assert.IsNull(Feed(new StuckDetector(0.1f), 200, _ => 5f, "levelup", 0f, i => i / 10));
    }
}

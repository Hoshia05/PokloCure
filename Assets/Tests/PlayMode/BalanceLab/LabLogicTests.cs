using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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

    [Test]
    public void SourceLabel_OnlyOnePossibleSourceIsCertain()
    {
        Assert.AreEqual(("Monkey", true), LabLogic.SourceLabel(new[] { "Monkey", "Monkey" }, false, true));
        Assert.AreEqual(("unsure: MeleeDongja or Monkey", false), LabLogic.SourceLabel(new[] { "Monkey", "MeleeDongja" }, false, true));
        Assert.AreEqual(("unsure: unknown", false), LabLogic.SourceLabel(new string[0], false, true));
        Assert.AreEqual(("unsure: unknown (projectile)", false), LabLogic.SourceLabel(new[] { "unknown" }, true, true),
            "a sole unknown candidate names no source");
        Assert.AreEqual(("NinjaDongja (projectile)", true), LabLogic.SourceLabel(new[] { "NinjaDongja" }, true, true));
        // The shot that hit could not be picked out, so even a single candidate is not certain.
        Assert.AreEqual(("unsure: NinjaDongja (projectile)", false), LabLogic.SourceLabel(new[] { "NinjaDongja" }, true, false));
    }

    static List<BenchPoint> Seed(double crowd, double boss) =>
        new() { P("a", 30, 25), P("b", 30, 25), P("c", 30, 25), P("x", crowd, boss) };

    [Test]
    public void SeedFlags_HoldOnlyIfEverySeedAgrees()
    {
        var weak = LabLogic.FlagsOverSeeds(new[] { Seed(5.7, 2.9), Seed(5.6, 2.9), Seed(5.8, 2.8) });
        Assert.AreEqual(LabLogic.Weak, weak[("x", 1)], "the zero-multiplier numbers under the half-of-median rule");
        Assert.IsFalse(weak.ContainsKey(("a", 1)));
        var mixed = LabLogic.FlagsOverSeeds(new[] { Seed(5, 5), Seed(5, 5), Seed(20, 5) });
        Assert.AreEqual(LabLogic.Unclear, mixed[("x", 1)]);
    }

    [Test]
    public void ZeroControl_SameBossHitsAndTheGamesMinimumDamagePerHit()
    {
        Assert.IsNull(LabLogic.ZeroProblem(true, 152, 152, 172.7));
        Assert.IsNull(LabLogic.ZeroProblem(false, 300, 304, 344));
        StringAssert.Contains("hits", LabLogic.ZeroProblem(true, 152, 151, 170));
        StringAssert.Contains("per hit", LabLogic.ZeroProblem(true, 152, 152, 152));
        StringAssert.Contains("per hit", LabLogic.ZeroProblem(false, 300, 304, 400));
        StringAssert.Contains("hits", LabLogic.ZeroProblem(true, 152, 0, 0));
    }

    [Test]
    public void ReportInput_StopsOnMissingExtraOrDifferentRuns()
    {
        var wanted = new Dictionary<string, string> { ["a"] = "code=1", ["b"] = "code=1" };
        Assert.IsEmpty(LabLogic.InputProblems(wanted, new Dictionary<string, string>(wanted)));
        var actual = new Dictionary<string, string> { ["a"] = "code=2", ["c"] = "code=1" };
        var problems = string.Join("; ", LabLogic.InputProblems(wanted, actual));
        StringAssert.Contains("missing b", problems);
        StringAssert.Contains("not part of the plan: c", problems);
        StringAssert.Contains("other settings or commit: a", problems);
    }

    [Test]
    public void NetHpLost_NeverMoreThanWasLeft_AndNeverNegative()
    {
        Assert.AreEqual(10f, LabLogic.NetHpLost(60f, 50f));
        Assert.AreEqual(5f, LabLogic.NetHpLost(5f, -20f));
        Assert.AreEqual(0f, LabLogic.NetHpLost(40f, 60f));
    }

    // Two plans in one results folder, each read on its own; a missing run or another commit stops the report.
    [Test]
    public void Report_ReadsEachPlanSeparately_AndStopsOnBadInput()
    {
        string folder = Path.Combine(Path.GetTempPath(), "lab-report-" + Guid.NewGuid().ToString("N"));
        var lab = new BalanceLab();
        try
        {
            foreach (var (plan, seeds, damage) in new[] { ("known", 3, 600), ("step", 3, 60000) })
                foreach (var run in lab.Expected(plan, seeds, 0.0166667f, "abc"))
                {
                    string dir = Path.Combine(folder, "runs", run.Key);
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "settings.txt"), run.Value);
                    string Field(string name) => Regex.Match(run.Value, " " + name + "=(\\S*)").Groups[1].Value;
                    File.WriteAllText(Path.Combine(dir, "bench.csv"),
                        "plan,kind,weapon,level,scenario,variant,step,seed,enemies,damage,dps,kills,hits,wasted_hits,enemies_supplied,enemy_at_player_share,wall_seconds,held\n" +
                        $"{plan},bench,{Field("weapon")},3,{Field("scenario")},{Field("variant")},{Field("step")},{Field("seed")},100,{damage},{damage / 60},1,100,0,100,0,1,{Field("weapon")}\n");
                }
            lab.Report(folder, "abc");
            string tables = File.ReadAllText(Path.Combine(folder, "tables.md"));
            StringAssert.Contains("| base | crowd | 10.0 |", tables, "the step plan's rows must not enter the known-answer table");
            Assert.IsTrue(File.Exists(Path.Combine(folder, "known-bench.csv")));
            Assert.IsTrue(File.Exists(Path.Combine(folder, "step-bench.csv")));

            Assert.Throws<InvalidOperationException>(() => lab.Report(folder, "other"));
            Directory.Delete(Directory.GetDirectories(Path.Combine(folder, "runs"), "known-*")[0], true);
            var missing = Assert.Throws<InvalidOperationException>(() => lab.Report(folder, "abc"));
            StringAssert.Contains("missing", missing.Message);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    // A results folder whose every run holds exactly the rows its job asks for.
    static void Fake(BalanceLab lab, string folder, string plan, int seeds, Func<string, string, double> dps = null)
    {
        foreach (var run in lab.Expected(plan, seeds, 0.0166667f, "abc"))
        {
            string dir = Path.Combine(folder, "runs", run.Key);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "settings.txt"), run.Value);
            string Field(string name) => Regex.Match(run.Value, " " + name + "=(\\S*)").Groups[1].Value;
            void Write(string file, params string[] lines) => File.WriteAllLines(Path.Combine(dir, file), lines);
            if (Field("kind") != "full")
            {
                double value = dps?.Invoke(Field("variant"), Field("weapon")) ?? 10;
                Write("bench.csv", "plan,kind,weapon,level,scenario,variant,step,seed,enemies,damage,dps,kills,hits,wasted_hits,enemies_supplied,enemy_at_player_share,wall_seconds,held",
                    $"{plan},{Field("kind")},{Field("weapon")},{(Field("level") == "0" ? "max" : Field("level"))},{Field("scenario")}," +
                    $"{Field("variant")},{Field("step")},{Field("seed")},100,{value * 60},{value},1,100,0,100,0,1,{Field("weapon")}");
                continue;
            }
            string who = $"{Field("character")},{Field("bot")},{Field("seed")}";
            Write("run.csv", "character,bot,seed,step,ending,end_time,last_hit_by,last_hit_certain,level,level_ups,boxes,kills,net_hp_lost,stuck_reason,stuck_time,errors,wall_seconds",
                $"{who},{Field("step")},death,45,Monkey,certain,3,2,0,5,50,,,0,2");
            Write("windows.csv", "character,bot,seed,window_start,net_hp_lost,enemies_at_end,enemies_mean", $"{who},0,20,10,10", $"{who},30,30,20,15");
            Write("items.csv", "character,bot,seed,time,item,level", $"{who},0,FlailSO,1");
            Write("damage.csv", "character,bot,seed,source,damage,hits,kills", $"{who},FlailSO,100,10,5");
            Write("bosses.csv", "character,bot,seed,boss,spawned,killed");
            Write("arrivals.csv", "character,bot,seed,enemy,first_seen", $"{who},Monkey,1");
            Write("errors.csv", "character,bot,seed,time,error");
        }
    }

    static void InFolder(Action<BalanceLab, string> test)
    {
        string folder = Path.Combine(Path.GetTempPath(), "lab-rows-" + Guid.NewGuid().ToString("N"));
        try { test(new BalanceLab(), folder); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    // Changes one file of the first run, expects no report, and puts the file back.
    static void Refused(BalanceLab lab, string folder, string prefix, string file, Func<List<string>, IEnumerable<string>> change, string why)
    {
        string path = Path.Combine(Directory.GetDirectories(Path.Combine(folder, "runs"), prefix + "*")[0], file);
        string[] good = File.ReadAllLines(path);
        File.WriteAllLines(path, change(good.ToList()).ToArray());
        var error = Assert.Throws<InvalidOperationException>(() => lab.Report(folder, "abc"), why);
        StringAssert.Contains(file, error.Message, why);
        File.WriteAllLines(path, good);
    }

    static IEnumerable<string> Doubled(List<string> lines) => lines.Append(lines.Last());
    static IEnumerable<string> Dropped(List<string> lines) => lines.Take(lines.Count - 1);
    static Func<List<string>, IEnumerable<string>> Cell(int column, string value) => lines =>
    {
        var cells = lines[1].Split(',');
        cells[column] = value;
        lines[1] = string.Join(",", cells);
        return lines;
    };

    [Test]
    public void Report_RefusesBadBenchRows() => InFolder((lab, folder) =>
    {
        Fake(lab, folder, "known", 3);
        lab.Report(folder, "abc");
        Refused(lab, folder, "known-", "bench.csv", Doubled, "a doubled row");
        Refused(lab, folder, "known-", "bench.csv", Dropped, "a missing row leaves an empty file");
        Refused(lab, folder, "known-", "bench.csv", Cell(7, "9"), "a row with another seed");
        Refused(lab, folder, "known-", "bench.csv", Cell(2, "FlailSO"), "a row of another weapon");
        lab.Report(folder, "abc");
    });

    [Test]
    public void Report_RefusesBadRunRows() => InFolder((lab, folder) =>
    {
        Fake(lab, folder, "pilot", 1);
        lab.Report(folder, "abc");
        Refused(lab, folder, "full-", "run.csv", Doubled, "a doubled run row");
        Refused(lab, folder, "full-", "run.csv", Dropped, "a missing run row");
        Refused(lab, folder, "full-", "run.csv", Cell(2, "9"), "a run row with another seed");
        foreach (string file in new[] { "windows.csv", "items.csv", "arrivals.csv" })
        {
            Refused(lab, folder, "full-", file, Doubled, "a doubled row");
            Refused(lab, folder, "full-", file, Cell(2, "9"), "a row of an unknown run");
            Refused(lab, folder, "full-", file, _ => new string[0], "an empty file");
        }
        Refused(lab, folder, "full-", "bosses.csv", l => l.Append("YeomRock,A,9,Boss3,300,"), "a boss row of an unknown run");
        Refused(lab, folder, "full-", "bosses.csv", l => l.Append("BlueTiger,A,1,Boss3,300,").Append("BlueTiger,A,1,Boss3,300,"), "a doubled boss row");
        lab.Report(folder, "abc");
    });

    [Test]
    public void Report_PutsTheZeroCaseIntoTheLevel3Comparison() => InFolder((lab, folder) =>
    {
        Fake(lab, folder, "bench", 3, (variant, weapon) => 30);
        Fake(lab, folder, "known", 3, (variant, weapon) => variant == "zero" ? 5 : 30);
        string Tables()
        {
            lab.Report(folder, "abc");
            return File.ReadAllText(Path.Combine(folder, "tables.md"));
        }
        string tables = Tables();
        StringAssert.Contains("Zero case in the level-3 comparison: probably too weak", tables);
        StringAssert.DoesNotContain("check failed", tables);
        StringAssert.IsMatch("\\| YeomRockGunSO \\| 3 \\|[^\n]*\\| - \\|", tables, "the real weapon keeps its own numbers and flag");

        Fake(lab, folder, "known", 3, (variant, weapon) => 30);
        StringAssert.Contains("check failed", Tables());
    });

    static Func<List<string>, IEnumerable<string>> SwapHeaders(int a, int b) => lines =>
    {
        var head = lines[0].Split(',');
        (head[a], head[b]) = (head[b], head[a]);
        lines[0] = string.Join(",", head);
        return lines;
    };

    static Func<List<string>, IEnumerable<string>> DropColumn(int index) => lines =>
        lines.Select(l =>
        {
            var cells = l.Split(',').ToList();
            cells.RemoveAt(index);
            return string.Join(",", cells);
        });

    static Func<List<string>, IEnumerable<string>> DuplicateHeader(int index) => lines =>
    {
        var head = lines[0].Split(',').ToList();
        head[head.Count - 1] = head[index];
        lines[0] = string.Join(",", head);
        return lines;
    };

    [Test]
    public void Report_RefusesBadCsvHeaders() => InFolder((lab, folder) =>
    {
        Fake(lab, folder, "known", 3);
        lab.Report(folder, "abc");
        Refused(lab, folder, "known-", "bench.csv", SwapHeaders(9, 10), "swapped headers in bench.csv");
        Refused(lab, folder, "known-", "bench.csv", DropColumn(13), "missing column in bench.csv");
        Refused(lab, folder, "known-", "bench.csv", DuplicateHeader(9), "duplicate header in bench.csv");
        lab.Report(folder, "abc");

        Fake(lab, folder, "pilot", 1);
        lab.Report(folder, "abc");
        Refused(lab, folder, "full-", "run.csv", SwapHeaders(4, 5), "swapped headers in run.csv");
        Refused(lab, folder, "full-", "run.csv", DropColumn(16), "missing column in run.csv");
        Refused(lab, folder, "full-", "windows.csv", SwapHeaders(5, 6), "swapped headers in windows.csv");
        lab.Report(folder, "abc");
    });

    [Test]
    public void Report_ReportsMissingBenchOrFullPart() => InFolder((lab, folder) =>
    {
        Fake(lab, folder, "known", 3);
        lab.Report(folder, "abc");
        string tables = File.ReadAllText(Path.Combine(folder, "tables.md"));
        StringAssert.Contains("Missing part", tables, "missing bench/full must not be silently omitted");
        StringAssert.Contains("bench", tables);
        StringAssert.Contains("full", tables);
        var missingBench = Assert.Throws<InvalidOperationException>(() => lab.Report(folder, "abc", new[] { "bench" }));
        StringAssert.Contains("bench", missingBench.Message);
        StringAssert.Contains("missing", missingBench.Message);
        var missingFull = Assert.Throws<InvalidOperationException>(() => lab.Report(folder, "abc", new[] { "full" }));
        StringAssert.Contains("full", missingFull.Message);
        StringAssert.Contains("missing", missingFull.Message);
    });
}

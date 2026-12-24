using System;
using System.Collections.Generic;
using System.Linq;

public struct BenchPoint { public string Weapon; public int Level; public double CrowdDps, BossDps; }
public class RunTrace
{
    public string Bot;
    public float EndTime;
    public bool Died;
    public List<float> DamagePerWindow = new();
}
public struct Jump { public int Window; public bool Deaths, Damage; public int FewestAlive; }

public static class LabLogic
{
    public const string Weak = "probably too weak", Strong = "probably too strong";
    public const string CrowdSpecialist = "specialist: crowds", BossSpecialist = "specialist: boss";

    // Null when the baseline is zero: such a pair proves nothing about equal damage.
    public static double? RelativeChange(double baseline, double value) =>
        baseline == 0 ? null : (value - baseline) / baseline;

    // A hit is wasted if the enemy already had less than a quarter of its full HP, whether or not it killed.
    public static bool IsWasted(float hpBefore, float maxHp) => hpBefore < maxHp * 0.25f;

    // A finished run is only skipped if it was made with the same settings and code.
    public static void CheckSameSettings(string run, string saved, string wanted)
    {
        if (saved != wanted)
            throw new InvalidOperationException($"Finished run {run} was made with other settings. Saved: {saved ?? "none"}. Wanted: {wanted}. Use another results folder.");
    }

    public const string Unclear = "unclear";

    // Only one possible source may be named as fact. hitterKnown: the thing that hit is surely among the candidates.
    public static (string source, bool certain) SourceLabel(IEnumerable<string> candidates, bool projectile, bool hitterKnown)
    {
        var names = candidates.Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        bool certain = hitterKnown && names.Count == 1 && names[0] != "unknown";
        string who = (names.Count == 0 ? "unknown" : string.Join(" or ", names)) + (projectile ? " (projectile)" : "");
        return (certain ? who : "unsure: " + who, certain);
    }

    // A flag counts only if every seed gives it by itself; otherwise the weapon is "unclear".
    public static Dictionary<(string weapon, int level), string> FlagsOverSeeds(IEnumerable<IList<BenchPoint>> seeds)
    {
        var bySeed = seeds.Select(Flags).ToList();
        var result = new Dictionary<(string weapon, int level), string>();
        foreach (var key in bySeed.SelectMany(f => f.Keys).Distinct().ToList())
        {
            var found = bySeed.Select(f => f.TryGetValue(key, out string flag) ? flag : null).Distinct().ToList();
            result[key] = found.Count == 1 ? found[0] : Unclear;
        }
        return result;
    }

    // A damage multiplier of 0 cannot give 0 damage in this game: DamageVariance leaves 1 or 2 per hit,
    // 1.125 on average. So: the normal case's hits (exactly, on the boss) and that damage per hit, within 5%.
    public static string ZeroProblem(bool boss, int normalHits, int zeroHits, double zeroDamage)
    {
        if (zeroHits == 0 || (boss && zeroHits != normalHits))
            return $"{zeroHits} hits against {normalHits} in the normal case";
        double perHit = zeroDamage / zeroHits;
        return Math.Abs(perHit - 1.125) > 1.125 * 0.05 ? $"{perHit:F3} damage per hit, not 1.125" : null;
    }

    // The report reads only a complete plan made by one code version.
    public static List<string> InputProblems(IDictionary<string, string> wanted, IDictionary<string, string> actual)
    {
        var problems = wanted.Keys.Where(id => !actual.ContainsKey(id)).Select(id => "missing " + id).ToList();
        problems.AddRange(actual.Keys.Where(id => !wanted.ContainsKey(id)).Select(id => "not part of the plan: " + id));
        problems.AddRange(actual.Keys.Where(id => wanted.TryGetValue(id, out string w) && w != actual[id])
            .Select(id => "other settings or commit: " + id));
        return problems;
    }

    // What a health bar shows: healing in the same frame hides damage.
    public static float NetHpLost(float before, float after) => Math.Clamp(before - after, 0f, Math.Max(0f, before));

    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return 0;
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    // Under half the median of its level in BOTH scenarios: weak. Over double in both: strong.
    // A weapon that deals nothing anywhere is weak even if the median is zero.
    public static Dictionary<(string weapon, int level), string> Flags(IList<BenchPoint> points)
    {
        var flags = new Dictionary<(string weapon, int level), string>();
        foreach (var level in points.GroupBy(p => p.Level))
        {
            double crowd = Median(level.Select(p => p.CrowdDps)), boss = Median(level.Select(p => p.BossDps));
            foreach (BenchPoint p in level)
            {
                bool zero = p.CrowdDps <= 0 && p.BossDps <= 0;
                bool lowCrowd = p.CrowdDps < crowd / 2, lowBoss = p.BossDps < boss / 2;
                bool highCrowd = p.CrowdDps > crowd * 2, highBoss = p.BossDps > boss * 2;
                if (zero || (lowCrowd && lowBoss)) flags[(p.Weapon, p.Level)] = Weak;
                else if (highCrowd && highBoss) flags[(p.Weapon, p.Level)] = Strong;
                else if (highCrowd && lowBoss) flags[(p.Weapon, p.Level)] = CrowdSpecialist;
                else if (highBoss && lowCrowd) flags[(p.Weapon, p.Level)] = BossSpecialist;
            }
        }
        return flags;
    }

    // A window where, for BOTH bots, at least a quarter of the runs alive at its start die in it,
    // or the mean damage taken per living run at least doubles against the window before.
    public static List<Jump> DifficultyJumps(IList<RunTrace> runs, float window = 30f)
    {
        var jumps = new List<Jump>();
        var bots = runs.GroupBy(r => r.Bot).Select(g => g.ToList()).ToList();
        if (bots.Count == 0) return jumps;
        // Windows run to the last recorded damage or the last death, whichever is later.
        int count = runs.Max(r => Math.Max(r.DamagePerWindow.Count, (int)Math.Ceiling(r.EndTime / window)));

        for (int w = 0; w < count; w++)
        {
            bool deaths = true, damage = w > 0;
            int fewest = int.MaxValue;
            foreach (var bot in bots)
            {
                float start = w * window;
                var alive = bot.Where(r => r.EndTime > start).ToList();
                fewest = Math.Min(fewest, alive.Count);
                if (alive.Count == 0) { deaths = damage = false; break; }
                int died = alive.Count(r => r.Died && r.EndTime <= start + window);
                deaths &= died * 4 >= alive.Count;
                if (!damage) continue;
                // Both windows are compared over the runs that reached this one.
                double now = alive.Average(r => At(r, w)), before = alive.Average(r => At(r, w - 1));
                damage = before > 0 && now >= before * 2;
            }
            if (deaths || damage) jumps.Add(new Jump { Window = w, Deaths = deaths, Damage = damage, FewestAlive = fewest });
        }
        return jumps;
    }

    static double At(RunTrace run, int window) => window < run.DamagePerWindow.Count ? run.DamagePerWindow[window] : 0;

    // The largest step whose damage is within tolerance of the baseline step for every weapon.
    public static float ChooseStep(IDictionary<float, Dictionary<string, double>> damageByStep, float baseline, double tolerance = 0.05)
    {
        var reference = damageByStep[baseline];
        foreach (float step in damageByStep.Keys.Where(s => s > baseline).OrderByDescending(s => s))
        {
            var row = damageByStep[step];
            if (reference.All(w => row.TryGetValue(w.Key, out double v) && Math.Abs(v - w.Value) <= tolerance * Math.Abs(w.Value)))
                return step;
        }
        return baseline;
    }

    // Lazy, so the stop file is looked at between runs.
    public static IEnumerable<string> Pending(IList<string> jobs, int shard, int shards, Func<string, bool> isDone, Func<bool> stopRequested)
    {
        for (int i = 0; i < jobs.Count; i++)
        {
            if (i % shards != shard || isDone(jobs[i])) continue;
            if (stopRequested()) yield break;
            yield return jobs[i];
        }
    }
}

public class StuckDetector
{
    const float Seconds = 10f;
    const int WindowFrames = 50;
    readonly int _clockFrames;
    float _elapsed = float.NaN;
    int _still, _paused, _windowFrames, _level;
    string _window;

    public StuckDetector(float step) => _clockFrames = (int)Math.Round(Seconds / step);

    // Call once per rendered frame. window is null, "levelup" or "box". Returns why the run is stuck, or null.
    public string Feed(float elapsed, string window, float timeScale, int level)
    {
        // A window that survives many answers without the level changing cannot be closed.
        _windowFrames = window != null && window == _window && level == _level ? _windowFrames + 1 : 0;
        _window = window;
        _level = level;
        if (_windowFrames >= WindowFrames) return "the " + window + " window cannot be closed";

        _paused = window == null && timeScale == 0f ? _paused + 1 : 0;
        if (_paused >= 2) return "the game is paused with no window open";

        _still = window == null && elapsed == _elapsed ? _still + 1 : 0;
        _elapsed = elapsed;
        if (_still >= _clockFrames) return "the clock stands still with no window open";
        return null;
    }
}

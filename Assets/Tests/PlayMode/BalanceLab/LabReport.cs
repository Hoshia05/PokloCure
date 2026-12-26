using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Reads every finished run, merges the CSV files and writes the tables for the report.
public partial class BalanceLab
{
    static List<string> Cells(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted && c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
            else if (c == '"') quoted = !quoted;
            else if (c == ',' && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return cells;
    }

    // What every finished run of a plan must have recorded: run id -> settings.
    public Dictionary<string, string> Expected(string plan, int seeds, float step, string code)
    {
        _seeds = seeds;
        _step = step;
        _code = code;
        _off ??= "";
        return Plan(plan).ToDictionary(j => j.Id, Settings);
    }

    // Seeds a plan must have to be reported.
    static bool EnoughSeeds(string plan, int seeds) =>
        plan == "full" ? seeds >= 5 : plan == "pilot" ? seeds == 1 : plan == "inventory" || plan == "repeat" || seeds == 3;

    // Every weapon any character can be offered: what the speed jobs hold.
    static readonly string[] SharedWeapons =
        { "DisgustSO", "TomahawkSO", "TigerFireSO", "PileBunkerSO", "ShotgunSO", "ShotgunHitSO", "TigerPawSO" };

    // Exact expected column headers (names and order) for every CSV file written by the lab.
    static readonly Dictionary<string, string[]> ExpectedHeaders = new(StringComparer.Ordinal)
    {
        ["inventory.csv"] = new[] { "asset", "type", "owner", "max_level", "in_item_list", "offered_to" },
        ["bench.csv"] = new[]
        {
            "plan", "kind", "weapon", "level", "scenario", "variant", "step", "seed", "enemies",
            "damage", "dps", "kills", "hits", "wasted_hits", "enemies_supplied", "enemy_at_player_share", "wall_seconds", "held"
        },
        ["profile.csv"] = new[] { "player_loop_step", "total_ms", "share_of_wall" },
        ["run.csv"] = new[]
        {
            "character", "bot", "seed", "step", "ending", "end_time", "last_hit_by", "last_hit_certain",
            "level", "level_ups", "boxes", "kills", "net_hp_lost", "stuck_reason", "stuck_time", "errors", "wall_seconds"
        },
        ["windows.csv"] = new[] { "character", "bot", "seed", "window_start", "net_hp_lost", "enemies_at_end", "enemies_mean" },
        ["items.csv"] = new[] { "character", "bot", "seed", "time", "item", "level" },
        ["damage.csv"] = new[] { "character", "bot", "seed", "source", "damage", "hits", "kills" },
        ["bosses.csv"] = new[] { "character", "bot", "seed", "boss", "spawned", "killed" },
        ["arrivals.csv"] = new[] { "character", "bot", "seed", "enemy", "first_seen" },
        ["errors.csv"] = new[] { "character", "bot", "seed", "time", "error" },
    };

    // Each file of a run, and each row in it, must be what that run was asked to make.
    List<string> RowProblems(Job job, string dir)
    {
        var problems = new List<string>();
        bool full = job.Kind == "full";
        string[] files = full ? new[] { "run.csv", "items.csv", "windows.csv", "damage.csv", "bosses.csv", "arrivals.csv", "errors.csv" }
            : job.Kind == "inventory" ? new[] { "inventory.csv" }
            : job.Variant == "profile" ? new[] { "bench.csv", "profile.csv" }
            : new[] { "bench.csv" };
        foreach (string extra in Directory.GetFiles(dir, "*.csv").Select(Path.GetFileName).Except(files))
            problems.Add($"{job.Id}: {extra} does not belong to this run");

        var rows = new Dictionary<string, List<Dictionary<string, string>>>();
        foreach (string file in files)
        {
            string path = Path.Combine(dir, file);
            string[] lines = File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
            if (lines.Length == 0) { problems.Add($"{job.Id}: {file} is missing or empty"); continue; }
            var head = Cells(lines[0]);
            if (head.Count != head.Distinct(StringComparer.Ordinal).Count())
            {
                problems.Add($"{job.Id}: {file} has duplicate header columns");
                continue;
            }
            if (ExpectedHeaders.TryGetValue(file, out var expectedHeader) && !head.SequenceEqual(expectedHeader, StringComparer.Ordinal))
            {
                problems.Add($"{job.Id}: {file} header mismatch (got '{string.Join(",", head)}', expected '{string.Join(",", expectedHeader)}')");
                continue;
            }
            var cells = lines.Skip(1).Select(Cells).ToList();
            if (cells.Any(c => c.Count != head.Count)) problems.Add($"{job.Id}: {file} has a broken row");
            rows[file] = cells.Select(c => c.Zip(head, (v, h) => (h, v)).ToDictionary(x => x.h, x => x.v)).ToList();
        }

        string Key(Dictionary<string, string> row, string[] columns) =>
            string.Join("|", columns.Select(c => row.TryGetValue(c, out string v) ? v : "?"));
        void NoRepeats(string file, params string[] columns)
        {
            if (rows.TryGetValue(file, out var found) && found.GroupBy(r => Key(r, columns)).Any(g => g.Count() > 1))
                problems.Add($"{job.Id}: {file} repeats a row");
        }
        void NotEmpty(string file)
        {
            if (rows.TryGetValue(file, out var found) && found.Count == 0) problems.Add($"{job.Id}: {file} has no rows");
        }
        // These rows, each exactly once, and no others.
        void Exactly(string file, IEnumerable<string> wanted, params string[] columns)
        {
            if (!rows.TryGetValue(file, out var found)) return;
            var have = found.Select(r => Key(r, columns)).OrderBy(k => k, StringComparer.Ordinal);
            if (!have.SequenceEqual(wanted.OrderBy(k => k, StringComparer.Ordinal)))
                problems.Add($"{job.Id}: {file} does not hold exactly the expected rows");
        }

        if (job.Kind == "inventory")
        {
            NotEmpty("inventory.csv");
            NoRepeats("inventory.csv", "asset");
        }
        else if (!full)
        {
            bool speed = job.Kind == "speed";
            Exactly("bench.csv", (speed ? SharedWeapons : job.Weapon.Split('+')).Select(weapon => string.Join("|",
                    job.Plan, weapon, job.Level == 0 ? "max" : F(job.Level), !speed && job.Scenario == "boss" ? "boss" : "crowd",
                    job.Variant, F(job.Step), F(job.Seed))),
                "plan", "weapon", "level", "scenario", "variant", "step", "seed");
            NotEmpty("profile.csv");
            NoRepeats("profile.csv", "player_loop_step");
        }
        else
        {
            string who = string.Join("|", job.Character, job.Bot, F(job.Seed));
            string[] owner = { "character", "bot", "seed" };
            Exactly("run.csv", new[] { who + "|" + F(job.Step) }, "character", "bot", "seed", "step");
            foreach (var file in rows.Where(f => f.Key != "run.csv"))
                if (file.Value.Any(r => Key(r, owner) != who)) problems.Add($"{job.Id}: {file.Key} has a row of another run");
            NoRepeats("windows.csv", "window_start");
            NoRepeats("arrivals.csv", "enemy");
            NoRepeats("items.csv", "item", "level");
            NoRepeats("damage.csv", "source");
            NoRepeats("bosses.csv", "boss", "spawned");
            NotEmpty("windows.csv");
            NotEmpty("items.csv");
            // Header only is real for bosses and errors, and for a very short run also for damage and arrivals.
            var run = rows.TryGetValue("run.csv", out var found) && found.Count > 0 ? found[0] : null;
            if (run != null && run.GetValueOrDefault("kills", "0") != "0") NotEmpty("damage.csv");
            if (run != null && Parse(run.GetValueOrDefault("end_time", "0")) >= 30f) NotEmpty("arrivals.csv");
        }
        return problems;
    }

    // Reads each plan on its own and stops if a run is missing, doubled or from another commit.
    // Pass requiredPlans (e.g. "bench", "full") to fail if an entire plan is absent from results/runs.
    public void Report(string results, string code, IEnumerable<string> requiredPlans = null)
    {
        _results = results;
        var plans = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (string run in Directory.GetDirectories(Path.Combine(results, "runs")))
        {
            string settings = File.ReadAllText(Path.Combine(run, "settings.txt"));
            string plan = Regex.Match(settings, " plan=(\\S+)").Groups[1].Value;
            if (!plans.TryGetValue(plan, out var actual)) plans[plan] = actual = new Dictionary<string, string>();
            actual[Path.GetFileName(run)] = settings;
        }
        var problems = new List<string>();
        if (plans.Count == 0) problems.Add("no finished runs");
        if (requiredPlans != null)
            foreach (string req in requiredPlans.Where(p => !string.IsNullOrWhiteSpace(p)))
                if (!plans.ContainsKey(req.Trim()))
                    problems.Add($"{req.Trim()}: missing completely");
        foreach (var (plan, actual) in plans.Select(p => (p.Key, p.Value)))
        {
            Match first = Regex.Match(actual.OrderBy(a => a.Key, StringComparer.Ordinal).First().Value,
                " seeds=(\\d+) .* step=(\\S+) .* off=(.*)$");
            if (!first.Success) { problems.Add(plan + ": unreadable settings"); continue; }
            int seeds = int.Parse(first.Groups[1].Value);
            if (!EnoughSeeds(plan, seeds)) problems.Add($"{plan}: made with {seeds} seeds");
            _off = first.Groups[3].Value;
            // The step plan runs each step of its own; the others share one.
            var wanted = Expected(plan, seeds, plan == "step" || plan == "inventory" ? _step : Parse(first.Groups[2].Value), code);
            var input = LabLogic.InputProblems(wanted, actual);
            problems.AddRange(input.Select(p => plan + ": " + p));
            if (input.Count == 0)
                foreach (Job job in Plan(plan))
                    problems.AddRange(RowProblems(job, Path.Combine(results, "runs", job.Id)));
        }
        if (problems.Count > 0)
            throw new InvalidOperationException($"No report: {problems.Count} problems with the input, such as: {string.Join("; ", problems.Take(8))}");

        var tables = new Dictionary<(string plan, string file), List<Dictionary<string, string>>>();
        foreach (var (plan, actual) in plans.Select(p => (p.Key, p.Value)))
        {
            var merged = new Dictionary<string, List<string>>();
            foreach (string id in actual.Keys.OrderBy(i => i, StringComparer.Ordinal))
                foreach (string file in Directory.GetFiles(Path.Combine(results, "runs", id), "*.csv"))
                {
                    string[] lines = File.ReadAllLines(file);
                    string name = Path.GetFileName(file);
                    if (!merged.TryGetValue(name, out var all)) merged[name] = all = new List<string> { lines[0] };
                    all.AddRange(lines.Skip(1));
                }
            foreach (var pair in merged)
            {
                File.WriteAllLines(Path.Combine(results, plan + "-" + pair.Key), pair.Value);
                var head = Cells(pair.Value[0]);
                tables[(plan, pair.Key)] = pair.Value.Skip(1)
                    .Select(l => Cells(l).Zip(head, (v, h) => (h, v)).ToDictionary(x => x.h, x => x.v)).ToList();
            }
        }
        List<Dictionary<string, string>> Table(string plan, string file) =>
            tables.TryGetValue((plan, file), out var rows) ? rows : new();

        var text = new StringBuilder($"# Lab tables (code {code})\n");
        StepTable(text, Table("step", "bench.csv"));
        KnownTable(text, Table("known", "bench.csv"));
        SpeedTable(text, Table("speed", "bench.csv"), Table("speed", "profile.csv"));
        RepeatTable(text);
        ProbeTable(text, Table("probe", "bench.csv"));
        var benchRows = Table("bench", "bench.csv");
        if (benchRows.Count == 0)
            text.Append("\n## Weapons\n\n**Missing part:** bench (no bench CSV part found in this results folder).\n");
        else
            WeaponTable(text, benchRows, Table("known", "bench.csv"));
        foreach (string plan in new[] { "pilot", "full" })
        {
            var runs = Table(plan, "run.csv");
            if (runs.Count == 0)
            {
                if (plan == "full")
                    text.Append("\n# Full runs\n\n**Missing part:** full (no full-run CSV part found in this results folder).\n");
                continue;
            }
            text.Append($"\n# {(plan == "pilot" ? "Pilot" : "Full runs")}\n");
            PilotTable(text, runs);
            DifficultyTable(text, runs, Table(plan, "windows.csv"), Table(plan, "arrivals.csv"), Table(plan, "bosses.csv"));
        }
        File.WriteAllText(Path.Combine(results, "tables.md"), text.ToString(), new UTF8Encoding(false));
    }

    static double Mean(IEnumerable<Dictionary<string, string>> rows, string column) => rows.Average(r => (double)Parse(r[column]));

    // Rounded, so that 1/60 typed as a launch argument and 1f / 60f are one step.
    static float StepOf(Dictionary<string, string> row) => (float)Math.Round(Parse(row["step"]), 4);

    static void StepTable(StringBuilder text, List<Dictionary<string, string>> rows)
    {
        if (rows.Select(r => r["step"]).Distinct().Count() < 2) return;
        var byStep = rows.GroupBy(StepOf).ToDictionary(g => g.Key,
            g => g.GroupBy(r => r["weapon"]).ToDictionary(w => w.Key, w => Mean(w, "damage")));
        float baseline = byStep.Keys.Min();
        var others = byStep.Keys.Where(s => s > baseline).OrderBy(s => s).ToList();
        text.Append("\n## Time step (level 3, crowd, mean damage over the seeds)\n\n| weapon | 1/60 | seed spread at 1/60 |");
        foreach (float s in others) text.Append($" {s:0.###} s |");
        text.Append("\n|---|---|---|" + string.Concat(others.Select(_ => "---|")) + "\n");
        foreach (string weapon in byStep[baseline].Keys)
        {
            double reference = byStep[baseline][weapon];
            var seeds = rows.Where(r => r["weapon"] == weapon && StepOf(r) == baseline).Select(r => (double)Parse(r["damage"])).ToList();
            text.Append($"| {weapon} | {reference:F0} | {(seeds.Max() - seeds.Min()) / reference:P1} |");
            foreach (float s in others)
                text.Append(byStep[s].TryGetValue(weapon, out double v) ? $" {v:F0} ({(v - reference) / reference:+0.0%;-0.0%}) |" : " - |");
            text.Append('\n');
        }
        text.Append($"\nChosen step: **{LabLogic.ChooseStep(byStep, baseline):0.####} s** (largest within 5% of 1/60 for every weapon, else 1/60).\n");
    }

    static void KnownTable(StringBuilder text, List<Dictionary<string, string>> rows)
    {
        if (rows.Count == 0) return;
        List<Dictionary<string, string>> Of(string variant, string scenario) =>
            rows.Where(r => r["variant"] == variant && r["scenario"] == scenario).OrderBy(r => r["seed"]).ToList();
        text.Append("\n## Known answer (YeomRockGun level 3, means over seeds)\n\n| case | scenario | damage/s | hits | damage per hit |\n|---|---|---|---|---|\n");
        foreach (string variant in new[] { "base", "double", "zero", "disabled" })
            foreach (string scenario in new[] { "crowd", "boss" })
            {
                var r = Of(variant, scenario);
                if (r.Count == 0) continue;
                double hits = Mean(r, "hits");
                text.Append($"| {variant} | {scenario} | {Mean(r, "dps"):F1} | {hits:F0} | {(hits == 0 ? "-" : (Mean(r, "damage") / hits).ToString("F3"))} |\n");
            }
        var problems = new List<string>();
        foreach (string scenario in new[] { "crowd", "boss" })
            foreach (var zero in Of("zero", scenario))
            {
                var normal = Of("base", scenario).FirstOrDefault(r => r["seed"] == zero["seed"]);
                if (normal == null) continue;
                string problem = LabLogic.ZeroProblem(scenario == "boss", (int)Parse(normal["hits"]), (int)Parse(zero["hits"]), Parse(zero["damage"]));
                if (problem != null) problems.Add($"{scenario} seed {zero["seed"]}: {problem}");
            }
        if (Of("zero", "boss").Count > 0)
            text.Append(problems.Count == 0
                ? "\nZero multiplier control: **met** in every seed (boss hits equal to normal; 1.125 damage per hit within 5%).\n"
                : $"\nZero multiplier control: **NOT MET**: {string.Join("; ", problems)}.\n");
        var off = rows.Where(r => r["variant"] == "disabled").ToList();
        if (off.Count > 0)
        {
            bool nothing = off.All(r => Parse(r["damage"]) == 0);
            var flags = LabLogic.Flags(new List<BenchPoint> { new() { Weapon = "off", Level = 3, CrowdDps = Mean(off, "dps"), BossDps = Mean(off, "dps") } });
            text.Append($"Switched-off weapon: {(nothing ? "no damage" : "**damage was dealt**")}, flag: {(flags.TryGetValue(("off", 3), out string f) ? f : "none")}.\n");
        }
    }

    static void SpeedTable(StringBuilder text, List<Dictionary<string, string>> rows, List<Dictionary<string, string>> profile)
    {
        if (rows.Count == 0) return;
        var baseRows = rows.Where(r => r["variant"] == "base").ToList();
        text.Append("\n## Speed (100 enemies, all shared weapons at level 3, 60 game seconds)\n\n| variant | wall seconds | worst weapon damage change vs base |\n|---|---|---|\n");
        var uncomparable = new SortedSet<string>();
        foreach (var variant in rows.Where(r => r["variant"] != "profile").GroupBy(r => r["variant"]))
        {
            double worst = 0;
            string worstWeapon = "-";
            foreach (var weapon in variant.GroupBy(r => r["weapon"]))
            {
                double? change = LabLogic.RelativeChange(Mean(baseRows.Where(r => r["weapon"] == weapon.Key), "damage"), Mean(weapon, "damage"));
                if (change == null) { uncomparable.Add(weapon.Key); continue; }
                if (Math.Abs(change.Value) >= Math.Abs(worst)) { worst = change.Value; worstWeapon = weapon.Key; }
            }
            text.Append($"| {variant.Key} | {Mean(variant, "wall_seconds"):F1} | {worst:+0.0%;-0.0%} ({worstWeapon}) |\n");
        }
        if (uncomparable.Count > 0)
            text.Append($"\nCannot be compared (no damage at base), so equal damage is NOT shown for: {string.Join(", ", uncomparable)}.\n");
        if (profile.Count == 0) return;
        text.Append("\nWhere the time goes (main player-loop steps, profiled run):\n\n| step | ms | share of wall |\n|---|---|---|\n");
        foreach (var r in profile.Take(8))
            text.Append($"| {r["player_loop_step"]} | {Parse(r["total_ms"]):F0} | {Parse(r["share_of_wall"]):P0} |\n");
    }

    void RepeatTable(StringBuilder text)
    {
        var rows = new List<(string key, string copy, double damage)>();
        foreach (string run in Directory.GetDirectories(Path.Combine(_results, "runs"), "repeat-*"))
        {
            var lines = File.ReadAllLines(Path.Combine(run, "bench.csv"));
            var head = Cells(lines[0]);
            string id = Path.GetFileName(run);
            string copy = id.Contains("-c1-") ? "1" : "2";
            foreach (var line in lines.Skip(1))
            {
                var r = Cells(line).Zip(head, (v, h) => (h, v)).ToDictionary(x => x.h, x => x.v);
                rows.Add(((r["kind"] == "speed" ? "all held: " : "alone: ") + r["weapon"], copy, Parse(r["damage"])));
            }
        }
        if (rows.Count == 0) return;
        text.Append("\n## Same seed twice\n\n| weapon | first | second | difference |\n|---|---|---|---|\n");
        foreach (var pair in rows.GroupBy(r => r.key).Where(g => g.Count() == 2))
        {
            double a = pair.First(r => r.copy == "1").damage, b = pair.First(r => r.copy == "2").damage;
            double? change = LabLogic.RelativeChange(a, b);
            text.Append($"| {pair.Key} | {a:F0} | {b:F0} | {(change == null ? (b == 0 ? "both zero" : "cannot compare") : change.Value.ToString("+0.0%;-0.0%;0.0%"))} |\n");
        }
    }

    static void ProbeTable(StringBuilder text, List<Dictionary<string, string>> rows)
    {
        if (rows.Count == 0) return;
        text.Append("\n## TigerPaw probe (level 3, crowd, means over seeds)\n\n| held | TigerPaw damage | TigerPaw hits | share of looks with an enemy within 0.4 of the player |\n|---|---|---|---|\n");
        foreach (var set in rows.Where(r => r["weapon"] == "TigerPawSO").GroupBy(r => (r["enemies"], r["held"])))
            text.Append($"| {set.Key.Item2} | {Mean(set, "damage"):F0} | {Mean(set, "hits"):F0} | {Mean(set, "enemy_at_player_share"):P1} |\n");
    }

    static void WeaponTable(StringBuilder text, List<Dictionary<string, string>> rows, List<Dictionary<string, string>> known)
    {
        if (rows.Count == 0) return;
        int Level(string level) => level == "max" ? 0 : int.Parse(level);
        var cells = rows.GroupBy(r => (weapon: r["weapon"], level: r["level"])).ToList();
        List<Dictionary<string, string>> Of(IEnumerable<Dictionary<string, string>> group, string scenario) =>
            group.Where(r => r["scenario"] == scenario).ToList();
        var flags = LabLogic.FlagsOverSeeds(rows.Select(r => r["seed"]).Distinct().Select(seed => (IList<BenchPoint>)cells.Select(c => new BenchPoint
        {
            Weapon = c.Key.weapon, Level = Level(c.Key.level),
            CrowdDps = Mean(Of(c, "crowd").Where(r => r["seed"] == seed), "dps"),
            BossDps = Mean(Of(c, "boss").Where(r => r["seed"] == seed), "dps")
        }).ToList()));
        string Range(List<Dictionary<string, string>> r) =>
            $"{Mean(r, "dps"):F1} ({r.Min(x => Parse(x["dps"])):F1}-{r.Max(x => Parse(x["dps"])):F1})";
        string Wasted(List<Dictionary<string, string>> r) => Mean(r, "hits") == 0 ? "-" : (Mean(r, "wasted_hits") / Mean(r, "hits")).ToString("P0");
        text.Append("\n## Weapons\n\n| weapon | level | crowd DPS (seeds) | boss DPS (seeds) | crowd kills | Boss4 kills | wasted hits, crowd | wasted hits, boss | flag |\n|---|---|---|---|---|---|---|---|---|\n");
        // By name: the numbers are not precise enough to rank exact places.
        foreach (var c in cells.OrderBy(c => c.Key.level == "max" ? "9" : c.Key.level).ThenBy(c => c.Key.weapon, StringComparer.Ordinal))
        {
            List<Dictionary<string, string>> crowd = Of(c, "crowd"), boss = Of(c, "boss");
            flags.TryGetValue((c.Key.weapon, Level(c.Key.level)), out string flag);
            text.Append($"| {c.Key.weapon} | {c.Key.level} | {Range(crowd)} | {Range(boss)} | {Mean(crowd, "kills"):F0} | {Mean(boss, "kills"):F1} | {Wasted(crowd)} | {Wasted(boss)} | {flag ?? "-"} |\n");
        }
        text.Append("\nA flag is given only if it holds in each of the 3 seeds, else \"unclear\". Differences under 10% (30% for PileBunker) mean nothing. " +
            "Boss4 is replaced when it dies. Passive items and upgrades are not judged.\n");
        ZeroCase(text, rows, known);
    }

    // The zero-multiplier YeomRockGun takes the normal one's place in a copy of the level-3 comparison, seed by
    // seed. It must come out too weak. The table above is not touched.
    static void ZeroCase(StringBuilder text, List<Dictionary<string, string>> bench, List<Dictionary<string, string>> known)
    {
        const string gun = "YeomRockGunSO";
        var zero = known.Where(r => r["variant"] == "zero").ToList();
        var level3 = bench.Where(r => r["level"] == "3").ToList();
        var seeds = level3.Select(r => r["seed"]).Distinct().ToList();
        double Dps(IEnumerable<Dictionary<string, string>> rows, string seed, string scenario) =>
            Mean(rows.Where(r => r["seed"] == seed && r["scenario"] == scenario), "dps");
        if (seeds.Count == 0 || seeds.Any(s => new[] { "crowd", "boss" }.Any(c => !zero.Any(r => r["seed"] == s && r["scenario"] == c))))
        {
            text.Append("\n**Zero case check failed**: there is no zero-multiplier run for every seed.\n");
            return;
        }
        var flags = LabLogic.FlagsOverSeeds(seeds.Select(seed => (IList<BenchPoint>)level3.Select(r => r["weapon"]).Distinct()
            .Select(weapon =>
            {
                var rows = weapon == gun ? zero : level3.Where(r => r["weapon"] == weapon).ToList();
                return new BenchPoint { Weapon = weapon, Level = 3, CrowdDps = Dps(rows, seed, "crowd"), BossDps = Dps(rows, seed, "boss") };
            }).ToList()));
        flags.TryGetValue((gun, 3), out string flag);
        text.Append(flag == LabLogic.Weak
            ? "\nZero case in the level-3 comparison: probably too weak in every seed, as it must be.\n"
            : $"\n**Zero case check failed**: the zero-multiplier {gun} came out \"{flag ?? "no flag"}\", not \"{LabLogic.Weak}\".\n");
    }

    static void DifficultyTable(StringBuilder text, List<Dictionary<string, string>> runs, List<Dictionary<string, string>> windows,
        List<Dictionary<string, string>> arrivals, List<Dictionary<string, string>> bosses)
    {
        if (runs.Count == 0) return;
        string Id(Dictionary<string, string> r) => $"{r["character"]}|{r["bot"]}|{r["seed"]}";
        var byRun = windows.ToLookup(Id);
        var traces = runs.Select(r => new RunTrace
        {
            Bot = r["bot"], EndTime = Parse(r["end_time"]), Died = r["ending"] == "death",
            DamagePerWindow = byRun[Id(r)].OrderBy(w => Parse(w["window_start"])).Select(w => Parse(w["net_hp_lost"])).ToList()
        }).ToList();
        string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        text.Append("\n## Difficulty over time\n\n| window from | bot | runs alive | died | mean net HP lost | mean enemies |\n|---|---|---|---|---|---|\n");
        for (int w = 0; w * 30f < traces.Max(t => t.EndTime); w++)
            foreach (var bot in runs.GroupBy(r => r["bot"]).OrderBy(g => g.Key))
            {
                float start = w * 30f;
                var alive = bot.Where(r => Parse(r["end_time"]) > start).ToList();
                if (alive.Count == 0) continue;
                var here = alive.SelectMany(r => byRun[Id(r)].Where(x => Parse(x["window_start"]) == start)).ToList();
                if (here.Count == 0) continue;
                int died = alive.Count(r => r["ending"] == "death" && Parse(r["end_time"]) <= start + 30f);
                text.Append($"| {Clock(start)} | {bot.Key} | {alive.Count} | {died} | {Mean(here, "net_hp_lost"):F0} | {Mean(here, "enemies_mean"):F0} |\n");
            }

        text.Append("\n## Difficulty jumps (both bots)\n\n");
        var jumps = LabLogic.DifficultyJumps(traces);
        if (jumps.Count == 0) text.Append("None.\n");
        foreach (Jump jump in jumps)
        {
            float start = jump.Window * 30f;
            bool Within(string time) => Parse(time) >= start && Parse(time) < start + 30f;
            // "Arrived": first seen in this window or the one before, in at least one run.
            var enemies = arrivals.GroupBy(Id).SelectMany(g => g.Where(a => Parse(a["first_seen"]) >= start - 30f && Parse(a["first_seen"]) < start + 30f))
                .Select(a => a["enemy"]).Distinct().OrderBy(n => n).ToList();
            var boss = bosses.Where(b => Within(b["spawned"])).Select(b => b["boss"]).Distinct().ToList();
            text.Append($"- {Clock(start)}-{Clock(start + 30f)}: {(jump.Deaths ? "deaths" : "")}{(jump.Deaths && jump.Damage ? " and " : "")}{(jump.Damage ? "net HP lost doubled" : "")}; " +
                $"new enemies: {(enemies.Count == 0 ? "none" : string.Join(", ", enemies))}; boss: {(boss.Count == 0 ? "none" : string.Join(", ", boss))}; " +
                $"fewest living runs of a bot: {jump.FewestAlive}{(jump.FewestAlive < 5 ? " (weak evidence)" : "")}\n");
        }

        var stuck = runs.Where(r => r["stuck_reason"] != "").ToList();
        text.Append("\n## Stuck runs\n\n");
        if (stuck.Count == 0) text.Append("None.\n");
        foreach (var r in stuck)
            text.Append($"- {r["character"]} bot {r["bot"]} seed {r["seed"]} at {r["stuck_time"]} s: {r["stuck_reason"]}\n");
    }

    static void PilotTable(StringBuilder text, List<Dictionary<string, string>> rows)
    {
        if (rows.Count == 0) return;
        text.Append("\n## Runs\n\n| character | bot | seed | ending | game time | last hit by | certain? | level | kills | stuck | errors | wall s |\n|---|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in rows)
            text.Append($"| {r["character"]} | {r["bot"]} | {r["seed"]} | {r["ending"]} | {Parse(r["end_time"]):F0} | {r["last_hit_by"]} | {r["last_hit_certain"]} | {r["level"]} | {r["kills"]} | {r["stuck_reason"]} | {r["errors"]} | {Parse(r["wall_seconds"]):F0} |\n");
        double total = rows.Sum(r => (double)Parse(r["wall_seconds"]));
        text.Append($"\n{rows.Count} runs, {total / 3600:F2} h of run time in total; 60 runs at this mean would be {total / rows.Count * 60 / 3600:F1} h single-process.\n");
    }
}

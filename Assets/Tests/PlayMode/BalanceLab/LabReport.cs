using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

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

    void Report()
    {
        var merged = new Dictionary<string, List<string>>();
        foreach (string run in Directory.GetDirectories(Path.Combine(_results, "runs")).OrderBy(d => d, StringComparer.Ordinal))
            foreach (string file in Directory.GetFiles(run, "*.csv"))
            {
                string[] lines = File.ReadAllLines(file);
                string name = Path.GetFileName(file);
                if (!merged.TryGetValue(name, out var all)) merged[name] = all = new List<string> { lines[0] };
                all.AddRange(lines.Skip(1));
            }
        foreach (var pair in merged)
            File.WriteAllLines(Path.Combine(_results, pair.Key), pair.Value);

        List<Dictionary<string, string>> Table(string name)
        {
            if (!merged.TryGetValue(name, out var lines)) return new();
            var head = Cells(lines[0]);
            return lines.Skip(1).Select(l => Cells(l).Zip(head, (v, h) => (h, v)).ToDictionary(x => x.h, x => x.v)).ToList();
        }

        var text = new StringBuilder("# Lab tables\n");
        var bench = Table("bench.csv");
        StepTable(text, bench.Where(r => r["kind"] == "bench" && r["variant"] == "base" && r["scenario"] == "crowd" && r["level"] == "3").ToList());
        KnownTable(text, bench.Where(r => r["weapon"] == "YeomRockGunSO" && r["kind"] == "bench").ToList());
        SpeedTable(text, bench.Where(r => r["kind"] == "speed").ToList(), Table("profile.csv"));
        RepeatTable(text);
        ProbeTable(text, bench.Where(r => r["kind"] == "probe").ToList());
        WeaponTable(text, bench.Where(r => r["kind"] == "bench" && r["variant"] == "base").ToList());
        PilotTable(text, Table("run.csv"));
        DifficultyTable(text, Table("run.csv"), Table("windows.csv"), Table("arrivals.csv"), Table("bosses.csv"));
        File.WriteAllText(Path.Combine(_results, "tables.md"), text.ToString(), new UTF8Encoding(false));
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
        if (rows.All(r => r["variant"] == "base")) return;
        text.Append("\n## Known answer (YeomRockGun level 3, damage per second)\n\n| case | crowd | boss | boss vs base | kills (crowd) | flag |\n|---|---|---|---|---|---|\n");
        double baseBoss = Mean(rows.Where(r => r["variant"] == "base" && r["scenario"] == "boss"), "dps");
        foreach (var variant in rows.GroupBy(r => r["variant"]))
        {
            double crowd = Mean(variant.Where(r => r["scenario"] == "crowd"), "dps");
            double boss = Mean(variant.Where(r => r["scenario"] == "boss"), "dps");
            var points = new List<BenchPoint> { new() { Weapon = variant.Key, Level = 3, CrowdDps = crowd, BossDps = boss } };
            LabLogic.Flags(points).TryGetValue((variant.Key, 3), out string flag);
            text.Append($"| {variant.Key} | {crowd:F1} | {boss:F1} | x{boss / baseBoss:F2} | {Mean(variant.Where(r => r["scenario"] == "crowd"), "kills"):F0} | {(boss <= 0 && crowd <= 0 ? flag + " (deals nothing)" : "-")} |\n");
        }
        if (rows.Any(r => r["variant"] == "zero" && Parse(r["damage"]) > 0))
            text.Append("\n**NOT MET:** a damage multiplier of 0 still deals damage and is not flagged (the game makes every hit do at least 1). The disabled-weapon row is an extra check, not a substitute.\n");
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

    static void WeaponTable(StringBuilder text, List<Dictionary<string, string>> rows)
    {
        var cells = rows.GroupBy(r => (weapon: r["weapon"], level: r["level"]))
            .Where(g => g.Any(r => r["scenario"] == "crowd") && g.Any(r => r["scenario"] == "boss")).ToList();
        if (cells.Select(c => c.Key.weapon).Distinct().Count() < 2) return;
        int Level(string level) => level == "max" ? 0 : int.Parse(level);
        List<Dictionary<string, string>> Of(IEnumerable<Dictionary<string, string>> group, string scenario) =>
            group.Where(r => r["scenario"] == scenario).ToList();
        var flags = LabLogic.Flags(cells.Select(c => new BenchPoint
        {
            Weapon = c.Key.weapon, Level = Level(c.Key.level),
            CrowdDps = Mean(Of(c, "crowd"), "dps"), BossDps = Mean(Of(c, "boss"), "dps")
        }).ToList());
        string Wasted(List<Dictionary<string, string>> r) => Mean(r, "hits") == 0 ? "-" : (Mean(r, "wasted_hits") / Mean(r, "hits")).ToString("P0");
        text.Append("\n## Weapons\n\n| weapon | level | crowd DPS | boss DPS | crowd kills | wasted hits, crowd | wasted hits, boss | seeds | flag |\n|---|---|---|---|---|---|---|---|---|\n");
        foreach (var c in cells.OrderBy(c => c.Key.level == "max" ? "9" : c.Key.level).ThenByDescending(c => Mean(Of(c, "crowd"), "dps")))
        {
            List<Dictionary<string, string>> crowd = Of(c, "crowd"), boss = Of(c, "boss");
            flags.TryGetValue((c.Key.weapon, Level(c.Key.level)), out string flag);
            text.Append($"| {c.Key.weapon} | {c.Key.level} | {Mean(crowd, "dps"):F1} | {Mean(boss, "dps"):F1} | {Mean(crowd, "kills"):F0} | {Wasted(crowd)} | {Wasted(boss)} | {crowd.Count} | {flag ?? "-"} |\n");
        }
        text.Append("\nPassive items and upgrades are not judged.\n");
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
            DamagePerWindow = byRun[Id(r)].OrderBy(w => Parse(w["window_start"])).Select(w => Parse(w["damage_taken"])).ToList()
        }).ToList();
        string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        text.Append("\n## Difficulty over time\n\n| window from | bot | runs alive | died | mean damage taken | mean enemies |\n|---|---|---|---|---|---|\n");
        for (int w = 0; w * 30f < traces.Max(t => t.EndTime); w++)
            foreach (var bot in runs.GroupBy(r => r["bot"]).OrderBy(g => g.Key))
            {
                float start = w * 30f;
                var alive = bot.Where(r => Parse(r["end_time"]) > start).ToList();
                if (alive.Count == 0) continue;
                var here = alive.SelectMany(r => byRun[Id(r)].Where(x => Parse(x["window_start"]) == start)).ToList();
                if (here.Count == 0) continue;
                int died = alive.Count(r => r["ending"] == "death" && Parse(r["end_time"]) <= start + 30f);
                text.Append($"| {Clock(start)} | {bot.Key} | {alive.Count} | {died} | {Mean(here, "damage_taken"):F0} | {Mean(here, "enemies_mean"):F0} |\n");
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
            text.Append($"- {Clock(start)}-{Clock(start + 30f)}: {(jump.Deaths ? "deaths" : "")}{(jump.Deaths && jump.Damage ? " and " : "")}{(jump.Damage ? "damage doubled" : "")}; " +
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
        text.Append("\n## Full runs\n\n| character | bot | seed | ending | game time | last hit by | level | kills | stuck | errors | wall s |\n|---|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in rows)
            text.Append($"| {r["character"]} | {r["bot"]} | {r["seed"]} | {r["ending"]} | {Parse(r["end_time"]):F0} | {r["last_hit_by"]} | {r["level"]} | {r["kills"]} | {r["stuck_reason"]} | {r["errors"]} | {Parse(r["wall_seconds"]):F0} |\n");
        double total = rows.Sum(r => (double)Parse(r["wall_seconds"]));
        text.Append($"\n{rows.Count} runs, {total / 3600:F2} h of run time in total; 60 runs at this mean would be {total / rows.Count * 60 / 3600:F1} h single-process.\n");
    }
}

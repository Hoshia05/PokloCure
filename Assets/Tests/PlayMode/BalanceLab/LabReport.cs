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
        PilotTable(text, Table("run.csv"));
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
    }

    static void SpeedTable(StringBuilder text, List<Dictionary<string, string>> rows, List<Dictionary<string, string>> profile)
    {
        if (rows.Count == 0) return;
        var baseRows = rows.Where(r => r["variant"] == "base").ToList();
        text.Append("\n## Speed (100 enemies, all shared weapons at level 3, 60 game seconds)\n\n| variant | wall seconds | worst weapon damage change vs base |\n|---|---|---|\n");
        foreach (var variant in rows.Where(r => r["variant"] != "profile").GroupBy(r => r["variant"]))
        {
            double worst = 0;
            string worstWeapon = "-";
            foreach (var weapon in variant.GroupBy(r => r["weapon"]))
            {
                double reference = Mean(baseRows.Where(r => r["weapon"] == weapon.Key), "damage");
                double change = reference == 0 ? 0 : (Mean(weapon, "damage") - reference) / reference;
                if (Math.Abs(change) >= Math.Abs(worst)) { worst = change; worstWeapon = weapon.Key; }
            }
            text.Append($"| {variant.Key} | {Mean(variant, "wall_seconds"):F1} | {worst:+0.0%;-0.0%} ({worstWeapon}) |\n");
        }
        if (profile.Count == 0) return;
        text.Append("\nWhere the time goes (main player-loop steps, profiled run):\n\n| step | ms | share of wall |\n|---|---|---|\n");
        foreach (var r in profile.Take(8))
            text.Append($"| {r["player_loop_step"]} | {Parse(r["total_ms"]):F0} | {Parse(r["share_of_wall"]):P0} |\n");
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

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

// Balance lab. Bots play the real scenes and write CSV files; no balance value is changed.
// It only runs when started with -labResults (Tools/BalanceLab/run-lab.ps1); otherwise it is ignored.
[Category("Lab")]
public partial class BalanceLab : GameDriver
{
    class Job
    {
        public string Id, Kind, Plan;
        public string Weapon, Scenario, Character, Bot, Variant = "base";
        public int Level, Seed, Enemies = 100;
        public float Step;
    }

    static string Arg(string name, string fallback = null)
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
    }

    static string F(object value) => value is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : value?.ToString() ?? "";
    static string Line(params object[] values) => string.Join(",", values.Select(v =>
    {
        string s = F(v).Replace("\r", " ").Replace("\n", " ");
        return s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }));
    static float Parse(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    static readonly string[] Characters = { "YeomRock", "BlueTiger", "GreenTiger" };
    static readonly string[] Bots = { "A", "B" };
    static readonly float[] Steps = { 1f / 60f, 1f / 30f, 0.05f, 0.1f };
    // Every weapon in GameManager.ItemList (the inventory run checks this against the game).
    static readonly string[] Weapons =
    {
        "YeomRockGunSO", "FlailSO", "GTGunSO", "TomahawkSO", "DisgustSO", "TigerFireSO",
        "PileBunkerSO", "ShotgunSO", "ShotgunHitSO", "TigerPawSO"
    };

    string _results, _off, _code;
    float _step;
    int _seeds;

    static IEnumerable<int> Seeds(int n) => Enumerable.Range(1, n);

    List<Job> Plan(string plan)
    {
        var jobs = new List<Job>();
        Job Add(string id, string kind, float step, int seed)
        {
            var job = new Job { Id = id + "-s" + seed, Kind = kind, Plan = plan, Step = step, Seed = seed };
            jobs.Add(job);
            return job;
        }
        switch (plan)
        {
            case "inventory":
                Add("inventory", "inventory", 0.1f, 1);
                break;
            case "speed":
                foreach (int seed in Seeds(_seeds))
                    foreach (string variant in new[] { "base", "nosound", "nopopups", "nohitfx", "alloff" })
                    {
                        Job job = Add("speed-" + variant, "speed", _step, seed);
                        job.Variant = variant;
                        job.Level = 3; job.Enemies = 100;
                    }
                Job profile = Add("profile", "speed", _step, 1);
                profile.Variant = "profile";
                profile.Level = 3; profile.Enemies = 100;
                break;
            case "step":
                for (int i = 0; i < Steps.Length; i++)
                    foreach (string weapon in Weapons)
                        foreach (int seed in Seeds(_seeds))
                        {
                            Job job = Add($"step{i}-{weapon}", "bench", Steps[i], seed);
                            job.Weapon = weapon; job.Level = 3; job.Scenario = "crowd";
                        }
                break;
            case "known":
                foreach (string variant in new[] { "base", "double", "zero", "disabled" })
                    foreach (string scenario in new[] { "crowd", "boss" })
                        foreach (int seed in Seeds(_seeds))
                        {
                            Job job = Add($"known-{variant}-{scenario}", "bench", _step, seed);
                            job.Weapon = "YeomRockGunSO"; job.Level = 3; job.Scenario = scenario; job.Variant = variant;
                        }
                break;
            case "bench":
                foreach (string weapon in Weapons)
                    foreach (int level in new[] { 1, 3, 0 })   // 0 = the item's max level
                        foreach (string scenario in new[] { "crowd", "boss" })
                            foreach (int seed in Seeds(_seeds))
                            {
                                Job job = Add($"bench-{weapon}-{(level == 0 ? "max" : level.ToString())}-{scenario}", "bench", _step, seed);
                                job.Weapon = weapon; job.Level = level; job.Scenario = scenario;
                            }
                break;
            case "repeat":   // the same job twice; start -c1- and -c2- separately to compare two processes
                foreach (int copy in new[] { 1, 2 })
                {
                    foreach (string weapon in Weapons)
                    {
                        Job job = Add($"repeat-{weapon}-c{copy}", "bench", _step, 1);
                        job.Weapon = weapon; job.Level = 3; job.Scenario = "crowd"; job.Variant = "base";
                    }
                    Job all = Add($"repeat-all-c{copy}", "speed", _step, 1);
                    all.Level = 3;
                }
                break;
            case "probe":    // why does TigerPaw deal nothing when all shared weapons are held together?
                foreach (var (name, list) in new[]
                         {
                             ("alone", "TigerPawSO"),
                             ("disgust", "TigerPawSO+DisgustSO"),
                             ("all-but-disgust", "TomahawkSO+TigerFireSO+PileBunkerSO+ShotgunSO+ShotgunHitSO+TigerPawSO"),
                             ("all", "DisgustSO+TomahawkSO+TigerFireSO+PileBunkerSO+ShotgunSO+ShotgunHitSO+TigerPawSO")
                         })
                    foreach (int seed in Seeds(_seeds))
                    {
                        Job job = Add("probe-" + name, "probe", _step, seed);
                        job.Weapon = list; job.Level = 3; job.Scenario = "crowd";
                    }
                break;
            case "pilot":
            case "full":
                // Seed first, so that a batch cut short still covers every character and bot.
                foreach (int seed in Seeds(_seeds))
                    foreach (string character in Characters)
                        foreach (string bot in Bots)
                        {
                            Job job = Add($"full-{character}-{bot}", "full", _step, seed);
                            job.Character = character; job.Bot = bot;
                        }
                break;
            default:
                Assert.Fail("Unknown -labPlan " + plan);
                break;
        }
        return jobs;
    }

    [UnityTest, Timeout(int.MaxValue)]
    public IEnumerator Run()
    {
        _results = Arg("-labResults");
        if (_results == null) Assert.Ignore("Balance lab: start it with Tools/BalanceLab/run-lab.ps1.");
        string plan = Arg("-labPlan");
        _step = Parse(Arg("-labStep", "0.0166667"));
        _seeds = int.Parse(Arg("-labSeeds", "3"));
        _off = Arg("-labOff", "");
        _code = Arg("-labCode", "?");
        string[] shard = Arg("-labShard", "0/1").Split('/');
        DateTime deadline = DateTime.Parse(Arg("-labDeadline", DateTime.Now.AddHours(1).ToString("o")), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        LogAssert.ignoreFailingMessages = true;   // errors are recorded per run instead
        if (plan == "report")
        {
            string requireArg = Arg("-labRequire", "");
            var required = requireArg.Length == 0 ? null : requireArg.Split(',', StringSplitOptions.RemoveEmptyEntries);
            Report(_results, _code, required);
            yield break;
        }

        string runs = Path.Combine(_results, "runs");
        Directory.CreateDirectory(runs);
        string stopFile = Path.Combine(_results, "STOP");
        var only = new System.Text.RegularExpressions.Regex(Arg("-labOnly", ""));
        var jobs = Plan(plan).Where(j => only.IsMatch(j.Id)).ToDictionary(j => j.Id);
        if (Arg("-labEnemies") != null)
            foreach (Job j in jobs.Values) j.Enemies = int.Parse(Arg("-labEnemies"));
        bool Stop() => File.Exists(stopFile) || DateTime.Now >= deadline || Process.GetProcessesByName("obs64").Length > 0;

        bool first = true;
        foreach (string id in LabLogic.Pending(jobs.Keys.ToList(), int.Parse(shard[0]), int.Parse(shard[1]),
                     id =>
                     {
                         string done = Path.Combine(runs, id);
                         if (!Directory.Exists(done)) return false;
                         string saved = Path.Combine(done, "settings.txt");
                         LabLogic.CheckSameSettings(id, File.Exists(saved) ? File.ReadAllText(saved) : null, Settings(jobs[id]));
                         return true;
                     }, Stop))
        {
            if (!first)
            {
                yield return DriverTearDown();
                yield return DriverSetUp();
            }
            first = false;

            Job job = jobs[id];
            var files = new Dictionary<string, StringBuilder>();
            var clock = Stopwatch.StartNew();
            Debug.Log($"[LAB] start {id}");
            switch (job.Kind)
            {
                case "inventory": yield return Inventory(files); break;
                case "full": yield return FullRun(job, files); break;
                default: yield return Bench(job, files); break;
            }

            // Written to a temporary folder and renamed, so a killed process never leaves a half result.
            string temp = Path.Combine(_results, "partial", id);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            foreach (var file in files) File.WriteAllText(Path.Combine(temp, file.Key), file.Value.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(temp, "settings.txt"), Settings(job));
            Directory.Move(temp, Path.Combine(runs, id));
            Debug.Log($"[LAB] done {id} in {clock.Elapsed.TotalSeconds:F1}s wall");
        }
    }

    string Settings(Job j) =>
        $"code={_code} plan={j.Plan} seeds={_seeds} kind={j.Kind} weapon={j.Weapon} scenario={j.Scenario} variant={j.Variant} level={j.Level} " +
        $"character={j.Character} bot={j.Bot} seed={j.Seed} step={F(j.Step)} enemies={j.Enemies} off={_off}";

    static StringBuilder Csv(Dictionary<string, StringBuilder> files, string name, params object[] header)
    {
        if (!files.TryGetValue(name, out StringBuilder csv))
            files[name] = csv = new StringBuilder(Line(header)).Append('\n');
        return csv;
    }
    static void Row(StringBuilder csv, params object[] values) => csv.Append(Line(values)).Append('\n');

    static IEnumerable<Object> Items() => ((IEnumerable)Get(Manager, "ItemList")).Cast<Object>();
    static string ItemName(Object item) => Get<string>(item, "ItemName");

    // Turns off cosmetic work without touching game code. Only used if the speed check shows equal damage.
    static void TurnOff(string what)
    {
        if (what.Contains("sound"))
        {
            var sound = (Component)T("SoundFXManager").GetField("Instance").GetValue(null);
            Call(Get(sound, "_freeSources"), "Clear");
        }
        var pools = new List<string>();
        if (what.Contains("popups")) pools.AddRange(new[] { "_damagePopupPool", "_criticalDamagePopupPool" });
        if (what.Contains("hitfx")) pools.Add("_enemyHitAnimationPool");
        foreach (string name in pools)
        {
            object pool = Get(Stage, name);
            Set(pool, "_maxTotal", 0);
            Call(Get(pool, "_free"), "Clear");
        }
    }

    IEnumerator Inventory(Dictionary<string, StringBuilder> files)
    {
        yield return LoadSelectScreen();
        var listed = Items().ToList();
        var csv = Csv(files, "inventory.csv", "asset", "type", "owner", "max_level", "in_item_list", "offered_to");
        var all = new List<Object>();
#if UNITY_EDITOR
        all = UnityEditor.AssetDatabase.FindAssets("t:ItemSO")
            .Select(g => UnityEditor.AssetDatabase.GUIDToAssetPath(g))
            .Select(p => (Object)UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(p)).ToList();
#endif
        Assert.IsNotEmpty(all, "no ItemSO assets found");
        foreach (Object item in all.OrderBy(i => i.name))
        {
            string owner = Get(item, "characterLabel").ToString();
            bool inList = listed.Contains(item);
            string offered = !inList ? "never" : owner == "NONE" ? "all" : owner;
            Row(csv, item.name, Get(item, "ItemType"), owner, Get(item, "ItemMaxLevel"), inList, offered);
        }
        var weapons = listed.Where(i => Get(i, "ItemType").ToString() == "WEAPON").Select(i => i.name).OrderBy(n => n).ToArray();
        CollectionAssert.AreEqual(Weapons.OrderBy(n => n).ToArray(), weapons, "the lab's weapon list is out of date");
    }
}

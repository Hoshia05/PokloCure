using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using Object = UnityEngine.Object;

public partial class BalanceLab
{
    const float BenchSeconds = 60f, Decide = 0.1f, SpawnRadius = 12f;
    const string CrowdEnemy = "MeleeDongja";

    class Tally
    {
        public float Damage;
        public int Hits, Kills, Wasted;
    }

    // One weapon (or, for the speed check, every shared weapon) against a crowd or Boss4, for 60 game seconds.
    // The player is a neutral stand-in (attack x1.0, 1% crit, no starting weapon), cannot die and does not move,
    // so weapons are compared on equal terms.
    IEnumerator Bench(Job job, Dictionary<string, StringBuilder> files)
    {
        bool speed = job.Kind == "speed";
        var rand = new System.Random(job.Seed * 7919);
        Time.captureDeltaTime = job.Step;   // before loading: no frame of a job runs on real time
        yield return LoadSelectScreen();

        Object neutral = Object.Instantiate((Object)Get(Manager, "_blueTiger"));
        Set(neutral, "BaseWeapon", null);
        Set(neutral, "AttackMultiplier", 1f);
        Set(neutral, "CriticalMultiplier", 0.01f);
        Set(neutral, "SpeedMultiplier", 1f);
        Set(neutral, "Health", 100f);
        FieldOf(neutral, "characterLabel").SetValue(neutral, Enum.ToObject(FieldOf(neutral, "characterLabel").FieldType, 0));

        UnityEngine.Random.InitState(job.Seed);
        Set(Manager, "Rand", new System.Random(job.Seed));
        Set(Manager, "_selectedCharacter", neutral);
        Call(Manager, "MoveToPlayScene");
        yield return WaitForRun();
        TakeOverInput();
        Time.captureDeltaTime = job.Step;
        ((MonoBehaviour)Stage).StopAllCoroutines();   // no spawns and no enemy strengthening
        var spawned = Get(Stage, "_spawnedBossWaves");
        var waves = (IList)Get(Stage, "_bossWaves");
        for (int i = 0; i < waves.Count; i++) Call(spawned, "Add", i);
        TurnOff(speed ? job.Variant == "alloff" ? "sound popups hitfx" : job.Variant.StartsWith("no") ? job.Variant : "" : _off);

        Component player = Player;
        Set(player, "DevInvulnerable", true);
        Set(player, "_expRequirement", float.MaxValue);   // no level-ups: no other weapons or upgrades
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Vector2 centre = player.transform.position;

        var items = Items().ToList();
        var weapons = new List<Object>();
        if (speed) weapons.AddRange(items.Where(i => Get(i, "ItemType").ToString() == "WEAPON" && Get(i, "characterLabel").ToString() == "NONE"));
        else weapons.AddRange(job.Weapon.Split('+').Select(w => items.First(i => i.name == w)));

        int level = job.Level == 0 ? Get<int>(weapons[0], "ItemMaxLevel") : job.Level;
        var names = new Dictionary<string, Tally>();
        foreach (Object weapon in weapons) names[ItemName(weapon)] = new Tally();
        // ShotgunHit's shockwave reports no weapon name; on the bench it can only come from the weapon under test.
        string shockName = ItemName(items.First(i => i.name == "ShotgunHitSO"));
        Tally shockwave = names.TryGetValue(shockName, out Tally shockTally) ? shockTally : names.Count == 1 ? names.Values.Single() : null;

        bool boss = !speed && job.Scenario == "boss";
        object enemyData = ((IEnumerable)Get(Manager, "EnemyList")).Cast<Object>().First(e => e.name == CrowdEnemy);
        object pool = ((IDictionary)Get(Stage, "_enemyPool"))[enemyData];
        var crowd = new List<Component>();
        Component bossScript = null;
        float maxHp = 0f;
        int supplied = 0;
        var hp = new HpTracker();

        Vector2 Around(float radius)
        {
            double a = rand.NextDouble() * Math.PI * 2;
            return centre + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * radius;
        }

        void Refill(bool start)
        {
            if (boss)
            {
                if (bossScript != null && !Get<bool>(bossScript, "_isDying")) return;
                object wave = waves[1];
                var go = Object.Instantiate((GameObject)Get(Manager, "BossPrefab"), Around(8f), Quaternion.identity);
                bossScript = go.GetComponent(T("BossScript"));
                Assert.AreEqual("Boss4", ((Object)Get(wave, "Boss")).name);
                Call(bossScript, "InitializeWithSO", Get(wave, "Boss"));
                Call(bossScript, "SetBuffMultiplier", Get<float>(wave, "Multiplier"));
                maxHp = Get<float>(bossScript, "_currentMaxHP");
                Set(Stage, "_currentEnemyCount", Get<int>(Stage, "CurrentEnemyCount") + 1);
                hp.Track(bossScript);
                supplied++;
                return;
            }
            crowd.RemoveAll(e => !e.gameObject.activeSelf || Get<bool>(e, "_isDying"));
            while (crowd.Count < job.Enemies)
            {
                var go = (GameObject)Call(pool, "Get");
                Call(Stage, "SetEnemyActive", go);
                go.transform.position = Around(start ? 3f + (float)rand.NextDouble() * (SpawnRadius - 3f) : SpawnRadius);
                Component enemy = go.GetComponent(T("EnemyScript"));
                crowd.Add(enemy);
                hp.Track(enemy);
                maxHp = Get<float>(enemy, "_currentMaxHP");
                supplied++;
            }
        }

        void Aim()
        {
            var targets = boss ? Enumerable.Repeat(bossScript, 1) : crowd.Where(e => e.gameObject.activeSelf);
            Component nearest = null;
            float best = float.MaxValue;
            foreach (Component target in targets)
            {
                float d = ((Vector2)target.transform.position - centre).sqrMagnitude;
                if (d < best) { best = d; nearest = target; }
            }
            if (nearest != null) Set(Control, "PlayerLineOfSight", ((Vector2)nearest.transform.position - centre).normalized);
        }

        // An exception thrown inside a game callback is only logged, so problems are counted and asserted afterwards.
        int unexplained = 0;
        var errors = new List<string>();
        Application.LogCallback onLog = (text, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(text);
        };
        Application.logMessageReceived += onLog;

        Action<string, float, bool> onDamage = (name, dealt, killed) =>
        {
            Tally tally = name == null ? shockwave : names.TryGetValue(name, out Tally t) ? t : null;
            if (tally == null) { unexplained++; return; }
            tally.Damage += dealt;
            tally.Hits++;
            float before = hp.HpBeforeHit(dealt);
            if (before < 0f) unexplained++;
            else if (LabLogic.IsWasted(before, maxHp)) tally.Wasted++;
            if (killed) tally.Kills++;
        };

        yield return Settle(job.Seed);
        Refill(true);
        Aim();
        yield return null;

        foreach (Object weapon in weapons)
        {
            Object item = weapon;
            if (job.Variant == "double" || job.Variant == "zero")
            {
                item = Object.Instantiate(weapon);   // a copy in memory; the asset is never touched
                item.name = weapon.name;
                Set(item, "DamageMultiplier", job.Variant == "zero" ? 0f : Get<float>(weapon, "DamageMultiplier") * 2f);
            }
            for (int i = 0; i < level; i++) Call(player, "ObtainItemSkill", item);
            if (job.Variant == "disabled")
                ((Behaviour)((IDictionary)Get(player, "Weapons"))[item]).enabled = false;
        }

        var recorders = job.Variant == "profile" ? PlayerLoopRecorders() : null;
        var totals = new Dictionary<string, double>();
        var damageEvent = T("EnemyScript").GetEvent("DevDamageDealt");
        damageEvent.AddEventHandler(null, onDamage);
        int frames = Mathf.RoundToInt(BenchSeconds / job.Step);
        int every = Mathf.Max(1, Mathf.RoundToInt(Decide / job.Step));
        int reached = 0, looks = 0;
        int enemyLayer = LayerMask.GetMask("Enemy");
        var clock = Stopwatch.StartNew();
        float began = Elapsed;
        for (int frame = 0; frame < frames; frame++)
        {
            if (frame % every == 0)
            {
                Refill(false);
                Aim();
                looks++;
                if (Physics2D.OverlapCircle(centre, 0.4f, enemyLayer) != null) reached++;
            }
            if (Get<GameObject>(Stage, "_BoxItemUI").activeSelf) Call(Stage, "EndBoxUI");   // Boss4 drops a box: take nothing
            Assert.AreEqual(1f, Time.timeScale, "the bench was paused");
            yield return null;
            if (recorders != null)
                foreach (var r in recorders)
                    totals[r.Key] = (totals.TryGetValue(r.Key, out double v) ? v : 0) + r.Value.LastValue / 1e6;
        }
        double wall = clock.Elapsed.TotalSeconds;
        damageEvent.RemoveEventHandler(null, onDamage);
        Application.logMessageReceived -= onLog;
        Assert.AreEqual(0, unexplained, $"{job.Id}: hits that could not be matched to a weapon and an enemy");
        Assert.IsEmpty(errors, job.Id + ": errors logged during the bench");
        Assert.AreEqual(BenchSeconds, Elapsed - began, 0.5f, "game time");

        var csv = Csv(files, "bench.csv", "plan", "kind", "weapon", "level", "scenario", "variant", "step", "seed", "enemies",
            "damage", "dps", "kills", "hits", "wasted_hits", "enemies_supplied", "enemy_at_player_share", "wall_seconds", "held");
        foreach (var pair in names)
        {
            Object weapon = weapons.First(w => ItemName(w) == pair.Key);
            Tally t = pair.Value;
            Row(csv, job.Plan, job.Kind, weapon.name, job.Level == 0 ? "max" : job.Level.ToString(), boss ? "boss" : "crowd", job.Variant,
                job.Step, job.Seed, boss ? 1 : job.Enemies, t.Damage, t.Damage / BenchSeconds, t.Kills, t.Hits, t.Wasted, supplied, (float)reached / looks, wall, speed ? "all shared" : job.Weapon);
        }
        if (recorders != null)
        {
            var profile = Csv(files, "profile.csv", "player_loop_step", "total_ms", "share_of_wall");
            foreach (var pair in totals.OrderByDescending(p => p.Value).Take(15))
                Row(profile, pair.Key, pair.Value, pair.Value / (wall * 1000));
            foreach (var r in recorders) r.Value.Dispose();
        }
    }

    static System.Reflection.FieldInfo FieldOf(object target, string name) => target.GetType().GetField(name);

    static Dictionary<string, ProfilerRecorder> PlayerLoopRecorders()
    {
        string[] phases = { "Initialization.", "EarlyUpdate.", "FixedUpdate.", "PreUpdate.", "Update.", "PreLateUpdate.", "PostLateUpdate." };
        var handles = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(handles);
        var recorders = new Dictionary<string, ProfilerRecorder>();
        foreach (var handle in handles)
        {
            var description = ProfilerRecorderHandle.GetDescription(handle);
            if (description.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds || !phases.Any(description.Name.StartsWith)) continue;
            recorders[description.Name] = ProfilerRecorder.StartNew(description.Category, description.Name);
        }
        return recorders;
    }
}

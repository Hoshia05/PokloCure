using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

public partial class BalanceLab
{
    const float RunEnd = 1080f, WindowSeconds = 30f;
    const float CircleRate = 0.5f;                       // bot A, radians per game second (a lap in 12.6 s)
    const float Danger = 6f, Margin = 8f;                // bot B

    class Boss
    {
        public Component Script;
        public string Name;
        public float Spawned, Killed = -1f;
    }

    // One run on the real stage. Nothing is healed or killed for the bot.
    IEnumerator FullRun(Job job, Dictionary<string, StringBuilder> files)
    {
        var clock = Stopwatch.StartNew();
        var botRand = new System.Random(job.Seed);       // its own stream, so choices don't shift the game's
        yield return LoadSelectScreen();
        UnityEngine.Random.InitState(job.Seed);
        Set(Manager, "Rand", new System.Random(job.Seed));

        var errors = new List<(float time, string text)>();
        float time = 0f;
        Application.LogCallback onLog = (text, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors.Add((time, text + " | " + (stack ?? "").Split('\n').FirstOrDefault()));
        };
        Application.logMessageReceived += onLog;

        FindButton("Select" + job.Character).onClick.Invoke();
        yield return WaitForRun();
        TakeOverInput();
        Time.captureDeltaTime = job.Step;
        TurnOff(_off);

        Component player = Player, stage = Stage, control = Control;
        var area = Get<Collider2D>(stage, "_spawnArea").bounds;
        var items = Items().ToList();
        var assetByName = items.ToDictionary(ItemName, i => i.name);

        var damage = new Dictionary<string, Tally>();
        Action<string, float, bool> onDamage = (name, dealt, killed) =>
        {
            string asset = name == null ? "ShotgunHitSO" : assetByName.TryGetValue(name, out string a) ? a : name;
            if (!damage.TryGetValue(asset, out Tally t)) damage[asset] = t = new Tally();
            t.Damage += dealt;
            t.Hits++;
            if (killed) t.Kills++;
        };
        var damageEvent = T("EnemyScript").GetEvent("DevDamageDealt");
        damageEvent.AddEventHandler(null, onDamage);

        var enemyFilter = ContactFilter2D.noFilter;
        enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
        var fieldFilter = ContactFilter2D.noFilter;
        fieldFilter.SetLayerMask(LayerMask.GetMask("Default"));
        var near = new Collider2D[1024];
        var projectileOwner = new Dictionary<Component, string>();

        // What hit the player: the enemy that just restarted its contact timer, otherwise a projectile.
        string lastHit = "", pendingSource = null;
        float hpBeforeHit = 0f;
        UnityAction onHit = () =>
        {
            hpBeforeHit = Get<float>(player, "_characterCurrentHP");
            Vector2 at = player.transform.position;
            int n = Physics2D.OverlapCircle(at, 8f, enemyFilter, near);
            string source = null;
            for (int i = 0; i < n && source == null; i++)
                if (near[i].TryGetComponent(T("EnemyScript"), out Component e) &&
                    Mathf.Abs(Get<float>(e, "_nextContactHitTime") - (Time.time + 0.5f)) < 0.001f)
                    source = Get<Object>(e, "_enemyData").name;
            if (source == null)
            {
                Component shot = Object.FindObjectsByType(T("EnemyProjectileScript")).Cast<Component>()
                    .OrderBy(p => ((Vector2)p.transform.position - at).sqrMagnitude).FirstOrDefault();
                source = shot != null && projectileOwner.TryGetValue(shot, out string owner)
                    ? owner + " (projectile)" : "projectile";
            }
            pendingSource = source;
        };
        var takeDamage = (UnityEvent)Get(player, "onTakeDamage");
        takeDamage.AddListener(onHit);

        var taken = new List<float>();
        var enemiesEnd = new List<int>();
        var enemiesSum = new List<long>();
        var samples = new List<int>();
        var bosses = new List<Boss>();
        var levels = new Dictionary<string, int>();
        var itemRows = Csv(files, "items.csv", "character", "bot", "seed", "time", "item", "level");
        float totalTaken = 0f;

        void Inventory()
        {
            var owned = new List<object>();
            object basic = Get(player, "_basicWeapon");
            if (basic != null) owned.Add(basic);
            foreach (string slot in new[] { "Weapons", "Items", "Skills" })
                owned.AddRange(((IDictionary)Get(player, slot)).Values.Cast<object>());
            foreach (object item in owned)
            {
                string name = ((Object)Get(item, "ItemData")).name;
                int level = Get<int>(item, "CurrentLevel");
                if (levels.TryGetValue(name, out int before) && before == level) continue;
                levels[name] = level;
                Row(itemRows, job.Character, job.Bot, job.Seed, time, name, level);
            }
        }

        int every = Mathf.Max(1, Mathf.RoundToInt(Decide / job.Step));
        var stuck = new StuckDetector(job.Step);
        string stuckReason = "", ending = "", killer = "";
        float stuckTime = -1f;
        int frame = 0, levelNow = 1, levelUps = 0, boxes = 0;
        Inventory();

        while (ending == "")
        {
            yield return null;
            frame++;
            time = Get<float>(stage, "_currentTime");
            int window = (int)(time / WindowSeconds);
            while (taken.Count <= window && taken.Count < (int)(RunEnd / WindowSeconds))
            {
                taken.Add(0f); enemiesEnd.Add(0); enemiesSum.Add(0); samples.Add(0);
            }
            window = Mathf.Min(window, taken.Count - 1);

            bool dead = Get<bool>(player, "IsDead");
            if (pendingSource != null)
            {
                float lost = Mathf.Clamp(hpBeforeHit - Get<float>(player, "_characterCurrentHP"), 0f, Mathf.Max(0f, hpBeforeHit));
                taken[window] += lost;
                totalTaken += lost;
                lastHit = pendingSource;
                pendingSource = null;
            }
            if (dead) { ending = "death"; killer = lastHit; break; }
            if (time >= RunEnd) { ending = "reached 18:00"; break; }

            levelNow = Get<int>(player, "_level");
            var boxUI = Get<GameObject>(stage, "_BoxItemUI");
            string open = Get<bool>(stage, "IsLevelUpOpen") ? "levelup" : boxUI.activeSelf ? "box" : null;
            string reason = stuck.Feed(time, open, Time.timeScale, levelNow);
            if (reason != null)
            {
                stuckReason = reason;
                stuckTime = time;
                ending = "stuck";
                break;
            }

            if (open == "levelup")
            {
                Component list = Get<GameObject>(stage, "_levelUPUI").GetComponent(T("LvlUPListScript"));
                var choices = Get<List<GameObject>>(list, "_itemList")
                    .Select(c => c.GetComponent(T("LvlUpChoiceScript")))
                    .Where(c => Get<int>(c, "_currentCost") <= Get<int>(stage, "CoinCount")).ToList();
                if (choices.Count > 0) Call(choices[botRand.Next(choices.Count)], "SelectThisChoice");
                else Call(stage, "LevelUpSkip");
                levelUps++;
                Inventory();
                continue;
            }
            if (open == "box")
            {
                Component ui = boxUI.GetComponent(T("BoxItemUIScript"));
                Call(ui, "PullRandomItem");
                if (boxUI.activeSelf) Call(ui, "TakeButtonClick");
                boxes++;
                Inventory();
                continue;
            }

            int count = Get<int>(stage, "CurrentEnemyCount");
            enemiesEnd[window] = count;
            enemiesSum[window] += count;
            samples[window]++;

            foreach (Boss boss in bosses.Where(b => b.Killed < 0f))
                if (boss.Script == null || Get<bool>(boss.Script, "_isDying")) boss.Killed = time;

            if (frame % every != 0) continue;

            foreach (Component script in Bosses())
                if (bosses.All(b => b.Script != script))
                    bosses.Add(new Boss { Script = script, Name = Get<Object>(script, "_enemyData").name, Spawned = time });

            var shots = Object.FindObjectsByType(T("EnemyProjectileScript")).Cast<Component>().ToList();
            var live = new HashSet<Component>(shots.Where(s => s.gameObject.activeInHierarchy));
            foreach (Component gone in projectileOwner.Keys.Where(k => !live.Contains(k)).ToList()) projectileOwner.Remove(gone);
            foreach (Component shot in shots)
            {
                if (projectileOwner.ContainsKey(shot)) continue;
                int n = Physics2D.OverlapCircle(shot.transform.position, 6f, enemyFilter, near);
                string owner = near.Take(n)
                    .Select(c => c.GetComponent(T("EnemyScript")))
                    .Where(e => e != null && Get<float>(e, "_rangedAttackDistance") > 0f)
                    .OrderBy(e => (e.transform.position - shot.transform.position).sqrMagnitude)
                    .Select(e => Get<Object>(e, "_enemyData").name).FirstOrDefault();
                if (owner != null) projectileOwner[shot] = owner;
            }

            Vector2 position = player.transform.position;
            int found = Physics2D.OverlapCircle(position, 30f, enemyFilter, near);
            Vector2 nearest = default, away = default;
            float best = float.MaxValue;
            bool threatened = false;
            for (int i = 0; i < found; i++)
            {
                Vector2 offset = (Vector2)near[i].transform.position - position;
                float d = offset.magnitude;
                if (d < best) { best = d; nearest = offset; }
                if (job.Bot != "B") continue;
                bool isBoss = near[i].TryGetComponent(T("BossScript"), out _);
                if (d - near[i].bounds.extents.x >= (isBoss ? Danger * 1.5f : Danger)) continue;
                threatened = true;
                away -= offset.normalized * ((isBoss ? 5f : 1f) / Mathf.Max(d * d, 0.25f));
            }
            if (found > 0) Set(control, "PlayerLineOfSight", nearest.normalized);

            Vector2 move;
            if (job.Bot == "A")
                move = new Vector2(Mathf.Cos(time * CircleRate), Mathf.Sin(time * CircleRate));
            else
            {
                foreach (Component shot in shots)
                {
                    Vector2 offset = (Vector2)shot.transform.position - position;
                    if (offset.magnitude >= Danger) continue;
                    threatened = true;
                    away -= offset.normalized / Mathf.Max(offset.sqrMagnitude, 0.25f);
                }
                move = away;
                if (!threatened)
                {
                    // Safe: fetch the nearest thing lying on the ground (experience, coins, food, boxes).
                    int lying = Physics2D.OverlapCircle(position, 30f, fieldFilter, near);
                    float closest = float.MaxValue;
                    for (int i = 0; i < lying; i++)
                    {
                        if (!near[i].CompareTag("FieldItem") && near[i].GetComponent(T("FieldBoxScript")) == null) continue;
                        Vector2 offset = (Vector2)near[i].transform.position - position;
                        if (offset.sqrMagnitude >= closest) continue;
                        closest = offset.sqrMagnitude;
                        move = offset;
                    }
                }
                move = move.normalized;
                // Stay inside the map.
                if (position.x < area.min.x + Margin) move.x += 1.5f;
                if (position.x > area.max.x - Margin) move.x -= 1.5f;
                if (position.y < area.min.y + Margin) move.y += 1.5f;
                if (position.y > area.max.y - Margin) move.y -= 1.5f;
            }
            Set(control, "PlayerMovement", Vector2.ClampMagnitude(move, 1f).normalized);
        }

        damageEvent.RemoveEventHandler(null, onDamage);
        takeDamage.RemoveListener(onHit);
        Application.logMessageReceived -= onLog;
        if (errors.Count > 0 && stuckReason == "")
        {
            stuckReason = "an error was logged";
            stuckTime = errors[0].time;
        }

        Row(Csv(files, "run.csv", "character", "bot", "seed", "step", "ending", "end_time", "last_hit_by", "level", "level_ups",
                "boxes", "kills", "damage_taken", "stuck_reason", "stuck_time", "errors", "wall_seconds"),
            job.Character, job.Bot, job.Seed, job.Step, ending, time, killer, levelNow, levelUps,
            boxes, Get<int>(stage, "_killCount"), totalTaken, stuckReason, stuckTime < 0 ? "" : F(stuckTime), errors.Count, clock.Elapsed.TotalSeconds);
        var windows = Csv(files, "windows.csv", "character", "bot", "seed", "window_start", "damage_taken", "enemies_at_end", "enemies_mean");
        for (int w = 0; w < taken.Count; w++)
            Row(windows, job.Character, job.Bot, job.Seed, w * WindowSeconds, taken[w], enemiesEnd[w],
                samples[w] == 0 ? 0 : (float)enemiesSum[w] / samples[w]);
        var weaponRows = Csv(files, "damage.csv", "character", "bot", "seed", "source", "damage", "hits", "kills");
        foreach (var pair in damage.OrderByDescending(p => p.Value.Damage))
            Row(weaponRows, job.Character, job.Bot, job.Seed, pair.Key, pair.Value.Damage, pair.Value.Hits, pair.Value.Kills);
        var bossRows = Csv(files, "bosses.csv", "character", "bot", "seed", "boss", "spawned", "killed");
        foreach (Boss boss in bosses)
            Row(bossRows, job.Character, job.Bot, job.Seed, boss.Name, boss.Spawned, boss.Killed < 0 ? "" : F(boss.Killed));
        var errorRows = Csv(files, "errors.csv", "character", "bot", "seed", "time", "error");
        foreach (var (at, text) in errors.Take(50))
            Row(errorRows, job.Character, job.Bot, job.Seed, at, text);
    }
}

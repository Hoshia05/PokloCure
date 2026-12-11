using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// Headless balance check: a typical build fights each boss on the real scene (real weapons, real boss data).
// Target time-to-kill is 20-45 s. Tune boss HP in the Boss*.asset files, not in code.
public class BossBalanceTests : GameDriver
{
    const float MinTtk = 20f, MaxTtk = 45f, Cap = 150f;

    // (item asset name, level). Roughly what a player owns at that time; level 1 = the item as obtained.
    static readonly (string item, int level)[] Build5 =
        { ("YeomRockGunSO", 4), ("ShotgunSO", 2), ("AttackUpgradeSO", 2) };
    static readonly (string item, int level)[] Build10 =
        { ("YeomRockGunSO", 6), ("ShotgunSO", 4), ("TomahawkSO", 3), ("AttackUpgradeSO", 4) };
    static readonly (string item, int level)[] Build15 =
        { ("YeomRockGunSO", 7), ("ShotgunSO", 5), ("TomahawkSO", 5), ("AttackUpgradeSO", 6), ("CriticalUpgradeSO", 4) };

    [UnityTest, Timeout(600000)] public IEnumerator Boss3_At5Min_TimeToKill() => Fight(0, Build5);
    [UnityTest, Timeout(600000)] public IEnumerator Boss4_At10Min_TimeToKill() => Fight(1, Build10);
    [UnityTest, Timeout(600000)] public IEnumerator Boss5_At15Min_TimeToKill() => Fight(2, Build15);

    IEnumerator Fight(int index, (string item, int level)[] build)
    {
        yield return StartRun();
        TakeOverInput();
        ((MonoBehaviour)Stage).StopAllCoroutines();   // no trash mobs soaking shots; the boss is the only target
        var list = ((IEnumerable)Get(Manager, "ItemList")).Cast<Object>().ToList();
        foreach (var (item, level) in build)
        {
            Object so = list.First(o => o.name == item);
            int calls = item == "YeomRockGunSO" ? level - 1 : level;   // the starter weapon is already owned at level 1
            for (int i = 0; i < calls; i++) Call(Player, "ObtainItemSkill", so);
        }
        yield return null;

        var waves = (IList)Get(Stage, "_bossWaves");
        var spawned = Get(Stage, "_spawnedBossWaves");
        for (int i = 0; i < waves.Count; i++) Call(spawned, "Add", i);
        Set(Player, "DevInvulnerable", true);
        bool ok = false;
        for (int tries = 0; tries < 20 && !ok; tries++) { ok = (bool)Call(Stage, "TrySpawnBoss", waves[index]); }
        Assert.IsTrue(ok, "boss did not spawn");
        Component boss = Bosses().Single();
        float hp = Get<float>(boss, "_currentMaxHP");

        float start = Elapsed;
        while (!Get<bool>(boss, "_isDying"))
        {
            Assert.Less(Elapsed - start, Cap, $"Boss still alive after {Cap}s (HP left {Get<float>(boss, "_currentHP")}/{hp})");
            HealPlayer();
            Vector2 toBoss = (Vector2)boss.transform.position - (Vector2)Player.transform.position;
            Set(Control, "PlayerLineOfSight", toBoss.normalized);
            yield return null;
        }
        float ttk = Elapsed - start;
        Debug.Log($"[BALANCE] wave{index} hp={hp} ttk={ttk:F1}s");
        Assert.That(ttk, Is.InRange(MinTtk, MaxTtk), $"wave {index}: HP {hp}, time to kill {ttk:F1}s");
    }
}

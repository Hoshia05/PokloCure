using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// Killing a boss must pay out like a normal kill, and every reward must actually reach the player.
// Chance-based drops (burger, coin) are forced with a fixed Rand so each one is asserted, not hoped for.
public class BossRewardTests : GameDriver
{
    // Always returns the lowest allowed value: burger and coin rolls pass, coin value is 3.
    class LowRand : System.Random
    {
        public override int Next(int minValue, int maxValue) => minValue;
        public override double NextDouble() => 0.5;
    }

    static List<Component> Active(string type) =>
        Object.FindObjectsByType(T(type)).Cast<Component>().ToList();

    [UnityTest, Timeout(300000)] public IEnumerator Boss3_KillPaysTheFullRewardChain() => RewardChain(0, "Boss3");
    [UnityTest, Timeout(300000)] public IEnumerator Boss4_KillPaysTheFullRewardChain() => RewardChain(1, "Boss4");
    [UnityTest, Timeout(300000)] public IEnumerator Boss5_KillPaysTheFullRewardChain() => RewardChain(2, "Boss5");

    IEnumerator RewardChain(int index, string asset)
    {
        yield return StartRun();
        TakeOverInput();
        ((Behaviour)Get(Player, "_basicWeapon")).enabled = false;
        ((MonoBehaviour)Stage).StopAllCoroutines();   // no trash mobs: every count below belongs to the boss

        // a kill-based skill, to prove boss kills feed it
        var itemList = ((IEnumerable)Get(Manager, "ItemList")).Cast<Object>().ToList();
        Call(Player, "ObtainItemSkill", itemList.First(o => o.name == "BlueTigerSkill1SO"));
        yield return null;
        float attackBefore = Get<float>(Player, "CurrentAttackMultiplier");

        var waves = (IList)Get(Stage, "_bossWaves");
        var spawned = Get(Stage, "_spawnedBossWaves");
        for (int i = 0; i < waves.Count; i++) Call(spawned, "Add", i);
        bool ok = false;
        for (int tries = 0; tries < 20 && !ok; tries++) ok = (bool)Call(Stage, "TrySpawnBoss", waves[index]);
        Assert.IsTrue(ok, "boss did not spawn");
        Component boss = Bosses().Single();
        Assert.AreEqual(asset, Get<Object>(boss, "_enemyData").name);

        Set(Player, "DevInvulnerable", true);
        boss.transform.position = (Vector2)Player.transform.position + Vector2.left * 12f;
        Physics2D.SyncTransforms();
        ((Behaviour)boss).enabled = false;   // it must not walk onto its own drops

        float expValue = Get<float>(boss, "_dropExpValue");
        Assert.Greater(expValue, 0f, "Boss has no EXP value to drop");
        int kills = Get<int>(Stage, "_killCount");
        int enemies = Get<int>(Stage, "CurrentEnemyCount");
        int level = Get<int>(Player, "_level");
        float exp = Get<float>(Player, "_currentExperience");
        int fired = 0;
        ((UnityEvent)Get(Stage, "onEnemyKilled")).AddListener(() => fired++);
        var oldRand = Get(Manager, "Rand");
        Vector2 deathPosition = boss.transform.position;
        try
        {
            Set(Manager, "Rand", new LowRand());
            ((Behaviour)boss).enabled = true;
            Kill(boss);
            yield return WaitUntil(() => boss == null, 10f, "boss to be removed");
        }
        finally
        {
            Set(Manager, "Rand", oldRand);
        }

        // the counters
        Assert.AreEqual(kills + 1, Get<int>(Stage, "_killCount"), "Kill counter");
        Assert.AreEqual(1, fired, "onEnemyKilled");
        Assert.AreEqual(enemies - 1, Get<int>(Stage, "CurrentEnemyCount"), "Live enemy count");
        Assert.AreEqual(attackBefore + 0.01f, Get<float>(Player, "CurrentAttackMultiplier"), 1e-4f, "Kill-based skill did not react to the boss kill");

        // the drops exist
        // only what dropped at the boss: the scene has its own stray pickups
        List<Component> NearBoss(string type) =>
            Active(type).Where(c => Vector2.Distance(c.transform.position, deathPosition) < 3f).ToList();
        var expItems = NearBoss("ExpItemScript");
        var coins = NearBoss("DiamondScript");
        var burgers = NearBoss("FoodItemScript");
        var boxes = NearBoss("FieldBoxScript");
        Assert.AreEqual(1, expItems.Count, "EXP drop");
        Assert.AreEqual(expValue, Get<float>(expItems[0], "_expValue"), 1e-3f, "EXP drop value");
        Assert.AreEqual(1, coins.Count, "Coin drop");
        Assert.AreEqual(1, burgers.Count, "Burger drop");
        Assert.AreEqual(1, boxes.Count, "Treasure box drop");

        Vector2 playerPosition = Player.transform.position;

        // coin pickup pays coins
        int coinsBefore = Coins;
        coins[0].transform.position = playerPosition;
        Physics2D.SyncTransforms();
        yield return WaitUntil(() => Coins > coinsBefore, 3f, "coin pickup");
        Assert.AreEqual(coinsBefore + 3, Coins);

        // burger pickup heals
        float maxHP = Get<float>(Player, "CurrentCharacterMaxHP");
        Set(Player, "_characterCurrentHP", maxHP * 0.5f);
        burgers[0].transform.position = playerPosition;
        Physics2D.SyncTransforms();
        yield return WaitUntil(() => Get<float>(Player, "_characterCurrentHP") > maxHP * 0.5f, 3f, "burger pickup");

        // the chest is still there and opens
        Assert.IsTrue(boxes[0] != null, "Treasure box vanished with the boss");
        boxes[0].transform.position = playerPosition;
        Physics2D.SyncTransforms();
        yield return WaitUntil(() => Time.timeScale == 0f, 3f, "treasure box window");
        Component ui = Get<GameObject>(Stage, "_BoxItemUI").GetComponent(T("BoxItemUIScript"));
        Call(ui, "PullRandomItem");
        Call(ui, "TakeButtonClick");
        Assert.AreEqual(1f, Time.timeScale);

        // EXP pickup reaches the player (it can also level them up)
        expItems[0].transform.position = playerPosition;
        Physics2D.SyncTransforms();
        yield return WaitUntil(() => Get<int>(Player, "_level") > level || Get<float>(Player, "_currentExperience") > exp, 3f, "EXP pickup");
        if (Get<int>(Player, "_level") == level)
            Assert.AreEqual(exp + expValue, Get<float>(Player, "_currentExperience"), 1e-3f, "EXP gained");
    }
}

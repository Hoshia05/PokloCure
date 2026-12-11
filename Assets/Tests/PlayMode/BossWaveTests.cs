using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class BossWaveTests : GameDriver
{
    static Component Box() => (Component)Object.FindAnyObjectByType(T("FieldBoxScript"));

    [UnityTest]
    public IEnumerator Wave1_Boss3_At5Minutes() => Wave(0, 300f, "Boss3");

    [UnityTest]
    public IEnumerator Wave2_Boss4_At10Minutes() => Wave(1, 600f, "Boss4");

    [UnityTest]
    public IEnumerator Wave3_Boss5_At15Minutes() => Wave(2, 900f, "Boss5");

    // Moves the stage clock to just before the milestone and lets the real Update() do the rest.
    IEnumerator Wave(int index, float time, string asset)
    {
        yield return StartRun();
        TakeOverInput();
        ((Behaviour)Get(Player, "_basicWeapon")).enabled = false;   // the boss must only die when the test says so

        var waves = (IList)Get(Stage, "_bossWaves");
        Assert.AreEqual(3, waves.Count);
        object wave = waves[index];
        Assert.AreEqual(time, Get<float>(wave, "TimeSeconds"));
        Assert.AreEqual(asset, Get<Object>(wave, "Boss").name);

        // earlier milestones count as already fought
        var spawned = Get(Stage, "_spawnedBossWaves");
        for (int i = 0; i < index; i++) Call(spawned, "Add", i);
        Set(Stage, "_currentTime", time - 2f);

        yield return RunFor(1f);
        Assert.IsEmpty(Bosses(), "Boss spawned early");

        yield return WaitUntil(() => { HealPlayer(); return Bosses().Count > 0; }, 3f, asset);
        Assert.That(Elapsed, Is.InRange(time, time + 3 * Step));
        Component boss = Bosses().Single();
        Assert.AreEqual(asset, Get<Object>(boss, "_enemyData").name);
        float distance = Vector2.Distance(boss.transform.position, Player.transform.position);
        Assert.That(distance, Is.InRange(15f, 31f), "Boss should appear in a ring around the player");
        Assert.IsTrue(Get<SpriteRenderer>(boss, "SpriteRenderer").sprite != null);

        yield return RunFor(1.5f);
        HealPlayer();
        Assert.AreEqual(1, Bosses().Count, "A milestone must spawn exactly one boss");
        Assert.Less(Vector2.Distance(boss.transform.position, Player.transform.position), distance - 1f, "Boss does not chase");

        // reaches the player and hurts on contact
        float maxHP = Get<float>(Player, "CurrentCharacterMaxHP");
        HealPlayer();
        yield return WaitUntil(() => Get<float>(Player, "_characterCurrentHP") < maxHP, 30f, "boss contact damage");
        HealPlayer();

        // move it away so the drops are not picked up on the spot
        boss.transform.position = (Vector2)Player.transform.position + Vector2.left * 12f;
        Physics2D.SyncTransforms();
        int kills = Get<int>(Stage, "_killCount");
        Kill(boss);
        yield return RunFor(1.2f);

        Assert.IsTrue(boss == null, "Dead boss was not removed");
        Assert.AreEqual(kills + 1, Get<int>(Stage, "_killCount"));
        Assert.GreaterOrEqual(Get<int>(Stage, "CurrentEnemyCount"), 0, "Enemy counter went negative");
        Assert.NotNull(Box(), "Boss dropped no treasure box");
        Assert.IsEmpty(Bosses(), "The milestone fired again after the boss died");

        // walking into the box opens the item window, and taking the item closes it
        Box().transform.position = Player.transform.position;
        Physics2D.SyncTransforms();
        yield return WaitUntil(() => Time.timeScale == 0f, 3f, "treasure box window");
        var boxUI = Get<GameObject>(Stage, "_BoxItemUI");
        Assert.IsTrue(boxUI.activeSelf);
        Component ui = boxUI.GetComponent(T("BoxItemUIScript"));
        Call(ui, "PullRandomItem");
        Call(ui, "TakeButtonClick");
        Assert.IsFalse(boxUI.activeSelf);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator BossKill_FiresOnEnemyKilled()
    {
        yield return StartRun();
        TakeOverInput();
        ((Behaviour)Get(Player, "_basicWeapon")).enabled = false;
        Set(Stage, "_currentTime", 298f);
        yield return WaitUntil(() => { HealPlayer(); return Bosses().Count > 0; }, 5f, "Boss3");
        Component boss = Bosses().Single();
        boss.transform.position = (Vector2)Player.transform.position + Vector2.left * 12f;

        int fired = 0;
        ((UnityEngine.Events.UnityEvent)Get(Stage, "onEnemyKilled")).AddListener(() => fired++);
        Kill(boss);
        yield return RunFor(1.2f);
        Assert.AreEqual(1, fired, "Boss death must raise StageManager.onEnemyKilled (kill-based buffs, drops)");
    }
}

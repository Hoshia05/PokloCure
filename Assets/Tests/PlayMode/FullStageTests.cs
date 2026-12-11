using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// One YeomRock run from 0:00 to 16:00 on the real scene. A simple bot aims at the nearest enemy,
// walks in a circle and resolves every window. HP is refilled each frame, so this checks that nothing
// breaks over a whole run; it says nothing about difficulty. Any error or exception log fails the test.
public class FullStageTests : GameDriver
{
    const float End = 960f;
    const float KillBossAfter = 30f;

    class BossRecord
    {
        public Component Script;
        public string Name;
        public float Spawned;
        public float Died = -1f;
        public bool Forced;
    }

    [UnityTest, Timeout(1800000), Category("Slow")]
    public IEnumerator YeomRock_FullStage_NoErrors_AllThreeBossesOnTime()
    {
        Random.InitState(20261211);
        yield return StartRun();
        Set(Manager, "Rand", new System.Random(20261211));
        TakeOverInput();

        var bosses = new List<BossRecord>();
        var enemyFilter = ContactFilter2D.noFilter;
        enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
        var near = new Collider2D[256];
        int frame = 0, levelUps = 0, boxes = 0, peakEnemies = 0;

        while (Elapsed < End)
        {
            Assert.Less(frame++, (int)(End / Step) * 2, "Stage clock stopped advancing at " + Elapsed);
            Assert.NotNull(Player, "Player gone at " + Elapsed);
            HealPlayer();

            if (LevelUpOpen)
            {
                ResolveLevelUp(levelUps++);
                yield return null;
                continue;
            }

            var boxUI = Get<GameObject>(Stage, "_BoxItemUI");
            if (boxUI.activeSelf)
            {
                Component ui = boxUI.GetComponent(T("BoxItemUIScript"));
                Call(ui, "PullRandomItem");
                if (boxUI.activeSelf) Call(ui, "TakeButtonClick");
                boxes++;
                yield return null;
                continue;
            }

            Assert.AreEqual(1f, Time.timeScale, "Game left paused with no window open at " + Elapsed);

            Vector2 position = Player.transform.position;
            float angle = Elapsed * 0.15f;
            Set(Control, "PlayerMovement", new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));

            if (frame % 5 == 0)
            {
                int count = Physics2D.OverlapCircle(position, 30f, enemyFilter, near);
                if (count > 0)
                {
                    Vector2 target = near.Take(count)
                        .Select(c => (Vector2)c.transform.position)
                        .OrderBy(p => (p - position).sqrMagnitude).First();
                    Set(Control, "PlayerLineOfSight", (target - position).normalized);
                }
            }

            peakEnemies = Mathf.Max(peakEnemies, Get<int>(Stage, "CurrentEnemyCount"));

            foreach (Component script in Bosses())
                if (bosses.All(b => b.Script != script))
                    bosses.Add(new BossRecord { Script = script, Name = Get<Object>(script, "_enemyData").name, Spawned = Elapsed });

            foreach (BossRecord boss in bosses.Where(b => b.Died < 0f))
            {
                if (boss.Script == null)
                    boss.Died = Elapsed;
                else if (Elapsed - boss.Spawned > KillBossAfter && !boss.Forced)
                {
                    boss.Forced = true;
                    Kill(boss.Script);
                }
            }

            yield return null;
        }

        var report = new StringBuilder("[FullStage] ");
        report.Append($"level {Get<int>(Player, "_level")}, level-ups {levelUps}, boxes {boxes}, kills {Get<int>(Stage, "_killCount")}, ")
              .Append($"peak enemies {peakEnemies}, coins {Coins}");
        foreach (BossRecord boss in bosses)
            report.Append($"; {boss.Name} at {boss.Spawned:F1}s, ")
                  .Append(boss.Died < 0f ? "still alive" : boss.Forced ? $"alive after {KillBossAfter}s (test killed it)" : $"killed by the bot in {boss.Died - boss.Spawned:F1}s");
        Debug.Log(report.ToString());
        TestContext.WriteLine(report.ToString());

        CollectionAssert.AreEqual(new[] { "Boss3", "Boss4", "Boss5" }, bosses.Select(b => b.Name).ToArray());
        for (int i = 0; i < 3; i++)
            Assert.That(bosses[i].Spawned, Is.InRange(300f * (i + 1), 300f * (i + 1) + 1f), bosses[i].Name);
        Assert.IsTrue(bosses.All(b => b.Died > 0f), "A boss never died");
        Assert.Greater(Get<int>(Stage, "_killCount"), 100);
        Assert.Greater(levelUps, 3);
    }

    // Mostly takes the first affordable choice; sometimes rerolls or skips so those paths run mid-fight too.
    static void ResolveLevelUp(int index)
    {
        Component list = Get<GameObject>(Stage, "_levelUPUI").GetComponent(T("LvlUPListScript"));
        if (index % 7 == 3)
            Call(Stage, "LevelUpReroll");
        if (index % 5 == 4)
        {
            Call(Stage, "LevelUpSkip");
            return;
        }

        foreach (GameObject choice in Get<List<GameObject>>(list, "_itemList").ToList())
        {
            Component script = choice.GetComponent(T("LvlUpChoiceScript"));
            if (Get<int>(script, "_currentCost") <= Coins)
            {
                Call(script, "SelectThisChoice");
                return;
            }
        }
        Call(Stage, "LevelUpSkip");
    }
}

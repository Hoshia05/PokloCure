using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// The one development-only event in the game code: what the lab counts as damage.
public class LabDamageEventTests : GameDriver
{
    [UnityTest]
    public IEnumerator DamageEvent_NeverReportsMoreThanTheHpThatWasLeft()
    {
        yield return StartRun();
        TakeOverInput();
        ((MonoBehaviour)Stage).StopAllCoroutines();

        var hits = new List<(string name, float dealt, bool killed)>();
        var info = T("EnemyScript").GetEvent("DevDamageDealt");
        Assert.NotNull(info, "EnemyScript.DevDamageDealt");
        Action<string, float, bool> handler = (n, d, k) => { if (n != null && n.StartsWith("lab-")) hits.Add((n, d, k)); };
        info.AddEventHandler(null, handler);
        try
        {
            Component enemy = SpawnEnemyAt("MeleeDongja", (Vector2)Player.transform.position + Vector2.right * 40f);
            yield return null;
            float hp = Get<float>(enemy, "_currentHP");
            Call(enemy, "TakeDamage", 5f, 0f, false, "lab-small", 0f);
            float left = Get<float>(enemy, "_currentHP");
            Call(enemy, "TakeDamage", 1000f, 0f, false, "lab-big", 0f);
            Call(enemy, "TakeDamage", 1000f, 0f, false, "lab-after-death", 0f);

            Assert.AreEqual(2, hits.Count, "a dying enemy takes no further damage");
            Assert.AreEqual(("lab-small", hp - left, false), hits[0]);
            Assert.AreEqual(("lab-big", left, true), hits[1]);
        }
        finally { info.RemoveEventHandler(null, handler); }
    }

    [UnityTest]
    public IEnumerator HpTracker_GivesTheHpOfTheEnemyThatWasHit()
    {
        yield return StartRun();
        TakeOverInput();
        ((MonoBehaviour)Stage).StopAllCoroutines();
        Vector2 far = (Vector2)Player.transform.position + Vector2.right * 40f;
        Component first = SpawnEnemyAt("MeleeDongja", far), second = SpawnEnemyAt("MeleeDongja", far + Vector2.up * 3f);
        yield return null;
        var tracker = new BalanceLab.HpTracker();
        tracker.Track(first);
        tracker.Track(second);
        float full = Get<float>(second, "_currentHP");

        Call(second, "TakeDamage", 4f, 0f, false, "lab-a", 0f);
        Assert.AreEqual(full, tracker.HpBeforeHit());
        float left = Get<float>(second, "_currentHP");
        Call(second, "TakeDamage", 1000f, 0f, false, "lab-b", 0f);
        Assert.AreEqual(left, tracker.HpBeforeHit());
    }

    // Evidence for the report: the game itself, not the lab, stops a damage multiplier of 0 from dealing 0.
    [UnityTest]
    public IEnumerator Game_AHitWithZeroDamageStillRemovesAtLeastOneHp()
    {
        yield return StartRun();
        TakeOverInput();
        ((MonoBehaviour)Stage).StopAllCoroutines();
        Component enemy = SpawnEnemyAt("MeleeDongja", (Vector2)Player.transform.position + Vector2.right * 40f);
        yield return null;
        for (int i = 0; i < 10; i++)
        {
            float before = Get<float>(enemy, "_currentHP");
            Call(enemy, "TakeDamage", 0f, 0f, false, "lab-zero", 0f);
            Assert.GreaterOrEqual(before - Get<float>(enemy, "_currentHP"), 1f);
        }
    }

    [UnityTest]
    public IEnumerator HitSource_NamesTheEnemyThatTouchedOrShotThePlayer()
    {
        yield return StartRun();
        TakeOverInput();
        ((MonoBehaviour)Stage).StopAllCoroutines();
        var source = new BalanceLab.HitSource(Player);
        Vector2 at = Player.transform.position;
        try
        {
            Component toucher = SpawnEnemyAt("MeleeDongja", at);
            string seen = null;
            for (int i = 0; i < 30 && seen == null; i++) { yield return null; seen = source.Take(); }
            Assert.AreEqual("MeleeDongja", seen);
            toucher.gameObject.SetActive(false);

            for (int i = 0; i < 20; i++)   // invulnerability ends
            {
                if (Get<bool>(Stage, "IsLevelUpOpen")) Call(Stage, "LevelUpSkip");
                yield return null;
                source.Take();
            }
            Component shooter = SpawnEnemyAt("NinjaDongja", at + Vector2.right * 5f);
            yield return null;
            Set(shooter, "_enemyLineOfSight", Vector2.left);   // aim the shot at the player
            Call(shooter, "ConductRangedAttack");
            seen = null;
            for (int i = 0; i < 60 && seen == null; i++)
            {
                if (Get<bool>(Stage, "IsLevelUpOpen")) Call(Stage, "LevelUpSkip");   // a paused game moves nothing
                yield return null;
                seen = source.Take();
            }
            Assert.AreEqual("NinjaDongja (projectile)", seen);
        }
        finally { source.Dispose(); }
    }
}

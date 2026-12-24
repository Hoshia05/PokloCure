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
}

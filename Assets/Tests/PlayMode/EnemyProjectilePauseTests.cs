using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;

public class EnemyProjectilePauseTests : GameDriver
{
    private GameObject SpawnOverlappingProjectile(float damage, Vector2 pos)
    {
        var go = new GameObject("TestEnemyProjectile");
        go.transform.position = pos;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 1.5f;
        var script = go.AddComponent(T("EnemyProjectileScript"));
        Call(script, "InitializeProjectile", damage);
        return go;
    }

    [UnityTest]
    public IEnumerator EnemyProjectile_OverlappingDuringPause_HitsOnceAfterResume()
    {
        yield return StartRun();
        // Ensure player is not invulnerable
        Set(Player, "isInvulnerable", false);
        float startHp = Get<float>(Player, "_characterCurrentHP");
        int hitCount = 0;
        Get<UnityEvent>(Player, "onTakeDamage").AddListener(() => hitCount++);

        // Pause the game (IsPaused = true), spawn overlapping projectile, and let a real
        // physics step fire OnTriggerEnter2D while paused (same-step race after modal opens).
        Get<UnityEvent>(Control, "PauseMenu").Invoke();
        yield return null;
        Assert.IsTrue(Get<bool>(Player, "IsPaused"));
        Assert.AreEqual(0f, Time.timeScale);

        GameObject proj = SpawnOverlappingProjectile(10f, Player.transform.position);
        Time.timeScale = 1f;
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Time.timeScale = 0f;

        Assert.AreEqual(0, hitCount, "Projectile must not hit while paused.");
        Assert.AreEqual(startHp, Get<float>(Player, "_characterCurrentHP"), "HP must not change while paused.");
        Assert.IsTrue(proj.activeSelf, "Projectile must remain active while paused so it is not lost.");

        // Resume gameplay; projectile is already overlapping the player (Enter already fired).
        FindButton("ResumeButton").onClick.Invoke();
        for (int i = 0; i < 5; i++)
            yield return new WaitForFixedUpdate();

        Assert.AreEqual(1, hitCount, "Pending overlapping projectile must hit exactly once after resume.");
        Assert.Less(Get<float>(Player, "_characterCurrentHP"), startHp, "Player HP must drop after resume hit.");
        Assert.IsFalse(proj != null && proj.activeSelf, "Projectile must deactivate after resolving hit.");
    }

    [UnityTest]
    public IEnumerator EnemyProjectile_OverlappingDuringPause_RespectsIFramesOnResume()
    {
        yield return StartRun();
        Set(Player, "isInvulnerable", true);
        float startHp = Get<float>(Player, "_characterCurrentHP");
        int hitCount = 0;
        Get<UnityEvent>(Player, "onTakeDamage").AddListener(() => hitCount++);

        Get<UnityEvent>(Control, "PauseMenu").Invoke();
        yield return null;

        GameObject proj = SpawnOverlappingProjectile(10f, Player.transform.position);
        Time.timeScale = 1f;
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        Time.timeScale = 0f;

        Assert.AreEqual(0, hitCount);
        Assert.IsTrue(proj.activeSelf);

        FindButton("ResumeButton").onClick.Invoke();
        for (int i = 0; i < 5; i++)
            yield return new WaitForFixedUpdate();

        Assert.AreEqual(0, hitCount, "Projectile must respect i-frames on resume.");
        Assert.AreEqual(startHp, Get<float>(Player, "_characterCurrentHP"));
        Assert.IsFalse(proj != null && proj.activeSelf, "Projectile must deactivate after resolving against i-frames.");
    }

    [UnityTest]
    public IEnumerator EnemyProjectile_DoesNotHitDeadPlayer()
    {
        yield return StartRun();
        Set(Player, "isInvulnerable", false);
        Set(Player, "IsDead", true);
        float startHp = Get<float>(Player, "_characterCurrentHP");
        int hitCount = 0;
        Get<UnityEvent>(Player, "onTakeDamage").AddListener(() => hitCount++);

        GameObject proj = SpawnOverlappingProjectile(10f, Player.transform.position);
        for (int i = 0; i < 5; i++)
            yield return new WaitForFixedUpdate();

        Assert.AreEqual(0, hitCount, "Projectile must not hit a dead player.");
        Assert.AreEqual(startHp, Get<float>(Player, "_characterCurrentHP"));

        Object.Destroy(proj);
    }
}

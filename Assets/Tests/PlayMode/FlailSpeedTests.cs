using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class FlailSpeedTests : GameDriver
{
    const float FineStep = 1f / 60f;

    [UnityTest]
    public IEnumerator Flail_Level2SpeedUpgrade_ShortensSwingAndResetsOnPooledReuse()
    {
        Time.captureDeltaTime = FineStep;
        yield return StartRun("SelectBlueTiger");
        TakeOverInput();
        Set(Player, "DevInvulnerable", true);
        ((MonoBehaviour)Stage).StopAllCoroutines();

        var itemList = (IEnumerable)Get(Manager, "ItemList");
        Object flailSo = itemList.Cast<Object>().First(i => i.name == "FlailSO");
        var flailPrefab = Get<GameObject>(flailSo, "ProjectileItemPrefab");
        var pool = T("ProjectilePool").GetProperty("Instance").GetValue(null);

        // BlueTiger's starting weapon (_basicWeapon) is FlailSO at level 1.
        Component controller = Get<Component>(Player, "_basicWeapon");
        Assert.NotNull(controller, "BlueTiger should start with Flail controller");
        Assert.AreEqual("FlailSO", Get<Object>(controller, "ItemData").name);
        Assert.AreEqual(1, Get<int>(controller, "CurrentLevel"));
        var projectiles = (IList)Get(controller, "CurrentProjectiles");

        float l1Elapsed = 0f;
        yield return WaitForLaunch(projectiles, "L1 flail launch");
        Component l1Flail = (Component)projectiles[0];
        Animator l1Anim = Get<Animator>(l1Flail, "_flailAnimation");
        Assert.NotNull(l1Anim, "FlailBehaviour._flailAnimation must be assigned");
        Assert.AreEqual(1.0f, l1Anim.GetFloat("animSpeed"), 0.001f, "L1 animSpeed should be 1.0");
        Assert.IsTrue(Get<bool>(controller, "_hasLaunchedSinceReset"), "Cooldown should wait for FlailParentEnd");

        while (l1Flail.gameObject.activeSelf && l1Elapsed < 2.0f)
        {
            l1Elapsed += FineStep;
            yield return null;
        }
        Assert.IsFalse(l1Flail.gameObject.activeSelf, "L1 flail should end via FlailParentEnd");
        Assert.IsFalse(Get<bool>(controller, "_hasLaunchedSinceReset"), "FlailParentEnd should reset cooldown");

        // Upgrade to level 2 (+20% speed -> animSpeed 1.2).
        Call(controller, "LevelUp");
        Assert.AreEqual(2, Get<int>(controller, "CurrentLevel"));
        Assert.AreEqual(1.2f, Get<float>(controller, "_currentSpeed"), 0.001f, "L2 _currentSpeed should be 1.2");

        float l2Elapsed = 0f;
        yield return WaitForLaunch(projectiles, "L2 flail launch");
        Component l2Flail = (Component)projectiles[0];
        Animator l2Anim = Get<Animator>(l2Flail, "_flailAnimation");
        Assert.AreSame(l1Flail.gameObject, l2Flail.gameObject, "L2 should reuse the pooled Flail instance");
        Assert.AreEqual(1.2f, l2Anim.GetFloat("animSpeed"), 0.001f, "L2 animSpeed should be 1.2");

        while (l2Flail.gameObject.activeSelf && l2Elapsed < 2.0f)
        {
            l2Elapsed += FineStep;
            yield return null;
        }
        Assert.IsFalse(l2Flail.gameObject.activeSelf, "L2 flail should end via FlailParentEnd");
        Assert.IsFalse(Get<bool>(controller, "_hasLaunchedSinceReset"), "FlailParentEnd should reset cooldown after L2 swing");

        Assert.Less(l2Elapsed, l1Elapsed - 0.1f,
            $"L2 swing ({l2Elapsed:F3}s) should be meaningfully shorter than L1 swing ({l1Elapsed:F3}s)");
        Assert.AreEqual(l1Elapsed / 1.2f, l2Elapsed, 0.08f,
            $"L2 swing ({l2Elapsed:F3}s) should be roughly L1/1.2 ({l1Elapsed / 1.2f:F3}s)");

        // Pooled reuse back at speed 1.0 should reset animSpeed from 1.2 back to 1.0.
        var reusedGo = (GameObject)Call(pool, "Get", flailPrefab, controller.transform, controller.transform.position);
        Assert.AreSame(l2Flail.gameObject, reusedGo, "Pool should hand back the same Flail instance");
        Component reusedFlail = reusedGo.GetComponent(T("FlailBehaviour"));
        Call(reusedFlail, "InitializeValue", controller, 11f, 3f, 10, 1.0f, 1, 1.0f, 0f, 0f);
        Animator reusedAnim = Get<Animator>(reusedFlail, "_flailAnimation");
        Assert.AreEqual(1.0f, reusedAnim.GetFloat("animSpeed"), 0.001f,
            "Reused pooled Flail must reset animSpeed back to 1.0");
        Call(reusedFlail, "DestroyProjectileImmediately");
    }

    static IEnumerator WaitForLaunch(IList projectiles, string label)
    {
        int maxFrames = Mathf.CeilToInt(3f / FineStep);
        while (projectiles.Count == 0)
        {
            Assert.Greater(maxFrames--, 0, "Timed out waiting for " + label);
            yield return null;
        }
    }
}

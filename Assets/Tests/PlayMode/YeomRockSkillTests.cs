using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

// YeomRock's hamburger skill: offered only to him, and a burger raises his attack (stacking to 3, expiring).
public class YeomRockSkillTests : GameDriver
{
    const string SkillAsset = "YRSkill1SO";

    static Object Skill() =>
        ((IEnumerable)Get(Manager, "ItemList")).Cast<Object>().First(o => o.name == SkillAsset);

    static float Attack => Get<float>(Player, "CurrentAttackMultiplier");

    [UnityTest, Timeout(300000)] public IEnumerator YeomRock_LevelUpOffersTheSkill() => Offered("SelectYeomRock", true);
    [UnityTest, Timeout(300000)] public IEnumerator BlueTiger_LevelUpNeverOffersTheSkill() => Offered("SelectBlueTiger", false);
    [UnityTest, Timeout(300000)] public IEnumerator GreenTiger_LevelUpNeverOffersTheSkill() => Offered("SelectGreenTiger", false);

    // Seeded draws through the real level-up picker with the run's real exempt list: reproducible, not luck.
    IEnumerator Offered(string character, bool expected)
    {
        yield return StartRun(character);
        TakeOverInput();
        object exemptList = Get(Stage, "ItemExemptList");
        var exempt = ((IEnumerable)exemptList).Cast<Object>().ToList();
        Object skill = Skill();
        Assert.AreEqual(!expected, exempt.Contains(skill), "Exempt list for " + character);

        Set(Manager, "Rand", new System.Random(7));
        int hits = 0;
        var pick = Manager.GetType().GetMethod("GetRandomItem");
        for (int i = 0; i < 4000; i++)
            if ((Object)pick.Invoke(Manager, new object[] { exemptList, false }) == skill) hits++;
        if (expected) Assert.Greater(hits, 0, "YeomRock's skill never came up in 4000 draws");
        else Assert.AreEqual(0, hits, "Another character was offered YeomRock's skill");
    }

    // The player-facing path: pick the skill in the real level-up window.
    [UnityTest, Timeout(300000)]
    public IEnumerator YeomRock_ChoosingTheSkillInTheLevelUpWindow_GivesIt()
    {
        yield return StartRun();
        TakeOverInput();
        Call(Player, "GainEXP", 0.5f + (float)System.Type.GetType("MathRelated, PokloCure.Core", true).GetMethod("GetNextExpRequirement").Invoke(null, new object[] { 1 }));
        yield return null;
        Assert.IsTrue(LevelUpOpen);

        Component list = Get<GameObject>(Stage, "_levelUPUI").GetComponent(T("LvlUPListScript"));
        Object skill = Skill();
        // Rerolling until the skill shows would be luck; seed the picker so the window offers it on the first roll.
        Component choice = null;
        for (int seed = 1; seed < 500 && choice == null; seed++)
        {
            Set(Manager, "Rand", new System.Random(seed));
            Call(list, "CreateLvlUpList");
            choice = Get<List<GameObject>>(list, "_itemList")
                .Select(c => c.GetComponent(T("LvlUpChoiceScript")))
                .FirstOrDefault(c => Get<Object>(c, "_itemSkillData") == skill);
            yield return null;
        }
        Assert.NotNull(choice, "No seed in 1..499 put the skill in the window");

        Call(choice, "SelectThisChoice");
        yield return null;
        Assert.NotNull(Call(Player, "CheckItemPossession", skill), "Skill was not given");
        Assert.IsFalse(LevelUpOpen);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator YeomRock_EatingBurgers_StacksTheAttackBuff_ThenItExpires()
    {
        yield return StartRun();
        TakeOverInput();
        // Isolate buff-expiry timing from gun kills triggering a level-up pause during the 15s wait.
        var basicWeapon = Get(Player, "_basicWeapon") as Behaviour;
        if (basicWeapon != null) basicWeapon.enabled = false;
        ((MonoBehaviour)Stage).StopAllCoroutines();

        float baseAttack = Attack;
        Call(Player, "ObtainItemSkill", Skill());
        yield return null;
        Assert.AreEqual(baseAttack, Attack, 1e-4f, "Owning the skill must not buff by itself");

        // first burger is a real pickup
        Call(Stage, "GetFoodItemFromPool", (Vector2)Player.transform.position);
        yield return WaitUntil(() => Attack > baseAttack, 3f, "burger pickup buff");
        Assert.AreEqual(baseAttack + 0.05f, Attack, 1e-4f, "1 burger");

        Call(Player, "HealHP", 0f, true);
        Assert.AreEqual(baseAttack + 0.10f, Attack, 1e-4f, "2 burgers");
        Call(Player, "HealHP", 0f, true);
        Assert.AreEqual(baseAttack + 0.15f, Attack, 1e-4f, "3 burgers");
        Call(Player, "HealHP", 0f, true);
        Assert.AreEqual(baseAttack + 0.15f, Attack, 1e-4f, "stack is capped at 3");

        Set(Player, "DevInvulnerable", true);
        float lastBurger = Elapsed;
        yield return WaitUntil(() => Mathf.Abs(Attack - baseAttack) < 1e-4f, 20f, "buff to expire");
        Assert.That(Elapsed - lastBurger, Is.InRange(14f, 16.5f), "Buff should last about 15 seconds");
        Assert.AreEqual(baseAttack, Attack, 1e-4f, "Buff did not expire after its duration");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator BurgerWithoutTheSkill_DoesNotChangeAttack()
    {
        yield return StartRun();
        TakeOverInput();
        float baseAttack = Attack;
        Call(Player, "HealHP", 0f, true);
        yield return null;
        Assert.AreEqual(baseAttack, Attack, 1e-4f);
    }
}

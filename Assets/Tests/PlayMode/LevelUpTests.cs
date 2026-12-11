using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class LevelUpTests : GameDriver
{
    static Component List() => Get<GameObject>(Stage, "_levelUPUI").GetComponent(T("LvlUPListScript"));
    static List<GameObject> Choices() => Get<List<GameObject>>(List(), "_itemList");
    static Button Reroll() => List().transform.Find("Reroll").GetComponent<Button>();
    static Button Skip() => List().transform.Find("Quit").GetComponent<Button>();
    static string Label(Button button) => button.GetComponentInChildren<TextMeshProUGUI>().text;

    // Starts with an empty purse (the scene gives starting coins) and exactly enough EXP for one level by default.
    static IEnumerator OpenLevelUp(int levels = 1)
    {
        yield return StartRun();
        TakeOverInput();
        Call(Stage, "GainCoins", -Coins);
        float exp = 0.5f;
        for (int level = 1; level <= levels; level++)
            exp += MathRelatedRequirement(level);
        Call(Player, "GainEXP", exp);
        yield return null;
        Assert.IsTrue(LevelUpOpen);
    }

    static Rect ScreenRect(Component component)
    {
        var corners = new Vector3[4];
        ((RectTransform)component.transform).GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    [UnityTest]
    public IEnumerator LevelUp_PausesAndOffersFourDifferentChoices()
    {
        yield return OpenLevelUp();
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual(4, Choices().Count);
        var names = Choices().Select(c => Get<Object>(c.GetComponent(T("LvlUpChoiceScript")), "_itemSkillData").name).ToList();
        CollectionAssert.AllItemsAreUnique(names);

        StringAssert.Contains("+25G", Label(Skip()));
        StringAssert.Contains("25G", Label(Reroll()));
        Assert.IsFalse(Reroll().interactable, "Reroll must be disabled with 0 coins");
    }

    [UnityTest]
    public IEnumerator LevelUpButtons_DoNotOverlapEachOtherOrTheChoices()
    {
        yield return OpenLevelUp();
        yield return null;
        Canvas.ForceUpdateCanvases();
        Assert.IsFalse(ScreenRect(Reroll()).Overlaps(ScreenRect(Skip())), "Reroll overlaps Skip");
        foreach (GameObject choice in Choices())
        {
            Assert.IsFalse(ScreenRect(choice.transform).Overlaps(ScreenRect(Reroll())), "Reroll overlaps a choice");
            Assert.IsFalse(ScreenRect(choice.transform).Overlaps(ScreenRect(Skip())), "Skip overlaps a choice");
        }
    }

    [UnityTest]
    public IEnumerator Reroll_ChargesAnEscalatingPrice_AndResetsAtTheNextLevel()
    {
        yield return OpenLevelUp();
        Call(Stage, "GainCoins", 100);
        Call(List(), "CreateLvlUpList");
        Assert.IsTrue(Reroll().interactable);

        GameObject first = Choices()[0];
        Reroll().onClick.Invoke();
        yield return null;
        Assert.AreEqual(75, Coins);
        StringAssert.Contains("50G", Label(Reroll()));
        Assert.IsTrue(first == null, "Old choices were not replaced");
        Assert.AreEqual(4, Choices().Count);

        Reroll().onClick.Invoke();
        yield return null;
        Assert.AreEqual(25, Coins);
        StringAssert.Contains("75G", Label(Reroll()));
        Assert.IsFalse(Reroll().interactable);
        Assert.IsTrue(LevelUpOpen);

        Skip().onClick.Invoke();
        yield return null;
        Assert.AreEqual(50, Coins);
        Call(Player, "GainEXP", 100000f);
        yield return null;
        StringAssert.Contains("25G", Label(Reroll()));
    }

    [UnityTest]
    public IEnumerator Skip_PaysCoins_ClosesTheWindow_AndResumes()
    {
        yield return OpenLevelUp();
        Skip().onClick.Invoke();
        yield return null;
        Assert.AreEqual(25, Coins);
        Assert.IsFalse(LevelUpOpen);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator Skip_WithEnoughExpLeft_OpensTheNextLevelUp()
    {
        yield return OpenLevelUp(2);

        Skip().onClick.Invoke();
        yield return null;
        Assert.IsTrue(LevelUpOpen, "Second queued level-up was lost");
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual(4, Choices().Count);

        Skip().onClick.Invoke();
        yield return null;
        Assert.IsFalse(LevelUpOpen);
        Assert.AreEqual(50, Coins);
        Assert.AreEqual(3, Get<int>(Player, "_level"));
    }

    static float MathRelatedRequirement(int level) =>
        (float)System.Type.GetType("MathRelated, PokloCure.Core", true).GetMethod("GetNextExpRequirement").Invoke(null, new object[] { level });

    [UnityTest]
    public IEnumerator ChoosingAnItem_GivesItAndResumes()
    {
        yield return OpenLevelUp();
        Call(Stage, "GainCoins", 100000);
        Component choice = Choices()[0].GetComponent(T("LvlUpChoiceScript"));
        Object item = Get<Object>(choice, "_itemSkillData");
        Call(choice, "SelectThisChoice");
        yield return null;
        Assert.IsFalse(LevelUpOpen);
        Assert.AreEqual(1f, Time.timeScale);
        // slot upgrades change a slot count instead of being held like the other items
        if (!item.name.Contains("SlotUpgrade"))
            Assert.NotNull(Call(Player, "CheckItemPossession", item), item.name + " was not given");
    }
}

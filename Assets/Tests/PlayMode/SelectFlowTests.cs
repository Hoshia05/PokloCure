using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class SelectFlowTests : GameDriver
{
    static TextMeshProUGUI Description()
    {
        Object script = Object.FindAnyObjectByType(T("ChracterSelectionDescriptionScript"));
        return Get<TextMeshProUGUI>(script, "_descriptionText");
    }

    [UnityTest]
    public IEnumerator YeomRockButton_IsTopmostUnderThePointer_AndHoverShowsItsDescription()
    {
        yield return LoadSelectScreen();
        yield return null;
        Button button = FindButton("SelectYeomRock");
        Assert.IsTrue(button.isActiveAndEnabled && button.IsInteractable());

        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)button.transform;
        Canvas canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Assert.IsNotEmpty(hits, "Nothing is clickable where the YeomRock button is drawn");
        Assert.AreEqual(button.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
            "Something else covers the YeomRock button: " + hits[0].gameObject.name);

        string before = Description().text;
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        StringAssert.Contains("염록", Description().text);
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Assert.AreEqual(before, Description().text);
    }

    [UnityTest]
    public IEnumerator ClickingYeomRock_StartsARunAsYeomRock_WithHisGunAndStats()
    {
        yield return StartRun();

        Object data = (Object)Get(Manager, "SelectedCharacter");
        Assert.AreEqual("YeomRock", data.name);
        Assert.AreEqual("YEOMROCK", Get(Player, "CharacterLabel").ToString());
        Assert.AreEqual(Get<float>(data, "Health"), Get<float>(Player, "CurrentCharacterMaxHP"));
        Assert.AreEqual(Get<float>(data, "Stamina"), Get<float>(Player, "_currentMaxStamina"));
        Assert.AreEqual(Get(data, "CharacterSprite"), Get<Image>(Stage, "_characterThumbnail").sprite);
        Assert.AreEqual("YRGunController", Get(Player, "_basicWeapon").GetType().Name);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator YeomRockGun_FiresAlongTheAim_AndKillsAnEnemy()
    {
        yield return StartRun();
        TakeOverInput();

        int kills = Get<int>(Stage, "_killCount");
        Vector2 player = Player.transform.position;
        Component enemy = SpawnEnemyAt("Mofu", player + Vector2.right * 8f);

        yield return WaitUntil(() => { HealPlayer(); return Get<int>(Stage, "_killCount") > kills; }, 30f, "YeomRock's gun to kill an enemy");
        Assert.IsTrue(enemy == null || Get<bool>(enemy, "_isDying"));
    }

    [UnityTest]
    public IEnumerator Dying_ReturnsToSelect_AndASecondRunStartsClean()
    {
        yield return StartRun();
        int startingCoins = Coins;
        Call(Stage, "GainCoins", 123);
        Set(Stage, "_currentTime", 299f);
        yield return WaitUntil(() => { HealPlayer(); return Bosses().Count == 1; }, 5f, "first boss");

        Call(Player, "TakeHit", 100000f);
        yield return null;
        Object prompt = Object.FindAnyObjectByType(T("GameOverPromptScript"));
        Assert.NotNull(prompt, "No game over prompt");
        Assert.AreEqual(0f, Time.timeScale);

        Call(prompt, "TitleScreenButton");
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == "SelectScreen", 5f, "SelectScreen");
        yield return null;
        Assert.AreEqual(1f, Time.timeScale);

        FindButton("SelectYeomRock").onClick.Invoke();
        yield return WaitForRun();
        yield return RunFor(2f);

        Assert.Less(Elapsed, 5f);
        Assert.AreEqual(startingCoins, Coins);
        Assert.IsEmpty(Bosses());
        Assert.AreEqual(0, Get<int>(Get(Stage, "_spawnedBossWaves"), "Count"));
    }

    [UnityTest]
    public IEnumerator TheTwoTigers_StillStartTheirOwnRuns()
    {
        yield return StartRun("SelectBlueTiger");
        Assert.AreEqual("BLUETIGER", Get(Player, "CharacterLabel").ToString());

        yield return StartRunAgain("SelectGreenTiger");
        Assert.AreEqual("GREENTIGER", Get(Player, "CharacterLabel").ToString());
    }

    static IEnumerator StartRunAgain(string method)
    {
        Call(Manager, "MoveToCharacterSelectionScreen");
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == "SelectScreen", 5f, "SelectScreen");
        yield return null;
        FindButton(method).onClick.Invoke();
        yield return WaitForRun();
    }
}

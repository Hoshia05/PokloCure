using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class BugFixReviewPlayTests : GameDriver
{
    [UnityTest]
    public IEnumerator SelectScreen_CenterOfEachCharacterPanel_RaycastsToItsOwnButton()
    {
        yield return LoadSelectScreen();
        yield return null;
        Canvas.ForceUpdateCanvases();

        foreach (string method in new[] { "SelectBlueTiger", "SelectGreenTiger", "SelectYeomRock" })
        {
            Button button = FindButton(method);
            Assert.IsTrue(button.isActiveAndEnabled && button.IsInteractable(), method + " not interactable");

            var rect = (RectTransform)button.transform;
            Canvas canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center))
            };

            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, $"Nothing hit at center of {method}");

            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.AreEqual(button.gameObject, handler,
                $"Center of {method} is blocked by '{hits[0].gameObject.name}'");
        }
    }

    [UnityTest]
    public IEnumerator SelectScreen_YeomRockHover_BrightensIconAndRestoresOnExit()
    {
        yield return LoadSelectScreen();
        yield return null;
        Canvas.ForceUpdateCanvases();

        Button button = FindButton("SelectYeomRock");
        Image icon = button.GetComponentsInChildren<Image>(true)
            .FirstOrDefault(i => i.name.Contains("아이콘"));
        Assert.NotNull(icon, "YeomRock icon Image not found under SelectYeomRock button");

        Color initialColor = icon.color;
        Assert.AreNotEqual(Color.white, initialColor, "Expected YeomRock icon to start dimmed before hover");

        var pointer = new PointerEventData(EventSystem.current);
        ExecuteEvents.ExecuteHierarchy(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        Assert.AreEqual(Color.white, icon.color, "Hovering YeomRock should brighten its icon to white");

        ExecuteEvents.ExecuteHierarchy(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Assert.AreEqual(initialColor, icon.color, "Unhovering YeomRock should restore its initial icon color");
    }

    [UnityTest]
    public IEnumerator HUD_KillCountIsActive_AndUpdatesOnEnemyKill()
    {
        yield return StartRun();
        TakeOverInput();

        var killText = Get<TextMeshProUGUI>(Stage, "_killCountText");
        Assert.NotNull(killText, "_killCountText missing on StageManager");
        Assert.IsTrue(killText.gameObject.activeInHierarchy, "KillCount HUD element should be active during a run");

        int killsBefore = Get<int>(Stage, "_killCount");
        Call(Stage, "UpdateKill", 10);
        Assert.AreEqual((killsBefore + 1).ToString(), killText.text, "KillCount text should update on kill");
    }

    [UnityTest]
    public IEnumerator FreshRun_StartsWith2000Gold()
    {
        yield return StartRun();
        Assert.AreEqual(2000, Coins, "A fresh run should start with 2000 gold");
    }

    [UnityTest]
    public IEnumerator LevelUp_DisabledRerollButton_DimsTextColor()
    {
        yield return StartRun();
        TakeOverInput();

        // Give enough EXP for level up
        float needed = 0.5f + (float)System.Type.GetType("MathRelated, PokloCure.Core", true)
            .GetMethod("GetNextExpRequirement").Invoke(null, new object[] { 1 });
        Call(Player, "GainEXP", needed);
        yield return null;
        Assert.IsTrue(LevelUpOpen, "Level-up screen should open");

        Component list = Get<GameObject>(Stage, "_levelUPUI").GetComponent(T("LvlUPListScript"));
        Button rerollBtn = Get<Button>(list, "_rerollButton");
        TextMeshProUGUI rerollText = Get<TextMeshProUGUI>(list, "_rerollButtonText");
        Assert.NotNull(rerollBtn, "Reroll button missing");
        Assert.NotNull(rerollText, "Reroll text missing");

        // Enabled state (starting gold >= 25)
        Assert.IsTrue(rerollBtn.interactable, "Reroll should be enabled with starting gold");
        Color enabledColor = rerollText.color;

        // Disabled state (0 gold)
        Set(Stage, "_coinCount", 0);
        Call(list, "RefreshRerollButtonState");
        Assert.IsFalse(rerollBtn.interactable, "Reroll should be disabled with 0 gold");
        Color disabledColor = rerollText.color;
        Assert.AreNotEqual(enabledColor, disabledColor, "Disabled reroll button text color should be dimmed");

        // Re-enabled state (restore gold)
        Set(Stage, "_coinCount", 500);
        Call(list, "RefreshRerollButtonState");
        Assert.IsTrue(rerollBtn.interactable, "Reroll should re-enable with 500 gold");
        Assert.AreEqual(enabledColor, rerollText.color, "Re-enabled reroll button text color should be restored");
    }

    [UnityTest]
    public IEnumerator BossSpawns_StartWithFullOpaqueBoundsOutsideCamera()
    {
        yield return StartRun();
        TakeOverInput();
        Set(Player, "DevInvulnerable", true);

        // Camera ortho size is 12; at 16:9 half-width is 21.333, half-height is 12.
        const float camHalfH = 12f;
        const float camHalfW = camHalfH * (16f / 9f);

        var waves = (System.Collections.IList)Get(Stage, "_bossWaves");
        object boss5Wave = waves[waves.Count - 1]; // largest boss (Boss5, SizeScale 4)
        Vector2 playerPos = Player.transform.position;

        // Check opaque half-extents of Boss5 (approx 4.24 world units, slightly more conservative than exact pixel scan)
        const float bossHalfExtent = 4.24f;

        for (int i = 0; i < 60; i++)
        {
            bool spawned = (bool)Call(Stage, "TrySpawnBoss", boss5Wave);
            Assert.IsTrue(spawned, $"TrySpawnBoss failed on iteration {i}");

            var bosses = Bosses();
            Assert.IsNotEmpty(bosses);
            Component boss = bosses[bosses.Count - 1];
            Vector2 pos = boss.transform.position;

            float dx = Mathf.Abs(pos.x - playerPos.x);
            float dy = Mathf.Abs(pos.y - playerPos.y);
            bool outsideX = (dx - bossHalfExtent) > camHalfW;
            bool outsideY = (dy - bossHalfExtent) > camHalfH;
            Assert.IsTrue(outsideX || outsideY,
                $"Boss5 spawned partially on-camera at offset ({dx:F2}, {dy:F2}) vs camera ({camHalfW:F2}, {camHalfH:F2})");

            Object.Destroy(boss.gameObject);
        }
    }
}

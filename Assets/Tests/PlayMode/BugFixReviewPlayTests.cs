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

    [UnityTest]
    public IEnumerator BossSpawns_ManySamples_AlwaysStartOutsideCamera()
    {
        yield return StartRun();
        TakeOverInput();
        Set(Player, "DevInvulnerable", true);

        const float camHalfH = 12f;
        const float camHalfW = camHalfH * (16f / 9f);
        const float bossHalfExtent = 4.24f;

        var waves = (System.Collections.IList)Get(Stage, "_bossWaves");
        object boss5Wave = waves[waves.Count - 1];
        Vector2 playerPos = Player.transform.position;

        int offscreenFailures = 0;
        Vector2 firstBadOffset = default;
        const int samples = 500;

        for (int i = 0; i < samples; i++)
        {
            bool spawned = (bool)Call(Stage, "TrySpawnBoss", boss5Wave);
            Assert.IsTrue(spawned, $"TrySpawnBoss failed on sample {i}");

            var bosses = Bosses();
            Assert.IsNotEmpty(bosses);
            Component boss = bosses[bosses.Count - 1];
            Vector2 pos = boss.transform.position;

            float dx = Mathf.Abs(pos.x - playerPos.x);
            float dy = Mathf.Abs(pos.y - playerPos.y);
            bool outsideX = (dx - bossHalfExtent) > camHalfW;
            bool outsideY = (dy - bossHalfExtent) > camHalfH;
            if (!outsideX && !outsideY)
            {
                if (offscreenFailures == 0)
                    firstBadOffset = new Vector2(dx, dy);
                offscreenFailures++;
            }

            Object.DestroyImmediate(boss.gameObject);
        }

        Assert.AreEqual(0, offscreenFailures,
            $"Boss5 spawned partially on-camera in {offscreenFailures}/{samples} samples (first bad offset {firstBadOffset.x:F2}, {firstBadOffset.y:F2} vs camera {camHalfW:F2}, {camHalfH:F2})");
    }

    [UnityTest]
    public IEnumerator BossSpawns_PlayerInMapCorner_StaysInBoundsAndOutsideCamera()
    {
        yield return StartRun();
        TakeOverInput();
        Set(Player, "DevInvulnerable", true);

        const float camHalfH = 12f;
        const float camHalfW = camHalfH * (16f / 9f);
        const float bossHalfExtent = 4.24f;

        Component spawnManager = Stage.GetComponent(T("EnemySpawnManager"));
        Vector2 mapMax = Get<Vector2>(spawnManager, "_max");
        Vector2 cornerPos = mapMax - new Vector2(2f, 2f);
        Player.transform.position = cornerPos;
        yield return null;

        var waves = (System.Collections.IList)Get(Stage, "_bossWaves");
        object boss5Wave = waves[waves.Count - 1];

        int offscreenFailures = 0;
        Vector2 firstBadOffset = default;
        const int spawns = 40;

        for (int i = 0; i < spawns; i++)
        {
            bool spawned = false;
            for (int frame = 0; frame < 30 && !spawned; frame++)
                spawned = (bool)Call(Stage, "TrySpawnBoss", boss5Wave);

            Assert.IsTrue(spawned, $"TrySpawnBoss never spawned in map corner on iteration {i}");

            var bosses = Bosses();
            Assert.IsNotEmpty(bosses);
            Component boss = bosses[bosses.Count - 1];
            Vector2 pos = boss.transform.position;

            bool inBounds = (bool)Call(spawnManager, "CheckIfIsInBounds", pos);
            Assert.IsTrue(inBounds, $"Boss5 spawned out of bounds at {pos} (map max {mapMax})");

            float dx = Mathf.Abs(pos.x - cornerPos.x);
            float dy = Mathf.Abs(pos.y - cornerPos.y);
            bool outsideX = (dx - bossHalfExtent) > camHalfW;
            bool outsideY = (dy - bossHalfExtent) > camHalfH;
            if (!outsideX && !outsideY)
            {
                if (offscreenFailures == 0)
                    firstBadOffset = new Vector2(dx, dy);
                offscreenFailures++;
            }

            Object.DestroyImmediate(boss.gameObject);
        }

        Assert.AreEqual(0, offscreenFailures,
            $"Boss5 in map corner spawned partially on-camera in {offscreenFailures}/{spawns} spawns (first bad offset {firstBadOffset.x:F2}, {firstBadOffset.y:F2} vs camera {camHalfW:F2}, {camHalfH:F2})");
    }

    [UnityTest]
    public IEnumerator BossSpawns_TrailingCameraShifted_StartsOutsideBothViews()
    {
        yield return StartRun();
        TakeOverInput();
        Set(Player, "DevInvulnerable", true);

        const float camHalfH = 12f;
        const float camHalfW = camHalfH * (16f / 9f);
        const float bossHalfExtent = 4.24f;

        var waves = (System.Collections.IList)Get(Stage, "_bossWaves");
        object boss5Wave = waves[waves.Count - 1];
        Vector2 playerPos = Player.transform.position;
        Camera cam = Camera.main;
        Assert.NotNull(cam, "Camera.main missing");

        Vector2[] shifts =
        {
            new Vector2(4f, 0f),
            new Vector2(-4f, 0f),
            new Vector2(0f, 3f),
            new Vector2(0f, -3f),
            new Vector2(4f, 3f),
            new Vector2(-4f, -3f),
        };

        int camFailures = 0;
        int playerFailures = 0;
        string firstFailure = "";
        const int samplesPerShift = 100;

        foreach (Vector2 shift in shifts)
        {
            for (int i = 0; i < samplesPerShift; i++)
            {
                // Move Camera.main directly before TrySpawnBoss in the same frame so Cinemachine does not pull it back.
                Vector2 camPos = playerPos + shift;
                cam.transform.position = new Vector3(camPos.x, camPos.y, cam.transform.position.z);

                bool spawned = (bool)Call(Stage, "TrySpawnBoss", boss5Wave);
                Assert.IsTrue(spawned, $"TrySpawnBoss failed for camera shift {shift}, sample {i}");

                var bosses = Bosses();
                Component boss = bosses[bosses.Count - 1];
                Vector2 pos = boss.transform.position;

                float cdx = Mathf.Abs(pos.x - camPos.x);
                float cdy = Mathf.Abs(pos.y - camPos.y);
                bool outsideCam = (cdx - bossHalfExtent) > camHalfW || (cdy - bossHalfExtent) > camHalfH;

                float pdx = Mathf.Abs(pos.x - playerPos.x);
                float pdy = Mathf.Abs(pos.y - playerPos.y);
                bool outsidePlayer = (pdx - bossHalfExtent) > camHalfW || (pdy - bossHalfExtent) > camHalfH;

                if (!outsideCam || !outsidePlayer)
                {
                    if (firstFailure == "")
                        firstFailure = $"shift {shift}: aspect={cam.aspect:F3}, cam offset ({cdx:F2}, {cdy:F2}), player offset ({pdx:F2}, {pdy:F2})";
                    if (!outsideCam) camFailures++;
                    if (!outsidePlayer) playerFailures++;
                }

                Object.DestroyImmediate(boss.gameObject);
            }
        }

        Assert.IsTrue(camFailures == 0 && playerFailures == 0,
            $"Boss5 overlapped shifted camera ({camFailures} cam, {playerFailures} player / {shifts.Length * samplesPerShift}; first: {firstFailure})");
    }

    [UnityTest]
    public IEnumerator BossSpawns_Boss3AndBoss4_AlwaysStartOutsideCamera()
    {
        yield return StartRun();
        TakeOverInput();
        Set(Player, "DevInvulnerable", true);

        const float camHalfH = 12f;
        const float camHalfW = camHalfH * (16f / 9f);

        var waves = (System.Collections.IList)Get(Stage, "_bossWaves");
        Vector2 playerPos = Player.transform.position;

        // Measured visible opaque half-extents per scale step:
        // Boss3 (scale 3.0): (1.000, 0.719) * 3.0 = (3.000, 2.157)
        // Boss4 (scale 3.5): (1.000, 1.094) * 3.5 = (3.500, 3.829)
        var cases = new[]
        {
            (index: 0, name: "Boss3", halfX: 1.000f * 3.0f, halfY: 0.719f * 3.0f),
            (index: 1, name: "Boss4", halfX: 1.000f * 3.5f, halfY: 1.094f * 3.5f),
        };

        const int samples = 300;
        foreach (var c in cases)
        {
            object wave = waves[c.index];
            int failures = 0;
            Vector2 firstBad = default;

            for (int i = 0; i < samples; i++)
            {
                bool spawned = (bool)Call(Stage, "TrySpawnBoss", wave);
                Assert.IsTrue(spawned, $"{c.name} TrySpawnBoss failed on sample {i}");

                var bosses = Bosses();
                Component boss = bosses[bosses.Count - 1];
                Vector2 pos = boss.transform.position;

                float dx = Mathf.Abs(pos.x - playerPos.x);
                float dy = Mathf.Abs(pos.y - playerPos.y);
                bool outside = (dx - c.halfX) > camHalfW || (dy - c.halfY) > camHalfH;
                if (!outside)
                {
                    if (failures == 0) firstBad = new Vector2(dx, dy);
                    failures++;
                }

                Object.DestroyImmediate(boss.gameObject);
            }

            Assert.AreEqual(0, failures,
                $"{c.name} spawned partially on-camera in {failures}/{samples} samples (first bad offset {firstBad.x:F2}, {firstBad.y:F2} vs camera {camHalfW:F2}, {camHalfH:F2})");
        }
    }
}

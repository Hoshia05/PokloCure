using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class PlaytestAutomationTests : GameDriver
{
    Keyboard _keyboard;
    InputSettings.BackgroundBehavior _background;
    InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;
    Random.State _savedRandomState;
    float _savedTimeScale;
    float _savedCaptureDeltaTime;

    [SetUp]
    public void AddKeyboard()
    {
        _savedRandomState = Random.state;
        _savedTimeScale = Time.timeScale;
        _savedCaptureDeltaTime = Time.captureDeltaTime;
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>();
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        if (_keyboard != null)
            InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
        Time.timeScale = _savedTimeScale;
        Time.captureDeltaTime = _savedCaptureDeltaTime;
        Random.state = _savedRandomState;
    }

    IEnumerator Press(Key key)
    {
        _keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return null;
    }

    static Rect ScreenRect(Component component)
    {
        var corners = new Vector3[4];
        ((RectTransform)component.transform).GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    [UnityTest]
    public IEnumerator YeomRock_WalkAndDash_MovesFaster_DepletesAndReplenishesStaminaBar()
    {
        yield return StartRun();
        TakeOverInput();
        ((MonoBehaviour)Stage).StopAllCoroutines();
        Set(Player, "DevInvulnerable", true);

        // Walk right
        float startX = Player.transform.position.x;
        Set(Control, "PlayerMovement", Vector2.right);
        Set(Control, "IsDashing", false);
        yield return RunFor(0.5f);
        float walkDelta = Player.transform.position.x - startX;
        Assert.Greater(walkDelta, 0.5f, "Player did not walk right");

        // Dash right: faster movement + stamina & UI slider deplete
        Object staminaUI = Object.FindAnyObjectByType(T("UIStaminaBar"));
        Assert.NotNull(staminaUI, "UIStaminaBar missing");
        Slider slider = ((Component)staminaUI).GetComponent<Slider>();
        float maxStamina = Get<float>(Player, "_currentMaxStamina");
        Assert.AreEqual(maxStamina, slider.maxValue, 0.01f);

        float dashStartX = Player.transform.position.x;
        float staminaBeforeDash = Get<float>(Player, "_currentStamina");
        Set(Control, "IsDashing", true);
        yield return RunFor(0.5f);
        float dashDelta = Player.transform.position.x - dashStartX;
        float staminaAfterDash = Get<float>(Player, "_currentStamina");

        Assert.Greater(dashDelta, walkDelta * 1.2f, "Dash should move faster than walking");
        Assert.Less(staminaAfterDash, staminaBeforeDash, "Dash should deplete stamina");
        Assert.AreEqual(staminaAfterDash, slider.value, 0.1f, "Stamina UI slider did not match stamina");

        // Stop dashing: stamina replenishes
        Set(Control, "IsDashing", false);
        Set(Control, "PlayerMovement", Vector2.zero);
        yield return RunFor(0.5f);
        float staminaReplenished = Get<float>(Player, "_currentStamina");
        Assert.Greater(staminaReplenished, staminaAfterDash, "Stamina did not replenish after dash");
        Assert.AreEqual(staminaReplenished, slider.value, 0.1f, "Stamina UI slider did not update on replenish");

        // Exhaust stamina: redline triggers and recovers
        Set(Control, "PlayerMovement", Vector2.right);
        Set(Control, "IsDashing", true);
        yield return WaitUntil(() => Get<bool>(Player, "_redlineCharging"), 10f, "stamina redline");
        Image baseBar = Get<Image>(staminaUI, "_baseBar");
        Assert.AreEqual(Color.red, baseBar.color, "Redline bar should turn red");

        Set(Control, "IsDashing", false);
        Set(Control, "PlayerMovement", Vector2.zero);
        yield return WaitUntil(() => !Get<bool>(Player, "_redlineCharging"), 5f, "stamina redline recovery");
        Assert.AreEqual(Color.white, baseBar.color, "Redline bar should return to white");
        Assert.Greater(Get<float>(Player, "_currentStamina"), 0f, "Stamina should recover after redline");
    }

    [UnityTest]
    public IEnumerator LevelUp_F5ThreeTimes_ShowsNonOverlappingKoreanSkipAndRerollButtons()
    {
        yield return StartRun();
        TakeOverInput();
        int coinsStart = Coins;

        for (int i = 0; i < 3; i++)
        {
            yield return Press(Key.F5);
            Assert.IsTrue(LevelUpOpen, "F5 did not open level-up on press " + (i + 1));

            Component list = Get<GameObject>(Stage, "_levelUPUI").GetComponent(T("LvlUPListScript"));
            Button skip = list.transform.Find("Quit").GetComponent<Button>();
            Button reroll = list.transform.Find("Reroll").GetComponent<Button>();
            Assert.IsTrue(skip.gameObject.activeInHierarchy, "Skip button inactive");
            Assert.IsTrue(reroll.gameObject.activeInHierarchy, "Reroll button inactive");

            if (i == 0)
            {
                Assert.AreEqual("포기 (+25G)", skip.GetComponentInChildren<TextMeshProUGUI>().text);
                Assert.AreEqual("리롤 (25G)", reroll.GetComponentInChildren<TextMeshProUGUI>().text);

                Canvas.ForceUpdateCanvases();
                Rect skipRect = ScreenRect(skip);
                Rect rerollRect = ScreenRect(reroll);
                Assert.Greater(skipRect.width, 10f);
                Assert.Greater(skipRect.height, 10f);
                Assert.Greater(rerollRect.width, 10f);
                Assert.Greater(rerollRect.height, 10f);
                Assert.IsFalse(skipRect.Overlaps(rerollRect), "Skip and Reroll overlap");

                foreach (GameObject choice in Get<List<GameObject>>(list, "_itemList"))
                {
                    Rect choiceRect = ScreenRect(choice.transform);
                    Assert.IsFalse(choiceRect.Overlaps(skipRect), "Skip overlaps card");
                    Assert.IsFalse(choiceRect.Overlaps(rerollRect), "Reroll overlaps card");
                }
            }

            skip.onClick.Invoke();
            yield return null;
            Assert.IsFalse(LevelUpOpen, "Skip did not close level-up");
        }

        Assert.AreEqual(4, Get<int>(Player, "_level"), "Three F5 presses should reach level 4");
        Assert.AreEqual(coinsStart + 75, Coins, "Three skips should pay +75G");
    }

    [UnityTest]
    public IEnumerator F4_TogglesInvulnerabilityBanner_OnAndOff()
    {
        yield return StartRun();
        TakeOverInput();

        yield return Press(Key.F4);
        var promptsOn = Object.FindObjectsByType(T("AlertPromptScript")).Cast<Component>().ToList();
        Assert.IsTrue(promptsOn.Any(p => Get<TextMeshProUGUI>(p, "_promptText").text == "DEV 무적 ON"),
            "Expected DEV 무적 ON banner");

        yield return Press(Key.F4);
        var promptsOff = Object.FindObjectsByType(T("AlertPromptScript")).Cast<Component>().ToList();
        Assert.IsTrue(promptsOff.Any(p => Get<TextMeshProUGUI>(p, "_promptText").text == "DEV 무적 OFF"),
            "Expected DEV 무적 OFF banner");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator F1F2F3_BossRewardChain_SpawnsOffScreen_WithIncreasingScale_AndActiveCollider()
    {
        var keys = new[] { Key.F1, Key.F2, Key.F3 };
        var assets = new[] { "Boss3", "Boss4", "Boss5" };
        var scales = new[] { 3.0f, 3.5f, 4.0f };

        yield return StartRun();
        TakeOverInput();
        ((Behaviour)Get(Player, "_basicWeapon")).enabled = false;
        ((MonoBehaviour)Stage).StopAllCoroutines();
        Set(Player, "DevInvulnerable", true);

        for (int i = 0; i < 3; i++)
        {
            yield return Press(keys[i]);
            yield return WaitUntil(() => Bosses().Count > 0, 7f, assets[i] + " spawn");
            Component boss = Bosses().Single();
            Assert.AreEqual(assets[i], Get<Object>(boss, "_enemyData").name);

            // Spawn point should be off-screen
            Vector3 vp = Camera.main.WorldToViewportPoint(boss.transform.position);
            bool offScreen = vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f;
            Assert.IsTrue(offScreen, $"{assets[i]} spawned on-screen at viewport {vp}");

            // Scale, sprite, and active collider
            Assert.AreEqual(scales[i], boss.transform.localScale.x, 1e-3f, assets[i] + " scale");
            SpriteRenderer sr = Get<SpriteRenderer>(boss, "SpriteRenderer");
            Collider2D col = boss.GetComponent<Collider2D>();
            Assert.NotNull(sr.sprite, assets[i] + " sprite");
            Assert.NotNull(col, assets[i] + " collider");
            Assert.IsTrue(col.enabled, assets[i] + " collider disabled");
            Assert.Greater(col.bounds.size.x, 0.5f, assets[i] + " collider width");
            Assert.Greater(col.bounds.size.y, 0.5f, assets[i] + " collider height");

            // Kill boss and verify reward chain (kill counter, onEnemyKilled, chest drop + UI)
            boss.transform.position = (Vector2)Player.transform.position + Vector2.left * 12f;
            Physics2D.SyncTransforms();
            int killsBefore = Get<int>(Stage, "_killCount");
            int killedEventCount = 0;
            ((UnityEvent)Get(Stage, "onEnemyKilled")).AddListener(() => killedEventCount++);

            Kill(boss);
            yield return WaitUntil(() => boss == null, 10f, assets[i] + " death");
            Assert.AreEqual(killsBefore + 1, Get<int>(Stage, "_killCount"), assets[i] + " kill counter");
            Assert.AreEqual(1, killedEventCount, assets[i] + " onEnemyKilled");

            Time.timeScale = 1f;
            Component box = (Component)Object.FindAnyObjectByType(T("FieldBoxScript"));
            Assert.NotNull(box, assets[i] + " chest drop");
            box.transform.position = Player.transform.position;
            Physics2D.SyncTransforms();
            yield return WaitUntil(() => Time.timeScale == 0f, 3f, assets[i] + " chest UI");
            Component ui = Get<GameObject>(Stage, "_BoxItemUI").GetComponent(T("BoxItemUIScript"));
            Call(ui, "PullRandomItem");
            Call(ui, "TakeButtonClick");
            Assert.AreEqual(1f, Time.timeScale);
        }
    }

    [UnityTest]
    public IEnumerator RangedEnemy_RespawnFromPool_ResetsStateAndFiresAgain()
    {
        yield return StartRun();
        TakeOverInput();
        ((Behaviour)Get(Player, "_basicWeapon")).enabled = false;
        ((MonoBehaviour)Stage).StopAllCoroutines();
        Set(Player, "DevInvulnerable", true);

        var enemyList = ((IEnumerable)Get(Stage, "_enemyList")).Cast<Object>().ToList();
        Object rangedSO = enemyList.FirstOrDefault(e => (int)Get(e, "EnemyType") == 1);
        Assert.NotNull(rangedSO, "No ranged EnemyBase found in StageManager._enemyList");

        var poolDict = (IDictionary)Get(Stage, "_enemyPool");
        object pool = poolDict[rangedSO];

        // First spawn from pool
        GameObject enemyGo = (GameObject)pool.GetType().GetMethod("Get").Invoke(pool, null);
        Assert.NotNull(enemyGo, "Pool returned null for ranged enemy");
        Call(Stage, "SetEnemyActive", enemyGo);
        Component enemyScript = enemyGo.GetComponent(T("EnemyScript"));
        float attackDist = Get<float>(enemyScript, "_rangedAttackDistance");
        Assert.Greater(attackDist, 0f, "Ranged enemy has zero attack distance");

        enemyGo.transform.position = (Vector2)Player.transform.position + Vector2.right * (attackDist * 0.9f);
        float prevCapture = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 0.02f;
            yield return WaitUntil(
                () => Object.FindObjectsByType(T("EnemyProjectileScript")).Length > 0,
                10f, "ranged enemy first projectile");
        }
        finally
        {
            Time.captureDeltaTime = prevCapture;
        }

        // Kill it and wait for pool return
        Kill(enemyScript);
        yield return WaitUntil(() => !enemyGo.activeSelf, 5f, "ranged enemy return to pool");
        Assert.AreEqual(0, Get<int>(Stage, "CurrentEnemyCount"));

        // Clear any existing projectiles
        foreach (Component proj in Object.FindObjectsByType(T("EnemyProjectileScript")).Cast<Component>())
            proj.gameObject.SetActive(false);

        // Respawn from pool and verify it resets cleanly and fires again
        GameObject respawnedGo = (GameObject)pool.GetType().GetMethod("Get").Invoke(pool, null);
        Assert.NotNull(respawnedGo, "Pool returned null on respawn");
        Call(Stage, "SetEnemyActive", respawnedGo);
        Component respawnedScript = respawnedGo.GetComponent(T("EnemyScript"));

        Assert.IsFalse(Get<bool>(respawnedScript, "_isDying"), "Respawned ranged enemy still _isDying");
        Assert.AreEqual(Get<float>(respawnedScript, "_currentMaxHP"), Get<float>(respawnedScript, "_currentHP"), 1e-3f);
        Assert.IsTrue(respawnedGo.GetComponent<Collider2D>().enabled, "Respawned collider disabled");
        Assert.IsTrue(Get<SpriteRenderer>(respawnedScript, "SpriteRenderer").enabled, "Respawned sprite disabled");

        respawnedGo.transform.position = (Vector2)Player.transform.position + Vector2.left * (attackDist * 0.9f);
        try
        {
            Time.captureDeltaTime = 0.02f;
            yield return WaitUntil(
                () => Object.FindObjectsByType(T("EnemyProjectileScript")).Length > 0,
                10f, "ranged enemy projectile after respawn");
        }
        finally
        {
            Time.captureDeltaTime = prevCapture;
        }

        Kill(respawnedScript);
        yield return WaitUntil(() => !respawnedGo.activeSelf, 5f, "ranged enemy second return to pool");
        Assert.AreEqual(0, Get<int>(Stage, "CurrentEnemyCount"));
    }

    [UnityTest]
    public IEnumerator BlueTigerAndGreenTiger_StartWithOwnWeaponAndCanKillEnemy()
    {
        foreach (var (selectMethod, expectedLabel) in new[]
        {
            ("SelectBlueTiger", "BLUETIGER"),
            ("SelectGreenTiger", "GREENTIGER")
        })
        {
            if (Manager != null && SceneManager.GetActiveScene().name != "SelectScreen")
            {
                Call(Manager, "MoveToCharacterSelectionScreen");
                yield return WaitUntil(() => SceneManager.GetActiveScene().name == "SelectScreen", 5f, "SelectScreen");
                yield return null;
            }
            else
            {
                yield return LoadSelectScreen();
            }

            FindButton(selectMethod).onClick.Invoke();
            yield return WaitForRun();
            TakeOverInput();
            ((MonoBehaviour)Stage).StopAllCoroutines();
            Set(Player, "DevInvulnerable", true);

            Assert.AreEqual(expectedLabel, Get(Player, "CharacterLabel").ToString());
            Object selected = (Object)Get(Manager, "SelectedCharacter");
            Object baseWeapon = Get<Object>(selected, "BaseWeapon");
            Assert.NotNull(baseWeapon, expectedLabel + " BaseWeapon");
            Assert.NotNull(Call(Player, "CheckItemPossession", baseWeapon), expectedLabel + " did not receive BaseWeapon");
            object basicWeapon = Get(Player, "_basicWeapon");
            Assert.NotNull(basicWeapon, expectedLabel + " _basicWeapon");
            Assert.AreNotEqual("YRGunController", basicWeapon.GetType().Name);

            int killsBefore = Get<int>(Stage, "_killCount");
            Vector2 center = Player.transform.position;
            var enemies = new[]
            {
                SpawnEnemyAt("Mofu", center + Vector2.right * 1.5f),
                SpawnEnemyAt("Mofu", center + Vector2.right * 2.8f),
                SpawnEnemyAt("Mofu", center + Vector2.up * 2.8f),
                SpawnEnemyAt("Mofu", center + Vector2.left * 2.8f),
                SpawnEnemyAt("Mofu", center + Vector2.down * 2.8f),
            };
            foreach (Component e in enemies)
                Set(e, "_currentMovementSpeed", 0f);
            yield return WaitUntil(
                () => Get<int>(Stage, "_killCount") > killsBefore,
                20f, expectedLabel + " basic weapon kill");
            Assert.IsTrue(enemies.Any(e => e == null || Get<bool>(e, "_isDying")),
                expectedLabel + " no spawned enemy died");
        }
    }
}

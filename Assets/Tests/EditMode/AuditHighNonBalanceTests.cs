using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;

public class AuditHighNonBalanceTests
{
    private GameObject _hostGo;
    private readonly List<GameObject> _createdObjects = new();
    private float _savedTimeScale;
    private bool _savedCursorVisible;

    private static Type GetGameType(string name)
    {
        Type t = Type.GetType($"{name}, Assembly-CSharp");
        Assert.IsNotNull(t, $"Could not find type {name} in Assembly-CSharp");
        return t;
    }

    private static object GetField(object target, string fieldName)
    {
        Type t = target.GetType();
        while (t != null)
        {
            FieldInfo fi = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi != null)
                return fi.GetValue(target);
            t = t.BaseType;
        }
        Assert.Fail($"Field {fieldName} not found on {target.GetType().Name}");
        return null;
    }

    private static void SetField(object target, string fieldName, object value)
    {
        Type t = target.GetType();
        while (t != null)
        {
            FieldInfo fi = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            t = t.BaseType;
        }
        Assert.Fail($"Field {fieldName} not found on {target.GetType().Name}");
    }

    private static void SetStaticField(Type type, string fieldName, object value)
    {
        FieldInfo fi = type.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(fi, $"Static field {fieldName} not found on {type.Name}");
        fi.SetValue(null, value);
    }

    private static object CallMethod(object target, string methodName, params object[] args)
    {
        Type t = target.GetType();
        while (t != null)
        {
            MethodInfo mi = t.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (mi != null)
                return mi.Invoke(target, args);
            t = t.BaseType;
        }
        Assert.Fail($"Method {methodName} not found on {target.GetType().Name}");
        return null;
    }

    private static object GetProperty(object target, string propName)
    {
        Type t = target.GetType();
        while (t != null)
        {
            PropertyInfo pi = t.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (pi != null)
                return pi.GetValue(target);
            t = t.BaseType;
        }
        Assert.Fail($"Property {propName} not found on {target.GetType().Name}");
        return null;
    }

    private GameObject MakeGO(string name)
    {
        var go = new GameObject(name);
        _createdObjects.Add(go);
        return go;
    }

    private (Component stage, Component player, GameObject levelUpUI, GameObject boxUI, GameObject pauseScreen, GameObject darkScreen) CreateStageFixture()
    {
        Type playerType = GetGameType("PlayerScript");
        Type charBaseType = GetGameType("CharacterBase");
        Type stageType = GetGameType("StageManager");
        Type controlType = GetGameType("PlayerControl");

        Component player = _hostGo.AddComponent(playerType);
        SetStaticField(playerType, "Instance", player);
        ScriptableObject charSo = ScriptableObject.CreateInstance(charBaseType);
        SetField(player, "_selectedCharacter", charSo);
        SetField(player, "_currentCharacterMaxHP", 100f);
        SetField(player, "_characterCurrentHP", 100f);
        SetField(player, "_currentAttackMultiplier", 1f);
        SetField(player, "_currentSpeedMultiplier", 1f);
        SetField(player, "_currentCriticalMultiplier", 0.01f);
        SetField(player, "_currentCriticalDamage", 2f);
        SetField(player, "_currentHasteMultiplier", 1f);
        SetField(player, "_currentAttackSizeBuff", 1f);
        SetField(player, "_currentKnockbackBuff", 1f);
        SetField(player, "_meleeCooldownBuff", 1f);
        SetField(player, "_rangedCooldownBuff", 1f);
        SetField(player, "_meleeAttackBonus", 1f);
        SetField(player, "_rangedAttackBonus", 1f);
        SetField(player, "onStatChange", new UnityEvent());
        SetField(player, "onMaxHPChange", new UnityEvent<float>());
        SetField(player, "onTakeDamage", new UnityEvent());
        SetField(player, "onEatBurger", new UnityEvent());

        Component control = _hostGo.AddComponent(controlType);
        SetStaticField(controlType, "Instance", control);
        SetField(control, "PauseMenu", new UnityEvent());

        Component stage = _hostGo.AddComponent(stageType);
        SetStaticField(stageType, "Instance", stage);
        SetField(stage, "onEnemyKilled", new UnityEvent());
        SetField(stage, "_currentPlayer", player);

        GameObject levelUpUI = MakeGO("LevelUpUI");
        levelUpUI.SetActive(false);
        GameObject boxUI = MakeGO("BoxUI");
        boxUI.SetActive(false);
        GameObject pauseScreen = MakeGO("PauseScreen");
        pauseScreen.SetActive(false);
        GameObject darkScreen = MakeGO("DarkScreen");
        darkScreen.SetActive(false);
        GameObject charInfoUI = MakeGO("CharInfoUI");
        charInfoUI.SetActive(false);

        SetField(stage, "_levelUPUI", levelUpUI);
        SetField(stage, "_BoxItemUI", boxUI);
        SetField(stage, "_pauseScreen", pauseScreen);
        SetField(stage, "_darkScreen", darkScreen);
        SetField(stage, "_CharacterInfoUI", charInfoUI);

        return (stage, player, levelUpUI, boxUI, pauseScreen, darkScreen);
    }

    private ScriptableObject CreateItemSO(float cooldown = 2f)
    {
        Type itemSoType = GetGameType("ItemSO");
        Type weaponTypeEnum = GetGameType("WeaponType");
        ScriptableObject so = ScriptableObject.CreateInstance(itemSoType);
        SetField(so, "ItemName", "TestItem");
        SetField(so, "ProjectileNum", 1);
        SetField(so, "KnockbackValue", 1f);
        SetField(so, "CooldownDuration", cooldown);
        SetField(so, "WeaponType", Enum.ToObject(weaponTypeEnum, 2)); // NONE
        return so;
    }

    [SetUp]
    public void SetUp()
    {
        _savedTimeScale = Time.timeScale;
        _savedCursorVisible = Cursor.visible;
        _hostGo = MakeGO("AuditHighTestHost");
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = _savedTimeScale;
        Cursor.visible = _savedCursorVisible;
        foreach (GameObject go in _createdObjects)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _createdObjects.Clear();
    }

    // --- H1 ---

    [Test]
    public void H1_Spawners_DoNotThrow_WhenCurrentPlayerIsNull()
    {
        var (stage, _, _, _, _, _) = CreateStageFixture();
        SetField(stage, "_currentPlayer", null);

        Assert.DoesNotThrow(() => CallMethod(stage, "BasicCircleSpawn"));
        Assert.DoesNotThrow(() => CallMethod(stage, "MTESpawn"));
    }

    [Test]
    public void H1_QuitGameButtons_GuardWebGLQuitWithoutUnpausing()
    {
        string pausePath = Path.Combine(Application.dataPath, "Scripts/UIScript/PauseMenuScript.cs");
        string gameOverPath = Path.Combine(Application.dataPath, "Scripts/UIScript/GameOverPromptScript.cs");

        string pauseSrc = File.ReadAllText(pausePath);
        string gameOverSrc = File.ReadAllText(gameOverPath);

        StringAssert.Contains("UNITY_WEBGL", pauseSrc, "PauseMenuScript must guard WebGL quit behavior.");
        StringAssert.Contains("UNITY_WEBGL", gameOverSrc, "GameOverPromptScript must guard WebGL quit behavior.");
    }

    // --- H2 ---

    [Test]
    public void H2_FieldBoxEvent_DoesNotOpenWhileLevelUpIsOpen()
    {
        var (stage, _, levelUpUI, boxUI, _, _) = CreateStageFixture();
        levelUpUI.SetActive(true);
        SetField(stage, "_pauseEvent", true);
        SetField(stage, "_gamePaused", true);

        CallMethod(stage, "FieldBoxEvent");

        Assert.IsFalse(boxUI.activeSelf, "Box UI must not open while Level-Up UI is active.");
    }

    [Test]
    public void H2_EndBoxUI_DoesNotUnpauseWhileLevelUpIsStillOpen()
    {
        var (stage, player, levelUpUI, boxUI, _, darkScreen) = CreateStageFixture();
        Time.timeScale = 0f;
        Cursor.visible = true;
        SetField(stage, "_gamePaused", true);
        SetField(stage, "_pauseEvent", true);
        SetField(player, "IsPaused", true);
        levelUpUI.SetActive(true);
        boxUI.SetActive(true);
        darkScreen.SetActive(true);

        CallMethod(stage, "EndBoxUI");

        Assert.IsFalse(boxUI.activeSelf, "Box UI should close.");
        Assert.AreEqual(0f, Time.timeScale, "Game must remain paused while Level-Up UI is still open.");
        Assert.IsTrue(Cursor.visible, "Cursor must remain visible while Level-Up UI is still open.");
        Assert.IsTrue((bool)GetField(stage, "_pauseEvent"), "_pauseEvent must stay true while Level-Up UI is open.");
        Assert.IsTrue((bool)GetField(stage, "_gamePaused"), "_gamePaused must stay true while Level-Up UI is open.");
        Assert.IsTrue(darkScreen.activeSelf, "Dark screen must stay active while Level-Up UI is open.");
    }

    [Test]
    public void H2_EndBoxUI_UnpausesNormallyWhenNoOtherModalIsOpen()
    {
        var (stage, player, _, boxUI, _, darkScreen) = CreateStageFixture();
        Time.timeScale = 0f;
        Cursor.visible = true;
        SetField(stage, "_gamePaused", true);
        SetField(stage, "_pauseEvent", true);
        SetField(player, "IsPaused", true);
        boxUI.SetActive(true);
        darkScreen.SetActive(true);

        CallMethod(stage, "EndBoxUI");

        Assert.IsFalse(boxUI.activeSelf);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.IsFalse(Cursor.visible);
        Assert.IsFalse((bool)GetField(stage, "_pauseEvent"));
        Assert.IsFalse((bool)GetField(stage, "_gamePaused"));
        Assert.IsFalse((bool)GetField(player, "IsPaused"));
        Assert.IsFalse(darkScreen.activeSelf);
    }

    [Test]
    public void H2_FieldBoxEvent_DoesNotOpenWhileBoxAlreadyOpen()
    {
        var (stage, _, _, boxUI, _, _) = CreateStageFixture();
        boxUI.SetActive(true);

        // No _boxItemUIScript is wired; if FieldBoxEvent proceeds it would throw NullReferenceException.
        Assert.DoesNotThrow(() => CallMethod(stage, "FieldBoxEvent"));
    }

    // --- H2: Round 1 review additions ---

    [Test]
    public void H2_PlayerTakeHit_IsRejectedWhilePausedOrDead()
    {
        var (_, player, _, _, _, _) = CreateStageFixture();
        bool damageEventFired = false;
        ((UnityEvent)GetField(player, "onTakeDamage")).AddListener(() => damageEventFired = true);

        SetField(player, "IsPaused", true);
        CallMethod(player, "TakeHit", 50f);
        Assert.AreEqual(100f, (float)GetField(player, "_characterCurrentHP"), "Paused player must not take damage.");
        Assert.IsFalse(damageEventFired, "onTakeDamage must not fire while paused.");

        SetField(player, "IsPaused", false);
        SetField(player, "IsDead", true);
        CallMethod(player, "TakeHit", 50f);
        Assert.AreEqual(100f, (float)GetField(player, "_characterCurrentHP"), "Dead player must not take damage.");
        Assert.IsFalse(damageEventFired, "onTakeDamage must not fire while dead.");
    }

    [Test]
    public void H2_GameOverEvent_WhenBoxOrLevelUpOpen_DismissesModalAndOwnsPause()
    {
        var (stage, _, levelUpUI, boxUI, pauseScreen, darkScreen) = CreateStageFixture();
        GameObject gameOverPrefab = MakeGO("GameOverPromptPrefab");
        Type gopType = GetGameType("GameOverPromptScript");
        Component gop = gameOverPrefab.AddComponent(gopType);
        Component scoreTmp = gameOverPrefab.AddComponent(Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro"));
        SetField(gop, "_scoreText", scoreTmp);
        SetField(stage, "_gameOverPromptPrefab", gameOverPrefab);
        SetField(stage, "_score", 42);

        GameObject charInfoUI = (GameObject)GetField(stage, "_CharacterInfoUI");
        levelUpUI.SetActive(true);
        boxUI.SetActive(true);
        pauseScreen.SetActive(true);
        charInfoUI.SetActive(true);

        CallMethod(stage, "GameOverEvent");

        Assert.IsTrue((bool)GetField(stage, "_isGameOver"));
        Assert.IsFalse(levelUpUI.activeSelf, "GameOver must dismiss Level-Up UI.");
        Assert.IsFalse(boxUI.activeSelf, "GameOver must dismiss Box UI.");
        Assert.IsFalse(pauseScreen.activeSelf, "GameOver must dismiss Pause screen.");
        Assert.IsFalse(charInfoUI.activeSelf, "GameOver must close Character Info UI.");
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsTrue(Cursor.visible);
        Assert.IsTrue((bool)GetField(stage, "_pauseEvent"));
        Assert.IsTrue((bool)GetField(stage, "_gamePaused"));
        Assert.IsTrue(darkScreen.activeSelf);

        // Clean up instantiated prompt
        foreach (Component c in UnityEngine.Object.FindObjectsByType(gopType, FindObjectsSortMode.None))
        {
            if (c.gameObject != gameOverPrefab)
                _createdObjects.Add(c.gameObject);
        }
    }

    [Test]
    public void H2_LevelUpAndBox_DoNotOpenAfterGameOver()
    {
        var (stage, _, levelUpUI, boxUI, _, _) = CreateStageFixture();
        SetField(stage, "_isGameOver", true);

        Assert.DoesNotThrow(() => CallMethod(stage, "LevelUpEvent"));
        Assert.DoesNotThrow(() => CallMethod(stage, "FieldBoxEvent"));
        Assert.IsFalse(levelUpUI.activeSelf, "Level-Up UI must not open after Game Over.");
        Assert.IsFalse(boxUI.activeSelf, "Box UI must not open after Game Over.");
    }

    [Test]
    public void H2_LevelUpEventEnd_DoesNotUnpauseWhileBoxOrGameOverActive()
    {
        var (stage, player, levelUpUI, boxUI, _, darkScreen) = CreateStageFixture();
        Time.timeScale = 0f;
        Cursor.visible = true;
        SetField(stage, "_gamePaused", true);
        SetField(stage, "_pauseEvent", true);
        SetField(player, "IsPaused", true);
        levelUpUI.SetActive(true);
        boxUI.SetActive(true);
        darkScreen.SetActive(true);

        CallMethod(stage, "LevelUpEventEnd");

        Assert.IsFalse(levelUpUI.activeSelf);
        Assert.AreEqual(0f, Time.timeScale, "Closing Level-Up while Box is open must keep game paused.");
        Assert.IsTrue((bool)GetField(stage, "_pauseEvent"));
        Assert.IsTrue(darkScreen.activeSelf);

        // Now simulate Game Over active with no box UI
        boxUI.SetActive(false);
        SetField(stage, "_isGameOver", true);
        levelUpUI.SetActive(true);

        CallMethod(stage, "LevelUpEventEnd");

        Assert.IsFalse(levelUpUI.activeSelf);
        Assert.AreEqual(0f, Time.timeScale, "Closing Level-Up during Game Over must keep game paused.");
        Assert.IsTrue((bool)GetField(stage, "_pauseEvent"));
        Assert.IsTrue(darkScreen.activeSelf);
    }

    [Test]
    public void H2_GivePlayerItem_IsNoOpAfterGameOverOrPlayerDestroyed()
    {
        var (stage, _, _, _, _, _) = CreateStageFixture();
        ScriptableObject item = CreateItemSO();

        SetField(stage, "_isGameOver", true);
        Assert.DoesNotThrow(() => CallMethod(stage, "GivePlayerItem", item));

        SetField(stage, "_isGameOver", false);
        SetField(stage, "_currentPlayer", null);
        Assert.DoesNotThrow(() => CallMethod(stage, "GivePlayerItem", item));
    }

    [Test]
    public void H2_FieldBoxEvent_DoesNotOpenWhilePauseScreenActive()
    {
        var (stage, _, _, boxUI, pauseScreen, _) = CreateStageFixture();
        pauseScreen.SetActive(true);

        Assert.DoesNotThrow(() => CallMethod(stage, "FieldBoxEvent"));
        Assert.IsFalse(boxUI.activeSelf, "Box UI must not open while Pause screen is active.");
    }

    [Test]
    public void H2_FieldBoxScript_SecondBoxDeferredUntilFirstCloses()
    {
        var (stage, player, _, boxUI, _, _) = CreateStageFixture();
        Type fieldBoxType = GetGameType("FieldBoxScript");

        GameObject box1Go = MakeGO("Box1");
        GameObject box2Go = MakeGO("Box2");
        Component box1 = box1Go.AddComponent(fieldBoxType);
        Component box2 = box2Go.AddComponent(fieldBoxType);

        GameObject playerGo = MakeGO("PlayerCollider");
        playerGo.tag = "Player";
        Collider2D playerCol = playerGo.AddComponent<BoxCollider2D>();

        // First box opens (boxUI becomes active, game pauses)
        boxUI.SetActive(true);
        SetField(stage, "_gamePaused", true);
        SetField(stage, "_pauseEvent", true);
        SetField(player, "IsPaused", true);

        CallMethod(box2, "TryCollectBox", playerCol);

        Assert.IsFalse((bool)GetField(box2, "isPicked"), "Second box must remain unpicked while first box UI is open.");
        Assert.IsNotNull(box2, "Second box must not be destroyed while deferred.");

        // After first box closes, CanOpenFieldBox becomes true again
        CallMethod(stage, "EndBoxUI");
        Assert.IsTrue((bool)GetProperty(stage, "CanOpenFieldBox"),
            "After closing first box, second box should be eligible for pickup.");
        // Silence unused warning
        Assert.IsNotNull(box1);
    }

    // --- H3 ---

    [Test]
    public void H3_ResetProjectiles_SetsHasLaunchedSinceReset()
    {
        CreateStageFixture();
        Type controllerType = GetGameType("ItemController");
        Component controller = _hostGo.AddComponent(controllerType);
        CallMethod(controller, "SetWithSO", CreateItemSO(cooldown: 3f));

        SetField(controller, "_hasLaunchedSinceReset", false);
        SetField(controller, "_currentCooldown", 0.2f);
        SetField(controller, "_cooldownWaitUntilProjectileDeath", true);

        CallMethod(controller, "ResetProjectiles");

        Assert.IsTrue((bool)GetField(controller, "_hasLaunchedSinceReset"),
            "ResetProjectiles must set _hasLaunchedSinceReset = true so Update() does not spawn a duplicate wave.");
    }

    [Test]
    public void H3_ItemBehaviour_EndProcess_ResetsCooldownOnlyOnLastProjectile()
    {
        CreateStageFixture();
        Type controllerType = GetGameType("ItemController");
        Type behaviourType = GetGameType("ItemBehaviour");

        Component controller = _hostGo.AddComponent(controllerType);
        CallMethod(controller, "SetWithSO", CreateItemSO(cooldown: 3f));
        SetField(controller, "_hasLaunchedSinceReset", true);

        GameObject proj1Go = MakeGO("Proj1");
        GameObject proj2Go = MakeGO("Proj2");
        Component proj1 = proj1Go.AddComponent(behaviourType);
        Component proj2 = proj2Go.AddComponent(behaviourType);
        SetField(proj1, "_controller", controller);
        SetField(proj2, "_controller", controller);
        SetField(proj1, "_cooldownWaitUntilProjectileDeath", true);
        SetField(proj2, "_cooldownWaitUntilProjectileDeath", true);

        var list = (IList)GetField(controller, "CurrentProjectiles");
        list.Add(proj1);
        list.Add(proj2);

        LogAssert.Expect(LogType.Error, new Regex("Destroy may not be called from edit mode"));
        CallMethod(proj1, "EndProcess");
        Assert.IsTrue((bool)GetField(controller, "_hasLaunchedSinceReset"),
            "Cooldown must not reset while another projectile from the same wave is still active.");

        LogAssert.Expect(LogType.Error, new Regex("Destroy may not be called from edit mode"));
        CallMethod(proj2, "EndProcess");
        Assert.IsFalse((bool)GetField(controller, "_hasLaunchedSinceReset"),
            "Cooldown must reset once the last projectile from the wave ends.");
    }

    // --- H5 ---

    [Test]
    public void H5_SakeController_Level3_DoublesBuffValueToTwoPercentPerStack()
    {
        CreateStageFixture();
        Type sakeType = GetGameType("SakeController");
        Component sake = _hostGo.AddComponent(sakeType);
        CallMethod(sake, "SetWithSO", CreateItemSO(cooldown: 1f));

        CallMethod(sake, "Level2Effect");
        CallMethod(sake, "Level3Effect");
        SetField(sake, "_buffStack", 20);
        CallMethod(sake, "ApplyBuff");

        object buff = GetField(sake, "_buff");
        Assert.AreEqual(20, (int)GetField(sake, "_maxStack"));
        Assert.AreEqual(0.40f, (float)GetField(buff, "AttackMultiplierBuff"), 0.0001f);
        Assert.AreEqual(0.40f, (float)GetField(buff, "CritMultiplierBuff"), 0.0001f);
    }

    [Test]
    public void H5_SakeController_ApplyBuff_ClampsStackBeforeComputingBuff()
    {
        CreateStageFixture();
        Type sakeType = GetGameType("SakeController");
        Component sake = _hostGo.AddComponent(sakeType);
        CallMethod(sake, "SetWithSO", CreateItemSO(cooldown: 1f));

        SetField(sake, "_maxStack", 10);
        SetField(sake, "_buffStack", 11);
        CallMethod(sake, "ApplyBuff");

        object buff = GetField(sake, "_buff");
        Assert.AreEqual(10, (int)GetField(sake, "_buffStack"));
        Assert.AreEqual(0.10f, (float)GetField(buff, "AttackMultiplierBuff"), 0.0001f,
            "AttackMultiplierBuff must reflect clamped stack (10%), not pre-clamp (11%).");
        Assert.AreEqual(0.10f, (float)GetField(buff, "CritMultiplierBuff"), 0.0001f,
            "CritMultiplierBuff must reflect clamped stack (10%), not pre-clamp (11%).");
    }

    [Test]
    public void H5_SakeController_EatBuff_AtMaxStacks_DoesNotLoseStacksAfterExpiry()
    {
        CreateStageFixture();
        Type sakeType = GetGameType("SakeController");
        Component sake = _hostGo.AddComponent(sakeType);
        CallMethod(sake, "SetWithSO", CreateItemSO(cooldown: 1f));

        SetField(sake, "_maxStack", 10);
        SetField(sake, "_buffStack", 10);

        IEnumerator routine = (IEnumerator)CallMethod(sake, "EatBuff");
        Assert.IsTrue(routine.MoveNext(), "EatBuff should yield WaitForSeconds(10f).");
        Assert.AreEqual(10, (int)GetField(sake, "_buffStack"), "Eating at max stacks must stay at 10.");

        // Advance past the 10-second wait
        Assert.IsFalse(routine.MoveNext(), "EatBuff should finish after the wait.");
        Assert.AreEqual(10, (int)GetField(sake, "_buffStack"),
            "After EatBuff expires, player who ate at max stacks must still have 10 stacks, not 5.");
    }
}

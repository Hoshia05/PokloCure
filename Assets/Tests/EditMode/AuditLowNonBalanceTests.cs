using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;

public class AuditLowNonBalanceTests
{
    private readonly List<GameObject> _createdObjects = new();
    private readonly List<UnityEngine.Object> _createdAssets = new();

    private static Type GetGameType(string name)
    {
        Type t = Type.GetType($"{name}, Assembly-CSharp");
        Assert.IsNotNull(t, $"Could not find type {name} in Assembly-CSharp");
        return t;
    }

    private static FieldInfo FindField(object target, string fieldName)
    {
        Type t = target.GetType();
        while (t != null)
        {
            FieldInfo fi = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi != null)
                return fi;
            t = t.BaseType;
        }
        return null;
    }

    private static object GetField(object target, string fieldName)
    {
        FieldInfo fi = FindField(target, fieldName);
        Assert.IsNotNull(fi, $"Field {fieldName} not found on {target.GetType().Name}");
        return fi.GetValue(target);
    }

    private static void SetField(object target, string fieldName, object value)
    {
        FieldInfo fi = FindField(target, fieldName);
        Assert.IsNotNull(fi, $"Field {fieldName} not found on {target.GetType().Name}");
        fi.SetValue(target, value);
    }

    private static void SetStaticField(Type type, string fieldName, object value)
    {
        FieldInfo fi = type.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (fi != null)
        {
            fi.SetValue(null, value);
            return;
        }
        PropertyInfo pi = type.GetProperty(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(pi, $"Static field/property {fieldName} not found on {type.Name}");
        pi.SetValue(null, value);
    }

    private static MethodInfo FindMethod(object target, string methodName)
    {
        Type t = target.GetType();
        while (t != null)
        {
            MethodInfo mi = t.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (mi != null)
                return mi;
            t = t.BaseType;
        }
        return null;
    }

    private static object CallMethod(object target, string methodName, params object[] args)
    {
        MethodInfo mi = FindMethod(target, methodName);
        Assert.IsNotNull(mi, $"Method {methodName} not found on {target.GetType().Name}");
        return mi.Invoke(target, args);
    }

    private GameObject MakeGO(string name)
    {
        var go = new GameObject(name);
        _createdObjects.Add(go);
        return go;
    }

    private T MakeSO<T>() where T : ScriptableObject
    {
        var so = ScriptableObject.CreateInstance<T>();
        _createdAssets.Add(so);
        return so;
    }

    private ScriptableObject MakeSO(Type type)
    {
        var so = ScriptableObject.CreateInstance(type);
        _createdAssets.Add(so);
        return so;
    }

    [TearDown]
    public void TearDown()
    {
        SetStaticField(GetGameType("PlayerControl"), "Instance", null);
        SetStaticField(GetGameType("PlayerScript"), "Instance", null);
        SetStaticField(GetGameType("StageManager"), "Instance", null);
        SetStaticField(GetGameType("BuffUIScript"), "Instance", null);
        SetStaticField(GetGameType("CharacterInfoUIScript"), "Instance", null);
        SetStaticField(GetGameType("ProjectilePool"), "_instance", null);
        SetStaticField(GetGameType("SoundFXManager"), "Instance", null);

        for (int i = _createdObjects.Count - 1; i >= 0; i--)
        {
            if (_createdObjects[i] != null)
                UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
        }
        _createdObjects.Clear();

        for (int i = _createdAssets.Count - 1; i >= 0; i--)
        {
            if (_createdAssets[i] != null)
                UnityEngine.Object.DestroyImmediate(_createdAssets[i]);
        }
        _createdAssets.Clear();
    }

    [ExecuteAlways]
    private class EnablePositionRecorder : MonoBehaviour
    {
        public Vector3 PositionOnEnable;
        public bool WasEnabled;

        private void OnEnable()
        {
            PositionOnEnable = transform.position;
            WasEnabled = true;
        }
    }

    // -------------------------------------------------------------------------
    // L4: PlayerControl.UpdateLoS()
    // -------------------------------------------------------------------------

    [Test]
    public void L4_PlayerControl_UpdateLoS_WhenCameraMainIsNull_DoesNotThrowAndDefaultsRight()
    {
        GameObject existingCam = Camera.main != null ? Camera.main.gameObject : null;
        if (existingCam != null) existingCam.SetActive(false);
        try
        {
            GameObject playerGo = MakeGO("Player");
            Component control = playerGo.AddComponent(GetGameType("PlayerControl"));
            SetStaticField(GetGameType("PlayerControl"), "Instance", control);

            Assert.IsNull(Camera.main, "Test expects Camera.main to be null");

            Assert.DoesNotThrow(() => CallMethod(control, "UpdateLoS", new Vector2(100f, 100f)));
            Vector2 los = (Vector2)GetField(control, "PlayerLineOfSight");
            Assert.AreEqual(Vector2.right, los, "Default PlayerLineOfSight should be Vector2.right");
        }
        finally
        {
            if (existingCam != null) existingCam.SetActive(true);
        }
    }

    [Test]
    public void L4_PlayerControl_UpdateLoS_WhenCursorAtPlayerCenter_PreservesLastNonZeroDirection()
    {
        GameObject existingCam = Camera.main != null ? Camera.main.gameObject : null;
        if (existingCam != null) existingCam.SetActive(false);
        try
        {
            GameObject camGo = MakeGO("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(10f, 5f, -10f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.nearClipPlane = 0.3f;

            GameObject playerGo = MakeGO("Player");
            playerGo.transform.position = new Vector3(10f, 5f, 0f);
            Component control = playerGo.AddComponent(GetGameType("PlayerControl"));
            SetStaticField(GetGameType("PlayerControl"), "Instance", control);

            Vector3 centerScreen = cam.WorldToScreenPoint(playerGo.transform.position);
            Vector3 upScreen = cam.WorldToScreenPoint(playerGo.transform.position + Vector3.up * 3f);

            // Dead center initially should default to Vector2.right
            CallMethod(control, "UpdateLoS", (Vector2)centerScreen);
            Vector2 initialLos = (Vector2)GetField(control, "PlayerLineOfSight");
            Assert.AreEqual(1f, initialLos.x, 1e-4f);
            Assert.AreEqual(0f, initialLos.y, 1e-4f);

            // Aim up -> updates to Vector2.up
            CallMethod(control, "UpdateLoS", (Vector2)upScreen);
            Vector2 upLos = (Vector2)GetField(control, "PlayerLineOfSight");
            Assert.AreEqual(0f, upLos.x, 1e-4f);
            Assert.AreEqual(1f, upLos.y, 1e-4f);

            // Return to dead center -> preserves Vector2.up instead of Vector2.zero
            CallMethod(control, "UpdateLoS", (Vector2)centerScreen);
            Vector2 preservedLos = (Vector2)GetField(control, "PlayerLineOfSight");
            Assert.AreEqual(0f, preservedLos.x, 1e-4f);
            Assert.AreEqual(1f, preservedLos.y, 1e-4f);
        }
        finally
        {
            if (existingCam != null) existingCam.SetActive(true);
        }
    }

    // -------------------------------------------------------------------------
    // L4: StageManager pool getters set transform.position BEFORE SetActive(true)
    // -------------------------------------------------------------------------

    [Test]
    public void L4_StageManager_GetMoneyItemFromPool_SetsPositionBeforeSetActive()
    {
        GameObject stageGo = MakeGO("Stage");
        Component stage = stageGo.AddComponent(GetGameType("StageManager"));
        GameObject parentGo = MakeGO("MoneyParent");

        GameObject prefab = MakeGO("MoneyPrefab");
        prefab.SetActive(false);
        prefab.AddComponent<EnablePositionRecorder>();

        Type poolType = GetGameType("SimplePool");
        object pool = Activator.CreateInstance(poolType, prefab, parentGo.transform, 1, 2, null, false);
        SetField(stage, "_moneyItemPool", pool);

        Vector2 target = new Vector2(12f, -7f);
        CallMethod(stage, "GetMoneyItemFromPool", target);

        EnablePositionRecorder rec = parentGo.GetComponentInChildren<EnablePositionRecorder>(true);
        Assert.IsNotNull(rec);
        Assert.IsTrue(rec.WasEnabled);
        Assert.AreEqual(target.x, rec.PositionOnEnable.x, 1e-4f, "Position must be set before SetActive(true)");
        Assert.AreEqual(target.y, rec.PositionOnEnable.y, 1e-4f, "Position must be set before SetActive(true)");
    }

    [Test]
    public void L4_StageManager_PoolGetters_PositionBeforeActivation_InSource()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/GameManagers/StageManager.cs");
        string source = File.ReadAllText(path);

        AssertOrderInMethod(source, "GetMoneyItemFromPool", "transform.position = targetPosition;", "SetActive(true);");
        AssertOrderInMethod(source, "GetDamageUIFromPool", "transform.position = position;", "SetActive(true);");
        AssertOrderInMethod(source, "PullEnemyFromObjectPool", "transform.position = spawnPosition;", "SetEnemyActive(enemy);");
    }

    private static void AssertOrderInMethod(string source, string methodName, string first, string second)
    {
        int methodIdx = source.IndexOf($"void {methodName}(", StringComparison.Ordinal);
        Assert.GreaterOrEqual(methodIdx, 0, $"Could not find method {methodName}");
        int firstIdx = source.IndexOf(first, methodIdx, StringComparison.Ordinal);
        int secondIdx = source.IndexOf(second, methodIdx, StringComparison.Ordinal);
        Assert.GreaterOrEqual(firstIdx, 0, $"Could not find '{first}' in {methodName}");
        Assert.GreaterOrEqual(secondIdx, 0, $"Could not find '{second}' in {methodName}");
        Assert.Less(firstIdx, secondIdx, $"In {methodName}, '{first}' must come before '{second}'");
    }

    // -------------------------------------------------------------------------
    // L5: BTSkill1Controller & YRSkill1Controller refresh active stacks on LevelUp
    // -------------------------------------------------------------------------

    private Component CreateMinimalPlayer()
    {
        GameObject playerGo = MakeGO("Player");
        Type playerType = GetGameType("PlayerScript");
        Component player = playerGo.AddComponent(playerType);
        SetStaticField(playerType, "Instance", player);

        Type charBaseType = GetGameType("CharacterBase");
        ScriptableObject charSO = MakeSO(charBaseType);
        SetField(charSO, "AttackMultiplier", 1f);
        SetField(player, "_selectedCharacter", charSO);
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

        return player;
    }

    private ScriptableObject CreateDummyItemSO()
    {
        ScriptableObject so = MakeSO(GetGameType("ItemSO"));
        SetField(so, "CooldownDuration", 1f);
        SetField(so, "DamageMultiplier", 1f);
        SetField(so, "Area", 1f);
        SetField(so, "ProjectileNum", 1);
        SetField(so, "KnockbackValue", 1f);
        return so;
    }

    [Test]
    public void L5_BTSkill1Controller_LevelUp_RefreshesActiveStacks()
    {
        Component player = CreateMinimalPlayer();
        GameObject skillGo = MakeGO("BTSkill1");
        Component skill = skillGo.AddComponent(GetGameType("BTSkill1Controller"));
        ScriptableObject itemSO = CreateDummyItemSO();
        CallMethod(skill, "SetWithSO", itemSO);

        // Simulate 5 active stacks at Lv.1 (buffValue = 0.01f -> +0.05f)
        object buff = GetField(skill, "_buff");
        SetField(skill, "_buffStack", 5);
        SetField(buff, "AttackMultiplierBuff", 0.05f);
        CallMethod(skill, "UpdateBuff");

        // Level up to Lv.2 (buffValue = 0.012f -> expected +0.06f)
        CallMethod(skill, "LevelUp");

        float updatedBuff = (float)GetField(buff, "AttackMultiplierBuff");
        Assert.AreEqual(0.06f, updatedBuff, 1e-5f, "BTSkill1Controller should refresh _buff.AttackMultiplierBuff on LevelUp");

        float playerAtk = (float)GetField(player, "_currentAttackMultiplier");
        Assert.AreEqual(1.06f, playerAtk, 1e-5f, "PlayerScript buff dictionary should receive refreshed BTSkill1 buff on LevelUp");
    }

    [Test]
    public void L5_YRSkill1Controller_LevelUp_RefreshesActiveStacks()
    {
        Component player = CreateMinimalPlayer();
        GameObject skillGo = MakeGO("YRSkill1");
        Component skill = skillGo.AddComponent(GetGameType("YRSkill1Controller"));
        ScriptableObject itemSO = CreateDummyItemSO();
        CallMethod(skill, "SetWithSO", itemSO);

        // Simulate 2 active stacks at Lv.1 (buffValue = 0.05f -> +0.10f)
        object buff = GetField(skill, "_buff");
        SetField(skill, "_buffStack", 2);
        SetField(buff, "AttackMultiplierBuff", 0.10f);
        CallMethod(skill, "UpdateBuff");

        // Level up to Lv.2 (buffValue = 0.07f -> expected +0.14f)
        CallMethod(skill, "LevelUp");

        float updatedBuff = (float)GetField(buff, "AttackMultiplierBuff");
        Assert.AreEqual(0.14f, updatedBuff, 1e-5f, "YRSkill1Controller should refresh _buff.AttackMultiplierBuff on LevelUp");

        float playerAtk = (float)GetField(player, "_currentAttackMultiplier");
        Assert.AreEqual(1.14f, playerAtk, 1e-5f, "PlayerScript buff dictionary should receive refreshed YRSkill1 buff on LevelUp");
    }

    // -------------------------------------------------------------------------
    // L5: BookController.Launch() float division & Cos/Sin convention
    // -------------------------------------------------------------------------

    [Test]
    public void L5_BookController_Launch_UsesFloatDivisionAndCosSinMatchingBookBehaviour()
    {
        CreateMinimalPlayer();

        // SoundFXManager stub so InstantiateProjectile doesn't throw
        GameObject sfxGo = MakeGO("SFX");
        Component sfx = sfxGo.AddComponent(GetGameType("SoundFXManager"));
        SetStaticField(GetGameType("SoundFXManager"), "Instance", sfx);

        // ProjectilePool stub
        GameObject poolGo = MakeGO("ProjectilePool");
        Component pool = poolGo.AddComponent(GetGameType("ProjectilePool"));
        SetStaticField(GetGameType("ProjectilePool"), "_instance", pool);

        // Book prefab with BookBehaviour
        GameObject bookPrefab = MakeGO("BookPrefab");
        bookPrefab.AddComponent(GetGameType("BookBehaviour"));

        // ItemSO
        ScriptableObject itemSO = CreateDummyItemSO();
        SetField(itemSO, "ProjectileItemPrefab", bookPrefab);
        SetField(itemSO, "ProjectileNum", 7);

        // BookController
        GameObject ctrlGo = MakeGO("BookController");
        Component ctrl = ctrlGo.AddComponent(GetGameType("BookController"));
        CallMethod(ctrl, "SetWithSO", itemSO);
        SetField(ctrl, "_projectileNum", 7);

        // Use DebugUsePool = false to avoid needing initialized ProjectilePool dictionary?
        // Actually ProjectilePool.Get handles new prefabs lazily; let's verify in Launch:
        SetField(ctrl, "_currentDeathtime", 5f);
        SetField(ctrl, "_currentSpeed", 1f);
        SetField(ctrl, "_currentSizeScale", 1f);

        // Suppress StartCoroutine / audio errors in EditMode if any
        LogAssert.ignoreFailingMessages = true;
        try
        {
            CallMethod(ctrl, "Launch");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        IList projectiles = (IList)GetField(ctrl, "CurrentProjectiles");
        Assert.AreEqual(7, projectiles.Count, "Expected 7 books launched");

        float expectedAngleStep = 360f / 7f;
        float radius = 4f;
        Component book1 = (Component)projectiles[1];
        float angle1 = (float)GetField(book1, "angle");
        Assert.AreEqual(expectedAngleStep, angle1, 1e-4f, "Angle step must use float division (360f / _projectileNum)");

        float expectedX = Mathf.Cos(expectedAngleStep * Mathf.Deg2Rad) * radius;
        float expectedY = Mathf.Sin(expectedAngleStep * Mathf.Deg2Rad) * radius;
        Assert.AreEqual(expectedX, book1.transform.position.x, 1e-3f, "Book X must use Cos(angle) matching BookBehaviour.Update()");
        Assert.AreEqual(expectedY, book1.transform.position.y, 1e-3f, "Book Y must use Sin(angle) matching BookBehaviour.Update()");
    }

    // -------------------------------------------------------------------------
    // L5: LavaBehaviour.TurnToLava() zeroes angularVelocity
    // -------------------------------------------------------------------------

    [Test]
    public void L5_LavaBehaviour_TurnToLava_ZeroesAngularVelocity_InSource()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/CharacterScripts/CharacterItemSkillScripts/WeaponScripts/WeaponBehaviours/LavaBehaviour.cs");
        string source = File.ReadAllText(path);

        int idx = source.IndexOf("IEnumerator TurnToLava()", StringComparison.Ordinal);
        Assert.GreaterOrEqual(idx, 0, "Could not find TurnToLava coroutine");
        string body = source.Substring(idx);
        StringAssert.Contains("_rb.angularVelocity = 0f;", body, "TurnToLava() must zero _rb.angularVelocity");
    }

    // -------------------------------------------------------------------------
    // L6: Reusable List<Collider2D> OverlapCircle buffers (never truncate)
    // -------------------------------------------------------------------------

    [Test]
    public void L6_OverlapCircleControllers_UseListCollider2DBuffer()
    {
        string[] typeNames =
        {
            "ShotgunHitController",
            "SwordController",
            "HeadphoneController",
            "YRSkill1Controller"
        };

        foreach (string typeName in typeNames)
        {
            Type t = GetGameType(typeName);
            FieldInfo fi = t.GetField("_hitBuffer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(fi, $"{typeName} must have _hitBuffer field");
            Assert.AreEqual(typeof(List<Collider2D>), fi.FieldType, $"{typeName}._hitBuffer must be List<Collider2D>, not a fixed Collider2D[] array");
        }
    }

    // -------------------------------------------------------------------------
    // L6: ItemController.Update() preserves cooldown overshoot with clamp
    // -------------------------------------------------------------------------

    [Test]
    public void L6_ItemController_Update_PreservesCooldownOvershoot()
    {
        CreateMinimalPlayer();
        GameObject ctrlGo = MakeGO("ItemCtrl");
        Component ctrl = ctrlGo.AddComponent(GetGameType("ItemController"));
        ScriptableObject itemSO = CreateDummyItemSO();
        SetField(itemSO, "CooldownDuration", 0.3f);
        SetField(itemSO, "CooldownWaitUntilProjectileDeath", false);
        CallMethod(ctrl, "SetWithSO", itemSO);

        // Set cooldown so that after Update subtracts Time.deltaTime, it is exactly -0.03f
        SetField(ctrl, "_currentCooldown", -0.03f + Time.deltaTime);
        SetField(ctrl, "_hasLaunchedSinceReset", false);

        CallMethod(ctrl, "Update");

        float nextCooldown = (float)GetField(ctrl, "_currentCooldown");
        Assert.AreEqual(0.27f, nextCooldown, 1e-4f, "Update() should preserve negative cooldown overshoot (0.3f - 0.03f = 0.27f)");
    }

    [Test]
    public void L6_ItemController_Update_ClampsLagSpikeSoNoBurstOccurs()
    {
        CreateMinimalPlayer();
        GameObject ctrlGo = MakeGO("ItemCtrl");
        Component ctrl = ctrlGo.AddComponent(GetGameType("ItemController"));
        ScriptableObject itemSO = CreateDummyItemSO();
        SetField(itemSO, "CooldownDuration", 0.3f);
        SetField(itemSO, "CooldownWaitUntilProjectileDeath", false);
        CallMethod(ctrl, "SetWithSO", itemSO);

        // Simulate a 2-second lag spike
        SetField(ctrl, "_currentCooldown", -2.0f + Time.deltaTime);
        SetField(ctrl, "_hasLaunchedSinceReset", false);

        CallMethod(ctrl, "Update");

        float nextCooldown = (float)GetField(ctrl, "_currentCooldown");
        Assert.AreEqual(0.3f, nextCooldown, 1e-4f, "Long lag spike must clamp cooldown to full duration instead of firing a burst");
    }
}

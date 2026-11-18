using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;

public class WeaponAndSkillBugTests
{
    private GameObject _hostGo;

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

    private ScriptableObject CreateItemSO(int projectileNum = 1, float knockback = 1f, float cooldown = 1f, int weaponTypeInt = 1)
    {
        Type itemSoType = GetGameType("ItemSO");
        Type weaponTypeEnum = GetGameType("WeaponType");
        ScriptableObject so = ScriptableObject.CreateInstance(itemSoType);
        SetField(so, "ItemName", "TestItem");
        SetField(so, "ProjectileNum", projectileNum);
        SetField(so, "KnockbackValue", knockback);
        SetField(so, "CooldownDuration", cooldown);
        SetField(so, "WeaponType", Enum.ToObject(weaponTypeEnum, weaponTypeInt)); // 0=MELEE, 1=RANGED, 2=NONE
        return so;
    }

    [SetUp]
    public void SetUp()
    {
        _hostGo = new GameObject("TestHost");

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

        Component stage = _hostGo.AddComponent(stageType);
        SetStaticField(stageType, "Instance", stage);
        SetField(stage, "onEnemyKilled", new UnityEvent());

        Component control = _hostGo.AddComponent(controlType);
        SetStaticField(controlType, "Instance", control);

        SetStaticField(GetGameType("BuffUIScript"), "Instance", null);
        SetStaticField(GetGameType("CharacterInfoUIScript"), "Instance", null);
        SetStaticField(GetGameType("HPBar"), "Instance", null);
    }

    [TearDown]
    public void TearDown()
    {
        SetStaticField(GetGameType("PlayerScript"), "Instance", null);
        SetStaticField(GetGameType("StageManager"), "Instance", null);
        SetStaticField(GetGameType("BuffUIScript"), "Instance", null);
        SetStaticField(GetGameType("PlayerControl"), "Instance", null);
        if (_hostGo != null)
            UnityEngine.Object.DestroyImmediate(_hostGo);
    }

    [Test]
    public void GTGunController_Level2And7_PreserveAdditionalProjectiles()
    {
        Component ctrl = _hostGo.AddComponent(GetGameType("GTGunController"));
        ScriptableObject so = CreateItemSO(projectileNum: 1, weaponTypeInt: 1);
        CallMethod(ctrl, "SetWithSO", so);
        Assert.AreEqual(1, (int)GetField(ctrl, "_projectileNum"));

        CallMethod(ctrl, "LevelUp"); // Level 2 -> +1 projectile
        Assert.AreEqual(2, (int)GetField(ctrl, "_projectileNum"), "Level 2 should increase _projectileNum to 2");

        for (int lv = 3; lv <= 7; lv++)
            CallMethod(ctrl, "LevelUp"); // Level 7 -> +2 more projectiles
        Assert.AreEqual(4, (int)GetField(ctrl, "_projectileNum"), "Level 7 should increase _projectileNum to 4");
    }

    [Test]
    public void YRGunController_Level2And7_PreserveAdditionalProjectiles()
    {
        Component ctrl = _hostGo.AddComponent(GetGameType("YRGunController"));
        ScriptableObject so = CreateItemSO(projectileNum: 1, weaponTypeInt: 1);
        CallMethod(ctrl, "SetWithSO", so);

        CallMethod(ctrl, "LevelUp"); // Level 2 -> +1 projectile
        Assert.AreEqual(2, (int)GetField(ctrl, "_projectileNum"), "Level 2 should increase _projectileNum to 2");

        for (int lv = 3; lv <= 7; lv++)
            CallMethod(ctrl, "LevelUp"); // Level 7 -> +2 more projectiles
        Assert.AreEqual(4, (int)GetField(ctrl, "_projectileNum"), "Level 7 should increase _projectileNum to 4");
    }

    [Test]
    public void GarlicController_Level7_PreservesKnockbackBonus()
    {
        Component ctrl = _hostGo.AddComponent(GetGameType("GarlicController"));
        ScriptableObject so = CreateItemSO(knockback: 1f, weaponTypeInt: 0);
        CallMethod(ctrl, "SetWithSO", so);

        for (int lv = 2; lv <= 7; lv++)
            CallMethod(ctrl, $"Level{lv}Effect");
        CallMethod(ctrl, "ApplyStats");

        Assert.AreEqual(6f, (float)GetField(ctrl, "_currentKnockbackValue"), 0.001f, "Level 7 Garlic should add +5 knockback");
    }

    [Test]
    public void BTSkill1Controller_BuffPurge_ResetsAttackMultiplierBuffToZero()
    {
        Component ctrl = _hostGo.AddComponent(GetGameType("BTSkill1Controller"));
        ScriptableObject so = CreateItemSO(weaponTypeInt: 2);
        CallMethod(ctrl, "SetWithSO", so);

        object buff = GetField(ctrl, "_buff");
        SetField(ctrl, "_buffStack", 5);
        SetField(buff, "AttackMultiplierBuff", 0.05f);

        CallMethod(ctrl, "BuffPurge");

        Assert.AreEqual(0, (int)GetField(ctrl, "_buffStack"));
        Assert.AreEqual(0f, (float)GetField(buff, "AttackMultiplierBuff"), 0.0001f, "BuffPurge must zero AttackMultiplierBuff");
    }

    [Test]
    public void SakeController_ApplyStats_PreservesOneSecondCooldown_And_EatBuffAppliesBuffValues()
    {
        Component ctrl = _hostGo.AddComponent(GetGameType("SakeController"));
        ScriptableObject so = CreateItemSO(cooldown: 5f, weaponTypeInt: 2);
        CallMethod(ctrl, "SetWithSO", so);
        CallMethod(ctrl, "Start");
        CallMethod(ctrl, "ApplyStats");

        Assert.AreEqual(1.0f, (float)GetField(ctrl, "_currentCooldownDuration"), 0.001f, "Sake cooldown should stay 1.0s after ApplyStats");

        IEnumerator eatEnum = (IEnumerator)CallMethod(ctrl, "EatBuff");
        eatEnum.MoveNext(); // runs first half before WaitForSeconds(10f)

        object buff = GetField(ctrl, "_buff");
        Assert.AreEqual(5, (int)GetField(ctrl, "_buffStack"));
        Assert.AreEqual(0.05f, (float)GetField(buff, "AttackMultiplierBuff"), 0.0001f, "EatBuff must update AttackMultiplierBuff");
    }

    [Test]
    public void SheepController_ApplyStats_DoesNotReentrantlyFireOnStatChange()
    {
        Component ctrl = _hostGo.AddComponent(GetGameType("SheepController"));
        ScriptableObject so = CreateItemSO(weaponTypeInt: 2);
        CallMethod(ctrl, "SetWithSO", so);

        Component player = (Component)GetGameType("PlayerScript").GetField("Instance").GetValue(null);
        UnityEvent onStatChange = (UnityEvent)GetField(player, "onStatChange");
        int firedCount = 0;
        onStatChange.AddListener(() => firedCount++);

        CallMethod(ctrl, "ApplyStats");
        Assert.AreEqual(0, firedCount, "ApplyStats must not call UpdateBuff and re-fire onStatChange");
    }

    [Test]
    public void EnemyProjectileScript_ReturnsToProjectilePoolOnDeactivate_AndReusesInstance()
    {
        Type epType = GetGameType("EnemyProjectileScript");
        Type poolType = GetGameType("ProjectilePool");

        GameObject prefab = new GameObject("EnemyProjPrefab");
        prefab.AddComponent<Rigidbody2D>();
        prefab.AddComponent(epType);

        object poolInstance = null;
        try
        {
            poolInstance = poolType.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).GetValue(null);
            GameObject first = (GameObject)CallMethod(poolInstance, "Get", prefab, null, Vector3.zero);
            Component ep = first.GetComponent(epType);

            CallMethod(ep, "InitializeProjectile", 12f);
            CallMethod(ep, "Deactivate");

            Assert.IsFalse(first.activeSelf, "Deactivated enemy projectile should be inactive");

            GameObject second = (GameObject)CallMethod(poolInstance, "Get", prefab, null, Vector3.one);
            Assert.AreSame(first, second, "ProjectilePool should reuse the deactivated enemy projectile");
            CallMethod(ep, "Deactivate");
        }
        finally
        {
            if (poolInstance is Component poolComp && poolComp != null)
                UnityEngine.Object.DestroyImmediate(poolComp.gameObject);
            UnityEngine.Object.DestroyImmediate(prefab);
        }
    }

    [Test]
    public void FoodItemScript_Deactivate_ReturnsBurgerToSimplePool()
    {
        Type foodType = GetGameType("FoodItemScript");
        Type foodBaseType = GetGameType("FoodBase");
        Type simplePoolType = GetGameType("SimplePool");

        GameObject prefab = new GameObject("BurgerPrefab");
        SpriteRenderer sr = prefab.AddComponent<SpriteRenderer>();
        Component foodPrefabComp = prefab.AddComponent(foodType);
        ScriptableObject foodSo = ScriptableObject.CreateInstance(foodBaseType);
        SetField(foodSo, "HealValue", 20f);
        SetField(foodSo, "IsBasicBurger", true);
        SetField(foodPrefabComp, "_itemSprite", sr);
        SetField(foodPrefabComp, "_foodData", foodSo);

        try
        {
            object pool = Activator.CreateInstance(simplePoolType, prefab, _hostGo.transform, 1, 10, null, false);
            GameObject first = (GameObject)CallMethod(pool, "Get");
            first.SetActive(true);

            Component foodInst = first.GetComponent(foodType);
            CallMethod(foodInst, "Deactivate");

            Assert.IsFalse(first.activeSelf, "Burger should be deactivated and returned to pool");
            GameObject second = (GameObject)CallMethod(pool, "Get");
            Assert.AreSame(first, second, "SimplePool should reuse the released burger instance");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(prefab);
            UnityEngine.Object.DestroyImmediate(foodSo);
        }
    }

    [Test]
    public void ItemSlotScript_CachesSlotComponentReferencesOnSlotUpdate()
    {
        Type slotType = GetGameType("ItemSlotScript");
        Component slotScript = _hostGo.AddComponent(slotType);

        GameObject weaponParent = new GameObject("WeaponParent");
        GameObject utilityParent = new GameObject("UtilityParent");
        weaponParent.transform.SetParent(_hostGo.transform);
        utilityParent.transform.SetParent(_hostGo.transform);

        GameObject slotPrefab = new GameObject("SlotPrefab");
        slotPrefab.transform.SetParent(_hostGo.transform);
        slotPrefab.AddComponent<UnityEngine.UI.Image>();

        SetField(slotScript, "_weaponParent", weaponParent);
        SetField(slotScript, "_utilityParent", utilityParent);
        SetField(slotScript, "_weaponPrefab", slotPrefab);
        SetField(slotScript, "_utilityPrefab", slotPrefab);

        Component player = (Component)GetGameType("PlayerScript").GetField("Instance").GetValue(null);
        SetField(player, "_weaponSlotCount", 3);
        SetField(player, "_itemSlotCount", 3);

        CallMethod(slotScript, "SlotUpdate", player);

        IList weaponRefs = (IList)GetField(slotScript, "_weaponSlotRefs");
        IList itemRefs = (IList)GetField(slotScript, "_itemSlotRefs");
        Assert.AreEqual(3, weaponRefs.Count, "Should cache 3 weapon slot component refs");
        Assert.AreEqual(3, itemRefs.Count, "Should cache 3 utility slot component refs");
    }
}

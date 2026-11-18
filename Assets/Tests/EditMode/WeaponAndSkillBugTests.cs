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
}

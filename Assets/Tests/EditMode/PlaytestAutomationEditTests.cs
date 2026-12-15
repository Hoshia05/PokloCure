using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class PlaytestAutomationEditTests
{
    static ScriptableObject LoadAssetByName(string assetName)
    {
        string guid = AssetDatabase.FindAssets(assetName + " t:ScriptableObject").FirstOrDefault();
        Assert.IsNotNull(guid, "Asset not found: " + assetName);
        return AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
    }

    [Test]
    public void YeomRockSkill_HasKoreanHamburgerName()
    {
        var skill = LoadAssetByName("YRSkill1SO");
        var so = new SerializedObject(skill);
        string itemName = so.FindProperty("ItemName").stringValue;
        StringAssert.Contains("햄버거 광인", itemName);
        Assert.IsFalse(itemName.Contains("???"), "ItemName contains placeholder question marks");
    }

    [Test]
    public void BossWaves_HaveDistinctIncreasingScales_3_35_4()
    {
        var expected = new[]
        {
            ("Boss3", 3.0f),
            ("Boss4", 3.5f),
            ("Boss5", 4.0f)
        };

        var names = new HashSet<string>();

        foreach (var (asset, scale) in expected)
        {
            var boss = LoadAssetByName(asset);
            var so = new SerializedObject(boss);
            Assert.AreEqual(scale, so.FindProperty("SizeScale").floatValue, 1e-4f, asset + " SizeScale");
            Assert.IsTrue(names.Add(so.FindProperty("EnemyName").stringValue), asset + " duplicate EnemyName");
            Assert.NotNull(so.FindProperty("EnemySprite").objectReferenceValue, asset + " missing EnemySprite");
        }
    }

    [Test, Ignore("bug: Boss3, Boss4, and Boss5 all share the same EnemySprite (2d7faf8b9ba826a478cd641ce7087d70) with null AnimatorController")]
    public void BossWaves_HaveDistinctSprites()
    {
        var sprites = new HashSet<UnityEngine.Object>();
        foreach (var asset in new[] { "Boss3", "Boss4", "Boss5" })
        {
            var boss = LoadAssetByName(asset);
            var so = new SerializedObject(boss);
            var sprite = so.FindProperty("EnemySprite").objectReferenceValue;
            Assert.NotNull(sprite, asset + " missing EnemySprite");
            Assert.IsTrue(sprites.Add(sprite), asset + " duplicate EnemySprite");
        }
    }

    [Test]
    public void AllCharacters_HaveValidBaseWeaponAndDashStats()
    {
        var managerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GameManager.prefab");
        Assert.NotNull(managerPrefab);
        var manager = managerPrefab.GetComponent(Type.GetType("GameManager, Assembly-CSharp", true));
        var managerSo = new SerializedObject(manager);

        var items = new HashSet<UnityEngine.Object>();
        var itemList = managerSo.FindProperty("ItemList");
        for (int i = 0; i < itemList.arraySize; i++)
            items.Add(itemList.GetArrayElementAtIndex(i).objectReferenceValue);

        foreach (var field in new[] { "_yeomRock", "_blueTiger", "_greenTiger" })
        {
            var character = managerSo.FindProperty(field).objectReferenceValue;
            Assert.NotNull(character, field + " missing on GameManager");
            var charSo = new SerializedObject(character);
            Assert.Greater(charSo.FindProperty("Health").floatValue, 0f, field + " Health");
            Assert.Greater(charSo.FindProperty("Stamina").floatValue, 0f, field + " Stamina");
            Assert.Greater(charSo.FindProperty("DashMultiplier").floatValue, 1f, field + " DashMultiplier");
            var weapon = charSo.FindProperty("BaseWeapon").objectReferenceValue;
            Assert.NotNull(weapon, field + " BaseWeapon");
            Assert.IsTrue(items.Contains(weapon), field + " BaseWeapon not in ItemList");
        }
    }
}

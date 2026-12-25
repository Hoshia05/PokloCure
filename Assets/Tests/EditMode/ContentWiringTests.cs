using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public class ContentWiringTests
{
    [Test]
    public void SelectScene_OffersYeomRockWithStartingData()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SelectScreen.unity", OpenSceneMode.Additive);
        try
        {
            var type = Type.GetType("ChracterSelectScript, Assembly-CSharp");
            var method = type.GetMethod("SelectYeomRock");
            Assert.NotNull(method, "Selection handler missing");
            bool wired = false;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                    for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                        wired |= button.onClick.GetPersistentMethodName(i) == "SelectYeomRock";
            Assert.IsTrue(wired, "YeomRock button missing");
            var character = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Scripts/CharacterScripts/CharacterSOs/YeomRock.asset");
            Assert.NotNull(character);
            var characterData = new SerializedObject(character);
            var weapon = characterData.FindProperty("BaseWeapon").objectReferenceValue;
            Assert.NotNull(weapon);
            Assert.AreEqual(characterData.FindProperty("characterLabel").intValue, new SerializedObject(weapon).FindProperty("characterLabel").intValue);
            Assert.Greater(characterData.FindProperty("Health").floatValue, 0);
            Assert.Greater(characterData.FindProperty("Stamina").floatValue, 0);
            var manager = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GameManager.prefab");
            var managerType = Type.GetType("GameManager, Assembly-CSharp");
            var managerData = new SerializedObject(manager.GetComponent(managerType));
            Assert.AreEqual(character, managerData.FindProperty("_yeomRock").objectReferenceValue);
            var items = managerData.FindProperty("ItemList");
            bool weaponInPool = false;
            for (int i = 0; i < items.arraySize; i++)
                weaponInPool |= items.GetArrayElementAtIndex(i).objectReferenceValue == weapon;
            Assert.IsTrue(weaponInPool, "Starting weapon must be available for upgrades");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    [Test]
    public void GameScene_HasConfiguredBossMilestones()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Additive);
        try
        {
            var type = Type.GetType("StageManager, Assembly-CSharp");
            Component stage = null;
            foreach (var root in scene.GetRootGameObjects())
                if ((stage = root.GetComponentInChildren(type, true)) != null) break;
            Assert.NotNull(stage);
            var waves = new SerializedObject(stage).FindProperty("_bossWaves");
            Assert.NotNull(waves, "Boss schedule missing");
            Assert.Greater(waves.arraySize, 0);
            for (int i = 0; i < waves.arraySize; i++)
            {
                var wave = waves.GetArrayElementAtIndex(i);
                Assert.Greater(wave.FindPropertyRelative("TimeSeconds").floatValue, 0);
                Assert.NotNull(wave.FindPropertyRelative("Boss").objectReferenceValue);
                Assert.Greater(wave.FindPropertyRelative("Multiplier").floatValue, 0);
            }
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    static SerializedProperty LoadItemList()
    {
        var manager = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GameManager.prefab");
        var managerType = Type.GetType("GameManager, Assembly-CSharp");
        return new SerializedObject(manager.GetComponent(managerType)).FindProperty("ItemList");
    }

    [Test]
    public void ItemList_OffersYeomRockSkill_SoItAppearsInLevelUps()
    {
        var skill = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Scripts/CharacterScripts/CharacterItemSkillScripts/SkillScripts/SkillSOs/YRSkill1SO.asset");
        if (skill == null)
        {
            string guid = System.Linq.Enumerable.First(AssetDatabase.FindAssets("YRSkill1SO t:ScriptableObject"));
            skill = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
        }
        Assert.NotNull(skill);
        var items = LoadItemList();
        bool found = false;
        for (int i = 0; i < items.arraySize; i++)
            found |= items.GetArrayElementAtIndex(i).objectReferenceValue == skill;
        Assert.IsTrue(found, "YRSkill1SO (hamburger aura) is not in GameManager.ItemList");
    }

    [Test]
    public void ItemList_EveryEntryIsPlayable()
    {
        var items = LoadItemList();
        for (int i = 0; i < items.arraySize; i++)
        {
            var so = new SerializedObject(items.GetArrayElementAtIndex(i).objectReferenceValue);
            string name = so.targetObject.name;
            Assert.IsNotEmpty(so.FindProperty("ItemName").stringValue, name + ": no ItemName");
            Assert.NotNull(so.FindProperty("ControllerScript").objectReferenceValue, name + ": no controller");
            Assert.NotNull(so.FindProperty("ItemImage").objectReferenceValue, name + ": no icon");
            Assert.AreEqual(so.FindProperty("ItemMaxLevel").intValue, so.FindProperty("ItemDescription").arraySize, name + ": description count != max level");
        }
    }

    [Test]
    public void WeaponProjectilePrefabs_HaveNoUnassignedSerializedReferences()
    {
        var missing = new System.Collections.Generic.List<string>();
        var checkedPrefabs = new System.Collections.Generic.HashSet<string>();

        foreach (string guid in AssetDatabase.FindAssets("t:ItemSO"))
        {
            string soPath = AssetDatabase.GUIDToAssetPath(guid);
            var soAsset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(soPath);
            if (soAsset == null) continue;

            var so = new SerializedObject(soAsset);
            var itemType = so.FindProperty("ItemType");
            if (itemType == null || itemType.intValue != 1) continue; // ItemType.WEAPON == 1

            var prefabProp = so.FindProperty("ProjectileItemPrefab");
            if (prefabProp == null || prefabProp.objectReferenceValue is not GameObject prefab) continue;

            string prefabPath = AssetDatabase.GetAssetPath(prefab);
            if (!checkedPrefabs.Add(prefabPath)) continue;

            foreach (var mb in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null)
                {
                    missing.Add($"{prefabPath}: missing script component");
                    continue;
                }

                var serialized = new SerializedObject(mb);
                var prop = serialized.GetIterator();
                bool enterChildren = true;
                while (prop.NextVisible(enterChildren))
                {
                    enterChildren = true;
                    if (prop.name == "m_Script") continue;
                    // Parameterless UnityEvent persistent calls always serialize a null m_ObjectArgument.
                    if (prop.propertyPath.EndsWith(".m_Arguments.m_ObjectArgument")) continue;
                    if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue == null)
                    {
                        missing.Add($"{prefabPath} -> {mb.gameObject.name}.{mb.GetType().Name}.{prop.propertyPath}");
                    }
                }
            }
        }

        Assert.Greater(checkedPrefabs.Count, 0, "Expected to inspect at least one weapon projectile prefab");
        Assert.IsEmpty(missing, "Unassigned serialized object references found:\n" + string.Join("\n", missing));
    }
}

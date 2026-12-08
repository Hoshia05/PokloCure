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
}

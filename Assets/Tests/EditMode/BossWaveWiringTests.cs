using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BossWaveWiringTests
{
    const string BossPrefabPath = "Assets/Prefabs/EnemyPrefab/EnemyBossCharacter.prefab";

    static GameObject LoadBoss() => AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
    static Type T(string name) => Type.GetType(name + ", Assembly-CSharp");

    [Test]
    public void BossPrefab_HasSpriteRendererAssigned_SoInitializeCannotThrow()
    {
        // StageManager.TrySpawnBoss calls InitializeWithSO; a null SpriteRenderer throws before the
        // wave is marked spawned, which would respawn a boss every frame.
        var script = LoadBoss().GetComponent(T("BossScript"));
        Assert.NotNull(script);
        Assert.NotNull(new SerializedObject(script).FindProperty("SpriteRenderer").objectReferenceValue,
            "BossScript.SpriteRenderer is not assigned on the boss prefab");
    }

    [Test]
    public void BossPrefab_HasChaseFsm_AndEnemyLayer()
    {
        var boss = LoadBoss();
        Assert.NotNull(boss.GetComponent(T("EnemyFSM")), "Boss cannot move without EnemyFSM");
        Assert.AreEqual(LayerMask.NameToLayer("Enemy"), boss.layer, "Overlap-based weapons only hit the Enemy layer");
    }

    [Test]
    public void BossPrefab_InitializeWithSO_DoesNotThrow_ForEveryWave()
    {
        foreach (var n in new[] { "Boss3", "Boss4", "Boss5" })
        {
            var so = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Scripts/EnemyScripts/EnemySOs/" + n + ".asset");
            Assert.NotNull(so, n);
            var go = UnityEngine.Object.Instantiate(LoadBoss());
            try
            {
                var script = go.GetComponent(T("BossScript"));
                var init = T("EnemyScript").GetMethod("InitializeWithSO");
                Assert.DoesNotThrow(() => init.Invoke(script, new object[] { so }), so.name);
                Assert.Greater(go.transform.localScale.x, 1.5f, so.name + " should render larger than a normal enemy");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }

    [Test]
    public void YeomRockDescription_IsReadableText()
    {
        var path = "Assets/Scripts/UIScript/ChracterSelectionDescriptionScript.cs";
        var text = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8);
        int i = text.IndexOf("UpdateYeomRock", StringComparison.Ordinal);
        Assert.GreaterOrEqual(i, 0);
        var body = text.Substring(i, text.IndexOf('}', i) - i);
        Assert.IsFalse(body.Contains("???"), "YeomRock description was saved as literal question marks");
    }
}

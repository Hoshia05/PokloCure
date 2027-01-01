using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BossSpawnRingTests
{
    [Test]
    public void AllBosses_Clear16By9CameraAtEverySpawnAngle()
    {
        string scene = File.ReadAllText("Assets/Scenes/GameScene.unity");
        var size = Regex.Match(scene, @"orthographic size: ([\d.]+)");
        Assert.IsTrue(size.Success, "Game camera orthographic size missing");
        float halfHeight = float.Parse(size.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(12f, halfHeight, "Reassess the boss ring when the game camera changes");
        float halfWidth = halfHeight * 16f / 9f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/EnemyPrefab/EnemyBossCharacter.prefab");
        var collider = prefab.GetComponent<CircleCollider2D>();
        float spawnRadius = (float)System.Type.GetType("StageManager, Assembly-CSharp", true).GetField("BossSpawnInnerRadius").GetRawConstantValue();
        var failures = new System.Collections.Generic.List<string>();
        foreach (string name in new[] { "MegaLemonDongja", "MegaShurikenDongja", "Boss3", "Boss4", "Boss5" })
        {
            var boss = AssetDatabase.LoadAssetAtPath<ScriptableObject>($"Assets/Scripts/EnemyScripts/EnemySOs/{name}.asset");
            Assert.NotNull(boss, name);
            var data = new SerializedObject(boss);
            var sprite = (Sprite)data.FindProperty("EnemySprite").objectReferenceValue;
            float scale = data.FindProperty("SizeScale").floatValue;
            float configuredRadius = data.FindProperty("ColliderRadius").floatValue;
            Assert.NotNull(sprite, name);
            var texture = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))));
                var pixels = texture.GetPixels32();
                float xExtent = 0, yExtent = 0;
                for (int y = 0; y < texture.height; y++)
                for (int x = 0; x < texture.width; x++)
                {
                    if (pixels[y * texture.width + x].a == 0) continue;
                    xExtent = Mathf.Max(xExtent, Mathf.Abs(x - sprite.pivot.x), Mathf.Abs(x + 1 - sprite.pivot.x));
                    yExtent = Mathf.Max(yExtent, Mathf.Abs(y - sprite.pivot.y), Mathf.Abs(y + 1 - sprite.pivot.y));
                }
                float radius = configuredRadius > 0 ? configuredRadius : collider.radius;
                float xBound = Mathf.Max(xExtent / sprite.pixelsPerUnit, Mathf.Abs(collider.offset.x) + radius) * scale;
                float yBound = Mathf.Max(yExtent / sprite.pixelsPerUnit, Mathf.Abs(collider.offset.y) + radius) * scale;
                int overlaps = 0;
                for (int angle = 0; angle < 360; angle++)
                {
                    float radians = angle * Mathf.Deg2Rad;
                    float x = Mathf.Abs(Mathf.Cos(radians) * spawnRadius);
                    float y = Mathf.Abs(Mathf.Sin(radians) * spawnRadius);
                    if (x <= halfWidth + xBound && y <= halfHeight + yBound) overlaps++;
                }
                float requiredRadius = Mathf.Sqrt(Mathf.Pow(halfWidth + xBound, 2) + Mathf.Pow(halfHeight + yBound, 2));
                TestContext.WriteLine($"{name}: extents {xBound:F3} x {yBound:F3}, radius needed > {requiredRadius:F3}, overlaps {overlaps}/360");
                if (overlaps > 0 || spawnRadius <= requiredRadius)
                    failures.Add($"{name}: {overlaps}/360 overlaps; radius must exceed {requiredRadius:F3}");
            }
            finally { Object.DestroyImmediate(texture); }
        }
        Assert.IsEmpty(failures, string.Join("; ", failures));
    }
}

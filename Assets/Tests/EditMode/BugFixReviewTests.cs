using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class BugFixReviewTests
{
    [Test]
    public void StarterWeapons_AllHaveProjectileSound()
    {
        string[] characterAssets =
        {
            "Assets/Scripts/CharacterScripts/CharacterSOs/YeomRock.asset",
            "Assets/Scripts/CharacterScripts/CharacterSOs/BlueTiger.asset",
            "Assets/Scripts/CharacterScripts/CharacterSOs/GreenTiger.asset",
        };

        foreach (string path in characterAssets)
        {
            var character = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (character == null)
            {
                string fileName = Path.GetFileNameWithoutExtension(path);
                string[] guids = AssetDatabase.FindAssets($"{fileName} t:ScriptableObject");
                Assert.IsNotEmpty(guids, $"Could not find character SO: {fileName}");
                character = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            var weapon = new SerializedObject(character).FindProperty("BaseWeapon").objectReferenceValue;
            Assert.NotNull(weapon, $"{character.name}: BaseWeapon is null");

            var sound = new SerializedObject(weapon).FindProperty("ProjectileSound").objectReferenceValue;
            Assert.NotNull(sound, $"{character.name}'s starter weapon ({weapon.name}) has no ProjectileSound");
        }
    }

    [Test]
    public void YeomRockGunSO_IsDestroyedAfterPierce()
    {
        var gun = AssetDatabase.LoadAssetAtPath<ScriptableObject>(
            "Assets/Scripts/CharacterScripts/CharacterItemSkillScripts/WeaponScripts/WeaponScriptableObjects/YeomRockGunSO.asset");
        Assert.NotNull(gun, "YeomRockGunSO.asset missing");

        var flag = new SerializedObject(gun).FindProperty("WeaponDestroyedAfterPierce");
        Assert.NotNull(flag, "WeaponDestroyedAfterPierce property missing");
        Assert.IsTrue(flag.boolValue, "YeomRockGunSO should destroy/release bullets once pierce is exhausted");
    }

    [Test]
    public void Bosses_OpaqueSpritePixels_AreAtLeast70PercentInsideCollider()
    {
        var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/EnemyPrefab/EnemyBossCharacter.prefab");
        Assert.NotNull(bossPrefab, "EnemyBossCharacter.prefab missing");
        var prefabCollider = bossPrefab.GetComponent<CircleCollider2D>();
        Assert.NotNull(prefabCollider, "EnemyBossCharacter.prefab missing CircleCollider2D");
        float defaultRadius = prefabCollider.radius;

        string[] bossPaths =
        {
            "Assets/Scripts/EnemyScripts/EnemySOs/Boss3.asset",
            "Assets/Scripts/EnemyScripts/EnemySOs/Boss4.asset",
            "Assets/Scripts/EnemyScripts/EnemySOs/Boss5.asset",
        };

        foreach (string path in bossPaths)
        {
            var bossSO = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            Assert.NotNull(bossSO, $"Missing {path}");
            var so = new SerializedObject(bossSO);

            var sprite = so.FindProperty("EnemySprite").objectReferenceValue as Sprite;
            Assert.NotNull(sprite, $"{bossSO.name}: EnemySprite missing");

            var radiusProp = so.FindProperty("ColliderRadius");
            float effectiveRadius = (radiusProp != null && radiusProp.floatValue > 0f)
                ? radiusProp.floatValue
                : defaultRadius;

            float fraction = ComputeOpaquePixelFractionInCircle(sprite, effectiveRadius, prefabCollider.offset);
            Assert.GreaterOrEqual(fraction, 0.70f,
                $"{bossSO.name}: only {fraction * 100f:F1}% of opaque pixels fall inside collider radius {effectiveRadius}");
        }
    }

    static float ComputeOpaquePixelFractionInCircle(Sprite sprite, float localRadius, Vector2 localOffset)
    {
        string assetPath = AssetDatabase.GetAssetPath(sprite);
        byte[] bytes = File.ReadAllBytes(assetPath);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Assert.IsTrue(tex.LoadImage(bytes), $"Failed to load texture bytes from {assetPath}");
            Color32[] pixels = tex.GetPixels32();
            int w = tex.width;
            int h = tex.height;
            float ppu = sprite.pixelsPerUnit;
            Vector2 pivot = sprite.pivot;

            int total = 0;
            int inside = 0;
            float rSq = localRadius * localRadius;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (pixels[y * w + x].a <= 16)
                        continue;

                    total++;
                    float lx = (x + 0.5f - pivot.x) / ppu - localOffset.x;
                    float ly = (y + 0.5f - pivot.y) / ppu - localOffset.y;
                    if (lx * lx + ly * ly <= rSq)
                        inside++;
                }
            }

            Assert.Greater(total, 0, $"{sprite.name}: no opaque pixels found");
            return (float)inside / total;
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }
}

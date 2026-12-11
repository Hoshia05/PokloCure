using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Drives the real scenes. Game code lives in Assembly-CSharp (no asmdef), so it is reached by reflection.
public abstract class GameDriver
{
    protected const float Step = 0.1f;   // game seconds per rendered frame
    const float WaitTimeoutSeconds = 30f;
    static readonly string[] PlayerPrefKeys = { "MasterVolume", "SoundFXVolume", "MusicVolume" };
    readonly Dictionary<string, float> _savedPlayerPrefs = new();
    float _originalTimeScale;
    float _originalCaptureDeltaTime;

    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    protected static Type T(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    protected static object Get(object target, string name)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, All | BindingFlags.DeclaredOnly);
            if (field != null) return field.GetValue(target);
            PropertyInfo property = type.GetProperty(name, All | BindingFlags.DeclaredOnly);
            if (property != null) return property.GetValue(target);
        }
        throw new MissingMemberException(target.GetType().Name, name);
    }

    protected static T Get<T>(object target, string name) => (T)Get(target, name);

    protected static void Set(object target, string name, object value)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, All | BindingFlags.DeclaredOnly);
            if (field != null) { field.SetValue(target, value); return; }
        }
        throw new MissingFieldException(target.GetType().Name, name);
    }

    protected static object Call(object target, string name, params object[] args)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            MethodInfo method = type.GetMethods(All | BindingFlags.DeclaredOnly)
                .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length);
            if (method != null) return method.Invoke(target, args);
        }
        throw new MissingMethodException(target.GetType().Name, name);
    }

    protected static Component Stage => (Component)T("StageManager").GetField("Instance").GetValue(null);
    protected static Component Player => (Component)T("PlayerScript").GetField("Instance").GetValue(null);
    protected static Component Control => (Component)T("PlayerControl").GetField("Instance").GetValue(null);
    protected static Component Manager => (Component)T("GameManager").GetField("Instance").GetValue(null);

    protected static float Elapsed => Get<float>(Stage, "_currentTime");
    protected static int Coins => Get<int>(Stage, "CoinCount");
    protected static bool LevelUpOpen => Get<bool>(Stage, "IsLevelUpOpen");

    protected static List<Component> Bosses() =>
        Object.FindObjectsByType(T("BossScript")).Cast<Component>().ToList();

    [UnitySetUp]
    public IEnumerator DriverSetUp()
    {
        _originalTimeScale = Time.timeScale;
        _originalCaptureDeltaTime = Time.captureDeltaTime;
        _savedPlayerPrefs.Clear();
        foreach (string key in PlayerPrefKeys)
            if (PlayerPrefs.HasKey(key))
                _savedPlayerPrefs[key] = PlayerPrefs.GetFloat(key);
        Time.timeScale = 1f;
        Time.captureDeltaTime = Step;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator DriverTearDown()
    {
        // Leave nothing behind for the next test, including DontDestroyOnLoad singletons.
        Scene empty = SceneManager.CreateScene("empty-" + Guid.NewGuid().ToString("N"));
        SceneManager.SetActiveScene(empty);
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene != empty && !scene.name.StartsWith("InitTestScene"))
                yield return SceneManager.UnloadSceneAsync(scene);
        }
        foreach (string name in new[] { "GameManager", "SoundFXManager", "SoundMixerManager", "ProjectilePool" })
        {
            foreach (Object found in Object.FindObjectsByType(T(name), FindObjectsInactive.Include))
                Object.Destroy(((Component)found).gameObject);
        }
        yield return null;

        foreach (string key in PlayerPrefKeys)
        {
            if (_savedPlayerPrefs.TryGetValue(key, out float value)) PlayerPrefs.SetFloat(key, value);
            else PlayerPrefs.DeleteKey(key);
        }
        PlayerPrefs.Save();
        Time.captureDeltaTime = _originalCaptureDeltaTime;
        Time.timeScale = _originalTimeScale;
    }

    protected static IEnumerator WaitUntil(Func<bool> condition, float gameSeconds, string what, float realtimeTimeoutSeconds = WaitTimeoutSeconds)
    {
        int frames = Mathf.CeilToInt(gameSeconds / Step) + 1;
        double deadline = Time.realtimeSinceStartupAsDouble + realtimeTimeoutSeconds;
        while (!condition())
        {
            Assert.Greater(frames--, 0, "Timed out waiting for " + what);
            Assert.Less(Time.realtimeSinceStartupAsDouble, deadline, "Realtime timeout waiting for " + what);
            yield return null;
        }
    }

    protected static IEnumerator RunFor(float gameSeconds, float realtimeTimeoutSeconds = WaitTimeoutSeconds)
    {
        int frames = Mathf.CeilToInt(gameSeconds / Step);
        double deadline = Time.realtimeSinceStartupAsDouble + realtimeTimeoutSeconds;
        for (int i = 0; i < frames; i++)
        {
            Assert.Less(Time.realtimeSinceStartupAsDouble, deadline, "Realtime timeout during RunFor(" + gameSeconds + ")");
            yield return null;
        }
    }

    protected static Button FindButton(string persistentMethod)
    {
        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include))
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentMethodName(i) == persistentMethod)
                    return button;
        Assert.Fail("No button calls " + persistentMethod);
        return null;
    }

    protected static IEnumerator LoadSelectScreen()
    {
        yield return SceneManager.LoadSceneAsync("SelectScreen");
        yield return null;
    }

    protected static IEnumerator WaitForRun()
    {
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == "GameScene" && Stage != null && Player != null, 5f, "GameScene");
        yield return null;   // let Start() run
        yield return null;
    }

    protected static IEnumerator StartRun(string selectMethod = "SelectYeomRock")
    {
        yield return LoadSelectScreen();
        FindButton(selectMethod).onClick.Invoke();
        yield return WaitForRun();
    }

    // Aim and movement are normally overwritten from the mouse every frame.
    protected static void TakeOverInput()
    {
        ((Behaviour)Control).enabled = false;
        Set(Control, "PlayerMovement", Vector2.zero);
        Set(Control, "PlayerLineOfSight", Vector2.right);
    }

    protected static void HealPlayer() => Call(Player, "HealHP", 100000f, false);

    protected static Component SpawnEnemyAt(string enemyAsset, Vector2 position)
    {
        var list = (IEnumerable)Get(Manager, "EnemyList");
        Object data = list.Cast<Object>().First(e => e.name == enemyAsset);
        var enemy = Object.Instantiate((GameObject)Get(Manager, "EnemyPrefab"), position, Quaternion.identity);
        Component script = enemy.GetComponent(T("EnemyScript"));
        Call(script, "InitializeWithSO", data);
        return script;
    }

    protected static void Kill(Component enemy) =>
        Call(enemy, "TakeDamage", 1000000f, 0f, false, "test-kill", 0f);
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.TestTools;

public class AuditMediumNonBalanceTests
{
    private GameObject _hostGo;
    private readonly List<GameObject> _createdObjects = new();
    private float _savedTimeScale;
    private bool _savedCursorVisible;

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

    private static void SetField(object target, string fieldName, object value)
    {
        FieldInfo fi = FindField(target, fieldName);
        Assert.IsNotNull(fi, $"Field {fieldName} not found on {target.GetType().Name}");
        fi.SetValue(target, value);
    }

    private static object GetStaticField(Type type, string fieldName)
    {
        FieldInfo fi = type.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        if (fi != null)
            return fi.GetValue(null);
        PropertyInfo pi = type.GetProperty(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(pi, $"Static field/property {fieldName} not found on {type.Name}");
        return pi.GetValue(null);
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

    private static MethodInfo FindMethod(object target, string methodName, Type[] argTypes = null)
    {
        Type t = target.GetType();
        while (t != null)
        {
            MethodInfo mi = argTypes == null
                ? t.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                : t.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, argTypes, null);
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

    private (Component stage, Component player, GameObject levelUpUI, GameObject boxUI, GameObject pauseScreen, GameObject darkScreen) CreateStageFixture()
    {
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

        Component control = _hostGo.AddComponent(controlType);
        SetStaticField(controlType, "Instance", control);
        SetField(control, "PauseMenu", new UnityEvent());

        Component stage = _hostGo.AddComponent(stageType);
        SetStaticField(stageType, "Instance", stage);
        SetField(stage, "onEnemyKilled", new UnityEvent());
        SetField(stage, "_currentPlayer", player);

        GameObject levelUpUI = MakeGO("LevelUpUI");
        levelUpUI.SetActive(false);
        GameObject boxUI = MakeGO("BoxUI");
        boxUI.SetActive(false);
        GameObject pauseScreen = MakeGO("PauseScreen");
        pauseScreen.SetActive(false);
        GameObject darkScreen = MakeGO("DarkScreen");
        darkScreen.SetActive(false);
        GameObject charInfoUI = MakeGO("CharInfoUI");
        charInfoUI.SetActive(false);

        SetField(stage, "_levelUPUI", levelUpUI);
        SetField(stage, "_BoxItemUI", boxUI);
        SetField(stage, "_pauseScreen", pauseScreen);
        SetField(stage, "_darkScreen", darkScreen);
        SetField(stage, "_CharacterInfoUI", charInfoUI);

        return (stage, player, levelUpUI, boxUI, pauseScreen, darkScreen);
    }

    [SetUp]
    public void SetUp()
    {
        _savedTimeScale = Time.timeScale;
        _savedCursorVisible = Cursor.visible;
        _hostGo = MakeGO("AuditMedTestHost");
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = _savedTimeScale;
        Cursor.visible = _savedCursorVisible;
        foreach (GameObject go in _createdObjects)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _createdObjects.Clear();
    }

    // --- M1 ---

    [Test]
    public void M1_ChaseState_WhenStunnedInRangedAttackRange_StaysFrozenAndDoesNotAttack()
    {
        CreateStageFixture();

        GameObject enemyGo = MakeGO("RangedEnemy");
        enemyGo.transform.position = new Vector3(1f, 0f, 0f);

        Type enemyType = GetGameType("EnemyScript");
        Type fsmType = GetGameType("EnemyFSM");
        Component enemy = enemyGo.AddComponent(enemyType);
        Component fsm = enemyGo.AddComponent(fsmType);

        // Wire minimal fields for ChaseState and AttackState
        SetField(enemy, "_rangedAttackDistance", 10f);
        SetField(enemy, "_rangedAttackCooltime", 1f);
        SetField(enemy, "_playerPosition", Vector2.zero);
        SetField(enemy, "IsStunned", true);
        SetField(enemy, "FreezePosition", new Vector2(5f, 5f));

        object chaseState = Activator.CreateInstance(GetGameType("ChaseState"), fsm, enemy);
        object attackState = Activator.CreateInstance(GetGameType("AttackState"), fsm, enemy);
        SetField(fsm, "ChaseState", chaseState);
        SetField(fsm, "AttackState", attackState);
        SetField(fsm, "currentState", chaseState);

        CallMethod(chaseState, "UpdateState");

        Assert.AreSame(chaseState, GetField(fsm, "currentState"),
            "Stunned ranged enemy within attack range must stay in ChaseState and not transition to AttackState.");
        Assert.AreEqual(new Vector2(5f, 5f), (Vector2)enemyGo.transform.position,
            "Stunned ranged enemy must remain pinned to FreezePosition.");
    }

    // --- M5 ---

    [Test]
    public void M5_EnemyScript_TracksAndStopsCombatCoroutines_AndBossCallsStopBeforeFade()
    {
        string enemySrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/EnemyScripts/EnemyBehaviourScripts/EnemyScript.cs"));
        string bossSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/EnemyScripts/EnemyBehaviourScripts/BossScript.cs"));

        Type enemyType = GetGameType("EnemyScript");
        Assert.IsNotNull(enemyType.GetField("_launchCoroutine", BindingFlags.Instance | BindingFlags.NonPublic),
            "EnemyScript must track _launchCoroutine.");
        Assert.IsNotNull(enemyType.GetField("_stunCoroutine", BindingFlags.Instance | BindingFlags.NonPublic),
            "EnemyScript must track _stunCoroutine.");
        Assert.IsNotNull(enemyType.GetField("_hitAnimationCoroutine", BindingFlags.Instance | BindingFlags.NonPublic),
            "EnemyScript must track _hitAnimationCoroutine.");

        StringAssert.Contains("StopActiveCombatCoroutines()", enemySrc,
            "EnemyScript must stop active combat coroutines before death fade.");
        StringAssert.Contains("StopActiveCombatCoroutines()", bossSrc,
            "BossScript must stop active combat coroutines before death fade.");
    }

    [Test]
    public void M5_EnemyScript_HitAnimation_DoesNotResetColorWhenDying_AndGuardsDeadCombatCoroutines()
    {
        var (stage, _, _, _, _, _) = CreateStageFixture();
        Type poolType = GetGameType("SimplePool");
        GameObject hitPrefab = MakeGO("HitFxPrefab");
        GameObject hitParent = MakeGO("HitFxParent");
        SetField(stage, "_enemyHitAnimationPool", Activator.CreateInstance(poolType, hitPrefab, hitParent.transform, 0, 0, null, false));
        SetStaticField(GetGameType("SoundFXManager"), "Instance", null);

        GameObject enemyGo = MakeGO("DyingEnemy");
        SpriteRenderer sr = enemyGo.AddComponent<SpriteRenderer>();
        sr.color = Color.white;
        Component enemy = enemyGo.AddComponent(GetGameType("EnemyScript"));
        SetField(enemy, "SpriteRenderer", sr);

        // Start HitAnimation coroutine and advance to HitFlashWait
        IEnumerator hitRoutine = (IEnumerator)CallMethod(enemy, "HitAnimation");
        Assert.IsTrue(hitRoutine.MoveNext(), "HitAnimation should yield HitFlashWait.");
        Assert.AreEqual(Color.red, sr.color, "HitAnimation should flash enemy red.");

        // Enemy dies during the flash wait and starts fading
        Color fadedColor = new Color(1f, 0f, 0f, 0.25f);
        sr.color = fadedColor;
        SetField(enemy, "_isDying", true);

        // Even if HitAnimation resumed after death, it must not snap color back to opaque white
        Assert.IsFalse(hitRoutine.MoveNext());
        Assert.AreEqual(fadedColor, sr.color, "HitAnimation must not overwrite dying enemy fade color with opaque white.");
        Assert.IsNull(GetField(enemy, "_hitAnimationCoroutine"));

        // Dead enemies must not start new Launch or Stun coroutines
        CallMethod(enemy, "Launch", new Vector2(5f, 0f));
        CallMethod(enemy, "StunEnemy", 1f);
        Assert.IsNull(GetField(enemy, "_launchCoroutine"), "Dying enemy must not start LaunchCoroutine.");
        Assert.IsNull(GetField(enemy, "_stunCoroutine"), "Dying enemy must not start StunCoroutine.");

        // Shorter stun must not overwrite a longer active stun's end time
        SetField(enemy, "_isDying", false);
        SetField(enemy, "IsStunned", true);
        float longerEnd = Time.time + 5f;
        SetField(enemy, "_stunEndTime", longerEnd);
        CallMethod(enemy, "StunEnemy", 0.2f);
        Assert.AreEqual(longerEnd, (float)GetField(enemy, "_stunEndTime"), 0.001f,
            "Shorter stun must not shorten an active longer stun.");
        Assert.IsNull(GetField(enemy, "_stunCoroutine"),
            "Shorter stun must not replace an active longer stun coroutine.");

        // StopActiveCombatCoroutines clears _stunEndTime
        CallMethod(enemy, "StopActiveCombatCoroutines");
        Assert.AreEqual(0f, (float)GetField(enemy, "_stunEndTime"),
            "StopActiveCombatCoroutines must reset _stunEndTime.");
    }

    // --- M6 ---

    [Test]
    public void M6_SimplePool_Get_SkipsDestroyedEntries_AndReclaimsCapacity()
    {
        Type poolType = GetGameType("SimplePool");
        GameObject prefab = MakeGO("PoolPrefab");
        GameObject parent = MakeGO("PoolParent");

        // Prewarm 2, maxTotal 2
        object pool = Activator.CreateInstance(poolType, prefab, parent.transform, 2, 2, null, false);

        // Grab both objects, destroy one externally while in pool
        GameObject first = (GameObject)CallMethod(pool, "Get");
        GameObject second = (GameObject)CallMethod(pool, "Get");
        _createdObjects.Add(first);
        _createdObjects.Add(second);

        Component pooledFirst = first.GetComponent(GetGameType("PooledObject"));
        Component pooledSecond = second.GetComponent(GetGameType("PooledObject"));
        CallMethod(pool, "Release", pooledFirst);
        CallMethod(pool, "Release", pooledSecond);

        // Destroy the top-of-stack (second) externally
        UnityEngine.Object.DestroyImmediate(second);

        GameObject retrieved = null;
        Assert.DoesNotThrow(() => retrieved = (GameObject)CallMethod(pool, "Get"));
        Assert.IsNotNull(retrieved, "SimplePool.Get() must skip destroyed entries and return the next valid pooled object.");
        Assert.AreSame(first, retrieved);

        // Now pool is empty and _totalCreated should have been decremented to 1 (< maxTotal 2),
        // so Get() should create a replacement instead of returning null.
        GameObject replacement = (GameObject)CallMethod(pool, "Get");
        Assert.IsNotNull(replacement, "SimplePool.Get() must reclaim capacity after skipping a destroyed entry.");
        _createdObjects.Add(replacement);
    }

    [Test]
    public void M6_ItemBehaviour_DestroyProjectilePaths_DoNotThrowWhenControllerIsNull()
    {
        Type behaviourType = GetGameType("ItemBehaviour");
        GameObject projGo = MakeGO("OrphanProj");
        Component proj = projGo.AddComponent(behaviourType);
        SetField(proj, "_controller", null);

        // EditMode Destroy() logs an error instead of throwing NullReferenceException.
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
        Assert.DoesNotThrow(() => CallMethod(proj, "DestroyProjectileImmediately"),
            "DestroyProjectileImmediately must null-guard _controller.");

        GameObject proj2Go = MakeGO("OrphanProj2");
        Component proj2 = proj2Go.AddComponent(behaviourType);
        SetField(proj2, "_controller", null);
        IEnumerator routine = (IEnumerator)CallMethod(proj2, "DestroyProjectile", 0.5f);
        Assert.IsTrue(routine.MoveNext());

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
        Assert.DoesNotThrow(() => routine.MoveNext(),
            "DestroyProjectile coroutine must null-guard _controller.");
    }

    // --- M7 ---

    [Test]
    public void M7_SoundMixerManager_CallsPlayerPrefsSaveOnVolumeChange()
    {
        string mixerSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/GameManagers/SoundMixerManager.cs"));
        StringAssert.Contains("PlayerPrefs.Save()", mixerSrc,
            "SoundMixerManager must call PlayerPrefs.Save() on volume changes for WebGL persistence.");
    }

    [Test]
    public void M7_SoundFXManager_ThrottlesDuplicateHitSFX_AndNeverDropsPrioritySFX()
    {
        Type sfxType = GetGameType("SoundFXManager");
        MethodInfo throttledMethod = sfxType.GetMethod("PlaySoundFXClipThrottled", BindingFlags.Instance | BindingFlags.Public);
        Assert.IsNotNull(throttledMethod, "SoundFXManager must expose PlaySoundFXClipThrottled.");

        GameObject sfxGo = MakeGO("SFXManager");
        Component sfx = sfxGo.AddComponent(sfxType);
        GameObject sourcePrefabGo = MakeGO("AudioSourcePrefab");
        AudioSource sourcePrefab = sourcePrefabGo.AddComponent<AudioSource>();
        SetField(sfx, "soundFXObject", sourcePrefab);

        // Build pool
        CallMethod(sfx, "CreateSoundClipPool");

        AudioClip hitClip = AudioClip.Create("HitClip", 4410, 1, 44100, false);
        AudioClip levelUpClip = AudioClip.Create("LevelUpClip", 4410, 1, 44100, false);
        AudioClip playerHitClip = AudioClip.Create("PlayerHitClip", 4410, 1, 44100, false);
        AudioClip bossClip = AudioClip.Create("BossClip", 4410, 1, 44100, false);

        var freeSources = (ICollection)GetField(sfx, "_freeSources");
        int initialFree = freeSources.Count;
        Assert.AreEqual(200, initialFree);

        // Simulate 150 AoE hit SFX calls in the same frame
        for (int i = 0; i < 150; i++)
        {
            throttledMethod.Invoke(sfx, new object[] { hitClip, sfxGo.transform, 0.3f, 0.05f });
        }

        // Only 1 hit clip should have been consumed within the throttle window
        Assert.AreEqual(initialFree - 1, freeSources.Count,
            "Throttled duplicate hit SFX must not saturate the 200-source pool in a single frame.");

        // Priority SFX (player-hit, level-up, boss) must never be dropped even right after hit SFX
        CallMethod(sfx, "PlayPrioritySoundFXClip", playerHitClip, sfxGo.transform, 1f);
        CallMethod(sfx, "PlayPrioritySoundFXClip", levelUpClip, sfxGo.transform, 1f);
        CallMethod(sfx, "PlayPrioritySoundFXClip", bossClip, sfxGo.transform, 1f);

        Assert.AreEqual(initialFree - 4, freeSources.Count,
            "Priority SFX (player-hit, level-up, boss) must never be dropped by hit SFX throttling.");

        UnityEngine.Object.DestroyImmediate(hitClip);
        UnityEngine.Object.DestroyImmediate(levelUpClip);
        UnityEngine.Object.DestroyImmediate(playerHitClip);
        UnityEngine.Object.DestroyImmediate(bossClip);
    }

    [Test]
    public void M7_SoundFXManager_BossHitPlaysImmediatelyAfterOrdinaryEnemyHitWithSameClip()
    {
        var (stage, _, _, _, _, _) = CreateStageFixture();
        Type poolType = GetGameType("SimplePool");
        GameObject hitPrefab = MakeGO("HitFxPrefabBossTest");
        GameObject hitParent = MakeGO("HitFxParentBossTest");
        SetField(stage, "_enemyHitAnimationPool", Activator.CreateInstance(poolType, hitPrefab, hitParent.transform, 0, 0, null, false));

        Type sfxType = GetGameType("SoundFXManager");
        GameObject sfxGo = MakeGO("SFXManagerBoss");
        Component sfx = sfxGo.AddComponent(sfxType);
        AudioSource sourcePrefab = MakeGO("AudioSourcePrefabBoss").AddComponent<AudioSource>();
        SetField(sfx, "soundFXObject", sourcePrefab);
        SetStaticField(sfxType, "Instance", sfx);
        CallMethod(sfx, "CreateSoundClipPool");

        AudioClip sharedHitClip = AudioClip.Create("SharedHitClip", 4410, 1, 44100, false);

        GameObject enemyGo = MakeGO("OrdinaryEnemy");
        SpriteRenderer enemySr = enemyGo.AddComponent<SpriteRenderer>();
        Component enemy = enemyGo.AddComponent(GetGameType("EnemyScript"));
        SetField(enemy, "SpriteRenderer", enemySr);
        SetField(enemy, "_damageSoundClip", sharedHitClip);

        GameObject bossGo = MakeGO("BossEnemy");
        SpriteRenderer bossSr = bossGo.AddComponent<SpriteRenderer>();
        Component boss = bossGo.AddComponent(GetGameType("BossScript"));
        SetField(boss, "SpriteRenderer", bossSr);
        SetField(boss, "_damageSoundClip", sharedHitClip);

        var freeSources = (ICollection)GetField(sfx, "_freeSources");
        int initialFree = freeSources.Count;
        Assert.AreEqual(200, initialFree);

        // Ordinary enemy hit plays once (throttles subsequent ordinary hits with the same clip)
        IEnumerator enemyHit1 = (IEnumerator)CallMethod(enemy, "HitAnimation");
        enemyHit1.MoveNext();
        IEnumerator enemyHit2 = (IEnumerator)CallMethod(enemy, "HitAnimation");
        enemyHit2.MoveNext();
        Assert.AreEqual(initialFree - 1, freeSources.Count,
            "Second ordinary enemy hit with the same clip should be throttled.");

        // Boss hit immediately afterward using the SAME clip must bypass throttling and play
        IEnumerator bossHit = (IEnumerator)CallMethod(boss, "HitAnimation");
        bossHit.MoveNext();
        Assert.AreEqual(initialFree - 2, freeSources.Count,
            "Boss hit must not be suppressed by ordinary enemy hit throttling even when sharing the same clip.");

        UnityEngine.Object.DestroyImmediate(sharedHitClip);
    }

    [Test]
    public void M7_SoundFXManager_NonPrioritySaturation_NeverDropsPrioritySFX()
    {
        Type sfxType = GetGameType("SoundFXManager");
        GameObject sfxGo = MakeGO("SFXManagerSat");
        Component sfx = sfxGo.AddComponent(sfxType);
        AudioSource sourcePrefab = MakeGO("AudioSourcePrefabSat").AddComponent<AudioSource>();
        SetField(sfx, "soundFXObject", sourcePrefab);
        CallMethod(sfx, "CreateSoundClipPool");

        AudioClip pickupClip = AudioClip.Create("PickupClip", 4410, 1, 44100, false);
        AudioClip playerHitClip = AudioClip.Create("PlayerHitClipSat", 4410, 1, 44100, false);
        AudioClip levelUpClip = AudioClip.Create("LevelUpClipSat", 4410, 1, 44100, false);
        AudioClip bossClip = AudioClip.Create("BossClipSat", 4410, 1, 44100, false);

        var freeSources = (ICollection)GetField(sfx, "_freeSources");
        Assert.AreEqual(200, freeSources.Count);

        // Exhaust pool with unthrottled non-priority calls (e.g. XP pickups / weapon shots)
        for (int i = 0; i < 220; i++)
            CallMethod(sfx, "PlaySoundFXClip", pickupClip, sfxGo.transform, 0.2f);

        Assert.AreEqual(8, freeSources.Count,
            "Unthrottled non-priority SFX must leave the 8 reserved priority slots intact.");

        // Priority SFX must still play from the reserved slots
        CallMethod(sfx, "PlayPrioritySoundFXClip", playerHitClip, sfxGo.transform, 1f);
        CallMethod(sfx, "PlayPrioritySoundFXClip", levelUpClip, sfxGo.transform, 1f);
        CallMethod(sfx, "PlayPrioritySoundFXClip", bossClip, sfxGo.transform, 1f);

        Assert.AreEqual(5, freeSources.Count,
            "Player-hit, level-up, and boss priority SFX must all play even when non-priority calls saturate the pool.");

        UnityEngine.Object.DestroyImmediate(pickupClip);
        UnityEngine.Object.DestroyImmediate(playerHitClip);
        UnityEngine.Object.DestroyImmediate(levelUpClip);
        UnityEngine.Object.DestroyImmediate(bossClip);
    }

    [Test]
    public void M7_SoundFXManager_PriorityPoolExhaustion_StealsOldestNonPriorityVoiceAndNeverDrops()
    {
        Type sfxType = GetGameType("SoundFXManager");
        GameObject sfxGo = MakeGO("SFXManagerSteal");
        Component sfx = sfxGo.AddComponent(sfxType);
        AudioSource sourcePrefab = MakeGO("AudioSourcePrefabSteal").AddComponent<AudioSource>();
        SetField(sfx, "soundFXObject", sourcePrefab);
        CallMethod(sfx, "CreateSoundClipPool");

        AudioClip pickupClip = AudioClip.Create("PickupClipSteal", 4410, 1, 44100, false);
        AudioClip bossHitClip = AudioClip.Create("BossHitClipSteal", 4410, 1, 44100, false);
        AudioClip playerHitClip = AudioClip.Create("PlayerHitClipSteal", 4410, 1, 44100, false);
        AudioClip levelUpClip = AudioClip.Create("LevelUpClipSteal", 4410, 1, 44100, false);

        var freeSources = (ICollection)GetField(sfx, "_freeSources");
        var poolList = (List<AudioSource>)GetField(sfx, "_soundClipPool");
        Assert.AreEqual(200, freeSources.Count);

        // Fill all 192 non-reserved slots
        for (int i = 0; i < 200; i++)
            CallMethod(sfx, "PlaySoundFXClip", pickupClip, sfxGo.transform, 0.2f);
        Assert.AreEqual(8, freeSources.Count);

        // Exhaust all 8 reserved slots with repeated boss hits
        for (int i = 0; i < 8; i++)
            CallMethod(sfx, "PlayPrioritySoundFXClip", bossHitClip, sfxGo.transform, 0.3f);
        Assert.AreEqual(0, freeSources.Count);

        // Extra boss hit, player hit, and level-up must still play by stealing oldest active non-priority voices
        CallMethod(sfx, "PlayPrioritySoundFXClip", bossHitClip, sfxGo.transform, 0.3f);
        CallMethod(sfx, "PlayPrioritySoundFXClip", playerHitClip, sfxGo.transform, 1f);
        CallMethod(sfx, "PlayPrioritySoundFXClip", levelUpClip, sfxGo.transform, 1f);

        bool foundPlayerHit = false;
        bool foundLevelUp = false;
        int bossHitCount = 0;
        foreach (AudioSource src in poolList)
        {
            if (src != null && src.gameObject.activeSelf && src.clip == playerHitClip)
                foundPlayerHit = true;
            if (src != null && src.gameObject.activeSelf && src.clip == levelUpClip)
                foundLevelUp = true;
            if (src != null && src.gameObject.activeSelf && src.clip == bossHitClip)
                bossHitCount++;
        }

        Assert.IsTrue(foundPlayerHit, "Player-hit SFX must still be assigned and active when all 200 pool slots are exhausted.");
        Assert.IsTrue(foundLevelUp, "Level-up SFX must still be assigned and active when all 200 pool slots are exhausted.");
        Assert.AreEqual(9, bossHitCount, "All 9 boss hits must remain active because non-priority voices were stolen first.");

        UnityEngine.Object.DestroyImmediate(pickupClip);
        UnityEngine.Object.DestroyImmediate(bossHitClip);
        UnityEngine.Object.DestroyImmediate(playerHitClip);
        UnityEngine.Object.DestroyImmediate(levelUpClip);
    }

    [Test]
    public void M7_SoundFXManager_HasGestureBGMResumeFallback()
    {
        Type sfxType = GetGameType("SoundFXManager");
        MethodInfo resumeMethod = sfxType.GetMethod("TryResumeBackgroundMusic", BindingFlags.Instance | BindingFlags.Public);
        Assert.IsNotNull(resumeMethod, "SoundFXManager must expose TryResumeBackgroundMusic for WebGL autoplay unlock.");
    }

    // --- M8 ---

    [Test]
    public void M8_StageManager_AutoPause_PausesOnlyDuringActiveGameplay()
    {
        var (stage, player, levelUpUI, boxUI, pauseScreen, darkScreen) = CreateStageFixture();
        MethodInfo autoPause = FindMethod(stage, "AutoPauseIfActiveGameplay");
        Assert.IsNotNull(autoPause, "StageManager must have AutoPauseIfActiveGameplay.");

        // Active gameplay -> pauses
        autoPause.Invoke(stage, null);
        Assert.AreEqual(0f, Time.timeScale, "Focus loss during active gameplay must pause.");
        Assert.IsTrue((bool)GetField(stage, "_gamePaused"));
        Assert.IsTrue(pauseScreen.activeSelf);
        Assert.IsTrue(darkScreen.activeSelf);

        // Reset to active gameplay
        Time.timeScale = 1f;
        SetField(stage, "_gamePaused", false);
        SetField(stage, "_pauseEvent", false);
        SetField(player, "IsPaused", false);
        pauseScreen.SetActive(false);
        darkScreen.SetActive(false);

        // Level-Up modal open -> must NOT override
        levelUpUI.SetActive(true);
        SetField(stage, "_pauseEvent", true);
        autoPause.Invoke(stage, null);
        Assert.IsFalse(pauseScreen.activeSelf, "AutoPause must not open pause screen over Level-Up UI.");

        // FieldBox modal open (tested independently with _pauseEvent == false) -> must NOT override
        levelUpUI.SetActive(false);
        SetField(stage, "_pauseEvent", false);
        boxUI.SetActive(true);
        autoPause.Invoke(stage, null);
        Assert.IsFalse(pauseScreen.activeSelf, "AutoPause must not open pause screen over FieldBox UI.");

        // GameOver (tested independently with _pauseEvent == false) -> must NOT override
        boxUI.SetActive(false);
        SetField(stage, "_pauseEvent", false);
        SetField(stage, "_isGameOver", true);
        autoPause.Invoke(stage, null);
        Assert.IsFalse(pauseScreen.activeSelf, "AutoPause must not open pause screen after Game Over.");

        // Dead player -> must NOT override
        SetField(stage, "_isGameOver", false);
        SetField(stage, "_pauseEvent", false);
        SetField(player, "IsDead", true);
        autoPause.Invoke(stage, null);
        Assert.IsFalse(pauseScreen.activeSelf, "AutoPause must not open pause screen when player is dead.");
    }

    // --- L2 ---

    [Test]
    public void L2_PlayerScript_StaminaReplenish_TriggersRedlineWhenReleasingShiftAtZero()
    {
        var (_, player, _, _, _, _) = CreateStageFixture();

        // Setup UIStaminaBar stub so StartRedline / UpdateStamina don't NRE
        Type staminaBarType = GetGameType("UIStaminaBar");
        GameObject barGo = MakeGO("StaminaBarStub");
        Component bar = barGo.AddComponent(staminaBarType);
        GameObject imgGo = MakeGO("StaminaBarImage");
        var img = imgGo.AddComponent<UnityEngine.UI.Image>();
        SetField(bar, "_baseBar", img);
        var slider = barGo.AddComponent<UnityEngine.UI.Slider>();
        SetField(bar, "_staminaSlider", slider);
        SetStaticField(staminaBarType, "Instance", bar);

        // Player just released Shift on the exact frame stamina hit 0
        SetField(GetStaticField(GetGameType("PlayerControl"), "Instance"), "IsDashing", false);
        SetField(player, "_currentStamina", 0f);
        SetField(player, "_currentMaxStamina", 100f);
        SetField(player, "_staminaReplenishRate", 20f);
        SetField(player, "_redlineCharging", false);

        CallMethod(player, "StaminaReplenish");

        Assert.IsTrue((bool)GetField(player, "_redlineCharging"),
            "Releasing Shift on the exact frame stamina hits <= 0 must trigger the 1.5s redline lockout.");
    }

    // --- L3 ---

    [Test]
    public void L3_Singletons_ClearInstanceOnDestroy()
    {
        string[] singletonTypes =
        {
            "GameManager",
            "SoundFXManager",
            "SoundMixerManager",
            "BuffUIScript",
            "CharacterInfoUIScript",
            "ExperienceBar",
            "HPBar",
            "ItemSlotScript",
            "UIHPBar",
            "UIShieldBar",
            "UIStaminaBar"
        };

        foreach (string typeName in singletonTypes)
        {
            Type t = GetGameType(typeName);
            GameObject go = new GameObject($"SingletonTest_{typeName}");
            Component c = go.AddComponent(t);
            SetStaticField(t, "Instance", c);

            CallMethod(c, "OnDestroy");
            UnityEngine.Object.DestroyImmediate(go);

            object after = GetStaticField(t, "Instance");
            Assert.IsTrue(after == null || object.ReferenceEquals(after, null),
                $"{typeName}.Instance must be cleared to null in OnDestroy().");
        }
    }

    [Test]
    public void L3_StageManager_OnDestroy_ResetsTimeScaleAndCursor()
    {
        var (stage, _, _, _, _, _) = CreateStageFixture();
        Time.timeScale = 0f;
        Cursor.visible = false;

        CallMethod(stage, "OnDestroy");

        Assert.AreEqual(1f, Time.timeScale, "StageManager.OnDestroy must reset Time.timeScale to 1.");
        Assert.IsTrue(Cursor.visible, "StageManager.OnDestroy must reset Cursor.visible to true.");
        Assert.IsNull(GetStaticField(GetGameType("StageManager"), "Instance"),
            "StageManager.OnDestroy must clear Instance.");
    }

    [Test]
    public void L3_SoundFXManager_PlayBackgroundMusic_NullGuardsGameManager()
    {
        Type gmType = GetGameType("GameManager");
        Type sfxType = GetGameType("SoundFXManager");
        SetStaticField(gmType, "Instance", null);

        GameObject sfxGo = MakeGO("SFX_NoGM");
        Component sfx = sfxGo.AddComponent(sfxType);
        AudioSource bgm = sfxGo.AddComponent<AudioSource>();
        AudioSource srcPrefab = MakeGO("SrcPrefab").AddComponent<AudioSource>();
        SetField(sfx, "_backgroundAudio", bgm);
        SetField(sfx, "soundFXObject", srcPrefab);

        AudioClip clip = AudioClip.Create("GameBGM", 4410, 1, 44100, false);
        SetField(sfx, "_gameSceneBackgroundMusics", new List<AudioClip> { clip });

        Assert.DoesNotThrow(() => CallMethod(sfx, "PlayBackgroundMusic", "GameScene"),
            "SoundFXManager.PlayBackgroundMusic must not throw when GameManager.Instance is null.");

        UnityEngine.Object.DestroyImmediate(clip);
    }

    [Test]
    public void L3_PimanController_And_HPBar_RemoveListenersOnDestroy()
    {
        string pimanSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/CharacterScripts/CharacterItemSkillScripts/ItemScripts/ItemControllers/PimanController.cs"));
        string hpBarSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UIScript/HPBar.cs"));

        StringAssert.Contains("RemoveListener", pimanSrc, "PimanController must remove its listener in OnDestroy().");
        StringAssert.Contains("RemoveListener", hpBarSrc, "HPBar must remove its listener in OnDestroy().");
    }
}

using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public class DevShortcutTests : GameDriver
{
    Keyboard _keyboard;
    InputSettings.BackgroundBehavior _background;
    InputSettings.EditorInputBehaviorInPlayMode _editorBehavior;

    [SetUp]
    public void AddKeyboard()
    {
        // headless runs have no focus, which would otherwise drop the key events
        _background = InputSystem.settings.backgroundBehavior;
        _editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        _keyboard = InputSystem.AddDevice<Keyboard>();
    }

    [TearDown]
    public void RemoveKeyboard()
    {
        InputSystem.RemoveDevice(_keyboard);
        InputSystem.settings.backgroundBehavior = _background;
        InputSystem.settings.editorInputBehaviorInPlayMode = _editorBehavior;
    }

    IEnumerator Press(Key key)
    {
        _keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
        yield return null;
    }

    [UnityTest]
    public IEnumerator F1F2F3_JumpToEachBossWave_AndSpawnOnlyThatBoss()
    {
        var keys = new[] { Key.F1, Key.F2, Key.F3 };
        var names = new[] { "Boss3", "Boss4", "Boss5" };
        yield return StartRun();
        TakeOverInput();
        ((Behaviour)Get(Player, "_basicWeapon")).enabled = false;

        for (int i = 0; i < 3; i++)
        {
            yield return Press(keys[i]);
            float milestone = 300f * (i + 1);
            Assert.That(Elapsed, Is.InRange(milestone - 5f, milestone - 4f), keys[i] + " did not jump");

            yield return WaitUntil(() => { HealPlayer(); return Bosses().Count > 0; }, 7f, names[i]);
            yield return RunFor(1f);
            Component boss = Bosses().Single();
            Assert.AreEqual(names[i], Get<Object>(boss, "_enemyData").name);
            Object.Destroy(boss.gameObject);
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator JumpingAheadSkipsEarlierBosses_CatchesUpBuffs_AndNeverGoesBack()
    {
        yield return StartRun();
        TakeOverInput();

        yield return Press(Key.F2);
        yield return RunFor(3f);
        HealPlayer();
        Assert.IsEmpty(Bosses(), "The skipped 5:00 boss must not appear");
        Assert.AreEqual(600f, Get<float>(Stage, "_nextBuffTime"), "The 2/4/6/8 min enemy buffs should have been applied");

        float before = Elapsed;
        yield return Press(Key.F1);
        Assert.GreaterOrEqual(Elapsed, before, "The shortcut went back in time");
    }

    [UnityTest]
    public IEnumerator F4_TogglesInvulnerability()
    {
        yield return StartRun();
        float maxHP = Get<float>(Player, "CurrentCharacterMaxHP");

        yield return Press(Key.F4);
        Call(Player, "TakeHit", 100000f);
        yield return null;
        Assert.AreEqual(maxHP, Get<float>(Player, "_characterCurrentHP"));

        yield return Press(Key.F4);
        Call(Player, "TakeHit", 1f);
        yield return null;
        Assert.Less(Get<float>(Player, "_characterCurrentHP"), maxHP);
    }

    [UnityTest]
    public IEnumerator F5_OpensOneLevelUp()
    {
        yield return StartRun();
        yield return Press(Key.F5);
        Assert.IsTrue(LevelUpOpen);
        Assert.AreEqual(2, Get<int>(Player, "_level"));

        yield return Press(Key.F5);
        Assert.AreEqual(2, Get<int>(Player, "_level"), "F5 must be ignored while the window is open");
    }
}

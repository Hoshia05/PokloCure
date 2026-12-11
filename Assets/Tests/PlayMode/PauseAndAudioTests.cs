using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class PauseAndAudioTests : GameDriver
{
    [UnityTest]
    public IEnumerator Pause_FreezesTheStageClock_AndResumeContinues()
    {
        yield return StartRun();
        var pause = Get<UnityEvent>(Control, "PauseMenu");
        yield return RunFor(1f);

        pause.Invoke();
        float frozen = Elapsed;
        for (int i = 0; i < 20; i++) yield return null;
        Assert.AreEqual(0f, Time.timeScale);
        Assert.AreEqual(frozen, Elapsed, 0.001f);
        Assert.IsTrue(Get<GameObject>(Stage, "_pauseScreen").activeSelf);

        FindButton("ResumeButton").onClick.Invoke();
        yield return RunFor(1f);
        Assert.IsFalse(Get<GameObject>(Stage, "_pauseScreen").activeSelf);
        Assert.AreEqual(1f, Time.timeScale);
        Assert.Greater(Elapsed, frozen + 0.5f);
    }

    [UnityTest]
    public IEnumerator VolumeSettings_SurviveARestart()
    {
        yield return LoadSelectScreen();
        Object mixer = Object.FindAnyObjectByType(T("SoundMixerManager"));
        Call(mixer, "SetMasterVolume", 0.5f);
        Call(mixer, "SetMusicVolume", 0.25f);
        Call(mixer, "SetSoundFXVolume", 0.75f);

        // a fresh manager with the mixer reset to full, as after relaunching the game
        var audioMixer = Get<UnityEngine.Audio.AudioMixer>(mixer, "_audioMixer");
        foreach (string key in new[] { "MasterVolume", "SoundFXVolume", "MusicVolume" }) audioMixer.SetFloat(key, 0f);
        Object.Destroy(((Component)mixer).gameObject);
        yield return null;
        yield return LoadSelectScreen();
        yield return null;

        mixer = Object.FindAnyObjectByType(T("SoundMixerManager"));
        Assert.AreEqual(0.5f, (float)Call(mixer, "GetMasterVolume"), 0.01f);
        Assert.AreEqual(0.25f, (float)Call(mixer, "GetMusicVolume"), 0.01f);
        Assert.AreEqual(0.75f, (float)Call(mixer, "GetSoundFXVolume"), 0.01f);
    }
}

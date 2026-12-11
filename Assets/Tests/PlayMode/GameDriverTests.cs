using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class GameDriverTests : GameDriver
{
    sealed class SubjectDriver : GameDriver
    {
        public static IEnumerator RunWaitUntilTimeout(float realtimeTimeoutSeconds) =>
            WaitUntil(() => false, 10000f, "never", realtimeTimeoutSeconds);

        public static IEnumerator RunForTimeout(float realtimeTimeoutSeconds) =>
            RunFor(10000f, realtimeTimeoutSeconds);
    }

    [UnityTest]
    public IEnumerator DriverTearDown_RestoresPlayerPrefsValuesAndKeyAbsence()
    {
        string[] keys = { "MasterVolume", "SoundFXVolume", "MusicVolume" };
        var outer = new Dictionary<string, float>();
        foreach (string key in keys)
            if (PlayerPrefs.HasKey(key))
                outer[key] = PlayerPrefs.GetFloat(key);

        try
        {
            PlayerPrefs.SetFloat("MasterVolume", 0.33f);
            PlayerPrefs.DeleteKey("SoundFXVolume");
            PlayerPrefs.SetFloat("MusicVolume", 0.77f);

            var subject = new SubjectDriver();
            yield return subject.DriverSetUp();

            PlayerPrefs.SetFloat("MasterVolume", 0.99f);
            PlayerPrefs.SetFloat("SoundFXVolume", 0.55f);
            PlayerPrefs.DeleteKey("MusicVolume");

            yield return subject.DriverTearDown();

            Assert.IsTrue(PlayerPrefs.HasKey("MasterVolume"));
            Assert.AreEqual(0.33f, PlayerPrefs.GetFloat("MasterVolume"), 0.0001f);
            Assert.IsFalse(PlayerPrefs.HasKey("SoundFXVolume"), "Absent key should be deleted on teardown");
            Assert.IsTrue(PlayerPrefs.HasKey("MusicVolume"));
            Assert.AreEqual(0.77f, PlayerPrefs.GetFloat("MusicVolume"), 0.0001f);
        }
        finally
        {
            foreach (string key in keys)
            {
                if (outer.TryGetValue(key, out float value)) PlayerPrefs.SetFloat(key, value);
                else PlayerPrefs.DeleteKey(key);
            }
            PlayerPrefs.Save();
        }
    }

    [UnityTest]
    public IEnumerator DriverTearDown_RestoresOriginalTimeScaleAndCaptureDeltaTime()
    {
        float outerScale = Time.timeScale;
        float outerCapture = Time.captureDeltaTime;

        try
        {
            Time.timeScale = 0.5f;
            Time.captureDeltaTime = 0.25f;

            var subject = new SubjectDriver();
            yield return subject.DriverSetUp();

            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
            Assert.AreEqual(Step, Time.captureDeltaTime, 0.0001f);

            Time.timeScale = 0f;
            Time.captureDeltaTime = 0.5f;

            yield return subject.DriverTearDown();

            Assert.AreEqual(0.5f, Time.timeScale, 0.0001f);
            Assert.AreEqual(0.25f, Time.captureDeltaTime, 0.0001f);
        }
        finally
        {
            Time.timeScale = outerScale;
            Time.captureDeltaTime = outerCapture;
        }
    }

    [UnityTest]
    public IEnumerator WaitUntil_FailsWithRealtimeTimeout_WhenConditionNeverMet()
    {
        yield return AssertRealtimeTimeout(SubjectDriver.RunWaitUntilTimeout(0.1f));
    }

    [UnityTest]
    public IEnumerator RunFor_FailsWithRealtimeTimeout_WhenRealtimeDeadlineExpires()
    {
        yield return AssertRealtimeTimeout(SubjectDriver.RunForTimeout(0.1f));
    }

    static IEnumerator AssertRealtimeTimeout(IEnumerator routine)
    {
        double start = Time.realtimeSinceStartupAsDouble;
        AssertionException caught = null;

        while (Time.realtimeSinceStartupAsDouble - start < 5.0)
        {
            try
            {
                if (!routine.MoveNext())
                    break;
            }
            catch (AssertionException ex)
            {
                caught = ex;
                break;
            }
            yield return null;
        }

        Assert.NotNull(caught, "Expected realtime timeout AssertionException");
        StringAssert.Contains("Realtime timeout", caught.Message);
    }
}

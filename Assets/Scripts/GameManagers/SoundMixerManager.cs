using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public class SoundMixerManager : MonoBehaviour
{
    public static SoundMixerManager Instance;

    [SerializeField] private AudioMixer _audioMixer;

    private const string MasterVolKey = "MasterVolume";
    private const string SfxVolKey = "SoundFXVolume";
    private const string MusicVolKey = "MusicVolume";

    private void Awake()
    {

        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        else
        {
            Instance = this;
        }


        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (PlayerPrefs.HasKey(MasterVolKey))
            ApplyMasterVolume(PlayerPrefs.GetFloat(MasterVolKey, 1f), save: false);
        if (PlayerPrefs.HasKey(SfxVolKey))
            ApplySoundFXVolume(PlayerPrefs.GetFloat(SfxVolKey, 1f), save: false);
        if (PlayerPrefs.HasKey(MusicVolKey))
            ApplyMusicVolume(PlayerPrefs.GetFloat(MusicVolKey, 1f), save: false);
    }

    public float GetMasterVolume()
    {
        float value;
        _audioMixer.GetFloat("MasterVolume", out value);

        float calcualtedValue = Mathf.Pow(10, value / 20);

        return calcualtedValue;
    }

    public void SetMasterVolume(float level)
    {
        ApplyMasterVolume(level, save: true);
    }

    private void ApplyMasterVolume(float level, bool save)
    {
        _audioMixer.SetFloat(MasterVolKey, Mathf.Log10(Mathf.Max(level, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(MasterVolKey, level);
        if (save)
            PlayerPrefs.Save();
    }

    public float GetSoundFXVolume()
    {
        float value;
        _audioMixer.GetFloat("SoundFXVolume", out value);

        float calcualtedValue = Mathf.Pow(10, value / 20);

        return calcualtedValue;
    }

    public void SetSoundFXVolume(float level)
    {
        ApplySoundFXVolume(level, save: true);
    }

    private void ApplySoundFXVolume(float level, bool save)
    {
        _audioMixer.SetFloat(SfxVolKey, Mathf.Log10(Mathf.Max(level, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(SfxVolKey, level);
        if (save)
            PlayerPrefs.Save();
    }


    public float GetMusicVolume()
    {
        float value;
        _audioMixer.GetFloat("MusicVolume", out value);

        float calcualtedValue = Mathf.Pow(10, value / 20);

        return calcualtedValue;
    }

    public void SetMusicVolume(float level)
    {
        ApplyMusicVolume(level, save: true);
    }

    private void ApplyMusicVolume(float level, bool save)
    {
        _audioMixer.SetFloat(MusicVolKey, Mathf.Log10(Mathf.Max(level, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(MusicVolKey, level);
        if (save)
            PlayerPrefs.Save();
    }
}

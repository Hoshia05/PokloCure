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

    private void Start()
    {
        if (PlayerPrefs.HasKey(MasterVolKey))
            SetMasterVolume(PlayerPrefs.GetFloat(MasterVolKey, 1f));
        if (PlayerPrefs.HasKey(SfxVolKey))
            SetSoundFXVolume(PlayerPrefs.GetFloat(SfxVolKey, 1f));
        if (PlayerPrefs.HasKey(MusicVolKey))
            SetMusicVolume(PlayerPrefs.GetFloat(MusicVolKey, 1f));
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
        _audioMixer.SetFloat(MasterVolKey, Mathf.Log10(Mathf.Max(level, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(MasterVolKey, level);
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
        _audioMixer.SetFloat(SfxVolKey, Mathf.Log10(Mathf.Max(level, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(SfxVolKey, level);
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
        _audioMixer.SetFloat(MusicVolKey, Mathf.Log10(Mathf.Max(level, 0.0001f)) * 20f);
        PlayerPrefs.SetFloat(MusicVolKey, level);
    }
}

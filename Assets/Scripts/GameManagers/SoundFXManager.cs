using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class SoundFXManager : MonoBehaviour
{
    public static SoundFXManager Instance;

    public const float DefaultHitSFXCooldown = 0.05f;
    private const int ReservedPrioritySources = 8;

    [SerializeField] private AudioSource soundFXObject;
    [SerializeField] private AudioSource _backgroundAudio;

    private readonly List<AudioSource> _soundClipPool = new(200);
    private readonly Stack<AudioSource> _freeSources = new(200);
    private readonly HashSet<AudioSource> _inPool = new();
    private readonly Dictionary<AudioClip, float> _lastClipPlayTime = new();
    private bool _bgmNeedsGestureResume;

    [Header("Global Sounds")]
    [SerializeField] private AudioClip _menuMusic;
    [SerializeField] private List<AudioClip> _gameSceneBackgroundMusics;
    [SerializeField] private AudioClip _clickSoundClip;
    [SerializeField] private AudioClip _basicWhoosh;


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

        PlayBackgroundMusic(SceneManager.GetActiveScene().name);
    }

    private void Start()
    {
        SceneManager.activeSceneChanged += OnSceneChanged;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (!_bgmNeedsGestureResume || _backgroundAudio == null || _backgroundAudio.clip == null)
            return;

        if (_backgroundAudio.isPlaying)
        {
            _bgmNeedsGestureResume = false;
            return;
        }

        if (HasUserGestureThisFrame())
            TryResumeBackgroundMusic();
    }

    private static bool HasUserGestureThisFrame()
    {
        if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame
            || Mouse.current.rightButton.wasPressedThisFrame
            || Mouse.current.middleButton.wasPressedThisFrame))
            return true;

        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            return true;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            return true;

        return false;
    }

    public void TryResumeBackgroundMusic()
    {
        if (_backgroundAudio == null || _backgroundAudio.clip == null || _backgroundAudio.isPlaying)
        {
            _bgmNeedsGestureResume = false;
            return;
        }

        _backgroundAudio.Play();
        if (_backgroundAudio.isPlaying)
            _bgmNeedsGestureResume = false;
    }

    private void OnSceneChanged(Scene previousScene, Scene newScene)
    {
        PlayBackgroundMusic(newScene.name); 
    }
    private void OnSceneUnloaded(Scene scene)
    {
        StopAllCoroutines();
        _lastClipPlayTime.Clear();
        for (int i = 0; i < _soundClipPool.Count; i++)
        {
            AudioSource src = _soundClipPool[i];
            if (src != null && src.gameObject.activeSelf)
                ReleaseAudioSource(src);
        }
    }

    private void PlayBackgroundMusic(string CurrentSceneName)
    {

        CreateSoundClipPool();

        AudioClip nextClip;

        if (CurrentSceneName.Equals("GameScene"))
        {
            if (_gameSceneBackgroundMusics == null || _gameSceneBackgroundMusics.Count == 0)
                return;

            int index = GameManager.Instance != null
                ? GameManager.Instance.Rand.Next(_gameSceneBackgroundMusics.Count)
                : UnityEngine.Random.Range(0, _gameSceneBackgroundMusics.Count);
            nextClip = _gameSceneBackgroundMusics[index];
        }
        else
        {
            nextClip = _menuMusic;
        }

        if (_backgroundAudio != null && nextClip != null && _backgroundAudio.clip != nextClip)
        {
            _backgroundAudio.clip = nextClip;
            _backgroundAudio.Play();
            _bgmNeedsGestureResume = !_backgroundAudio.isPlaying;
        }

    }

    private void CreateSoundClipPool()
    {
        if (_soundClipPool.Count > 0)
            return;

        GameObject soundObjectPoolParent = new GameObject("soundObjectPoolParent");
        soundObjectPoolParent.transform.SetParent(transform, false);

        for (int i = 0; i < 200; i++)
        {
            AudioSource audioSource = Instantiate(soundFXObject, soundObjectPoolParent.transform);
            audioSource.gameObject.SetActive(false);
            _soundClipPool.Add(audioSource);
            _freeSources.Push(audioSource);
            _inPool.Add(audioSource);
        }
    }

    private AudioSource GetAudioSourceObjectFromPool(bool allowReserved = false)
    {
        int minRemaining = allowReserved ? 0 : ReservedPrioritySources;
        while (_freeSources.Count > minRemaining)
        {
            AudioSource audioSource = _freeSources.Pop();
            _inPool.Remove(audioSource);
            if (audioSource != null)
            {
                audioSource.gameObject.SetActive(true);
                return audioSource;
            }
        }
        return null;               // 풀이 가득 참: 이번 사운드는 생략
    }

    private void ReleaseAudioSource(AudioSource audioSource)
    {
        if (audioSource == null || !_inPool.Add(audioSource))
            return;

        audioSource.gameObject.SetActive(false);
        _freeSources.Push(audioSource);
    }

    IEnumerator DeactivateAudioSource(AudioSource audiosource, float clipLength)
    {
        // 일시정지(timeScale = 0) 중에도 반환되도록 실시간 기준으로 대기 (WaitForSecondsRealtime 할당 방지)
        float endTime = Time.realtimeSinceStartup + clipLength;
        while (Time.realtimeSinceStartup < endTime)
            yield return null;

        ReleaseAudioSource(audiosource);
    }


    public void PlaySoundFXClipThrottled(AudioClip clip, Transform spawnTransform, float volume, float minInterval = DefaultHitSFXCooldown)
    {
        if (clip == null || spawnTransform == null)
            return;

        if (_freeSources.Count <= ReservedPrioritySources)
            return;

        float now = Time.realtimeSinceStartup;
        if (_lastClipPlayTime.TryGetValue(clip, out float lastTime) && now - lastTime < minInterval)
            return;

        _lastClipPlayTime[clip] = now;
        PlaySoundFXClipInternal(clip, spawnTransform, volume, isPriority: false);
    }

    // Priority SFX (player hit, level-up, boss hit) bypasses throttling and can use the reserved pool slots.
    public void PlayPrioritySoundFXClip(AudioClip clip, Transform spawnTransform, float volume)
    {
        PlaySoundFXClipInternal(clip, spawnTransform, volume, isPriority: true);
    }

    // Start is called before the first frame update
    public void PlaySoundFXClip(AudioClip clip, Transform spawnTransform, float volume)
    {
        PlaySoundFXClipInternal(clip, spawnTransform, volume, isPriority: false);
    }

    private void PlaySoundFXClipInternal(AudioClip clip, Transform spawnTransform, float volume, bool isPriority)
    {
        if (clip == null || spawnTransform == null)
            return;

        AudioSource audiosource = GetAudioSourceObjectFromPool(allowReserved: isPriority);
        if (audiosource == null)
            return;

        audiosource.transform.position = spawnTransform.position;

        audiosource.clip = clip;

        audiosource.volume = volume;

        audiosource.Play();

        float cliplength = audiosource.clip.length;

        StartCoroutine(DeactivateAudioSource(audiosource, cliplength));
    }

    public void PlayBasicWhoosh(Transform spawnTransform, float volume)
    {
        PlaySoundFXClip(_basicWhoosh, spawnTransform, volume);
    }

    public void PlayClickSound()
    {
        PlaySoundFXClip(_clickSoundClip, transform, 1f);
    }
}

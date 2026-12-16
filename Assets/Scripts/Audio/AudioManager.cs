using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 音效和背景音樂（組員 E），遊戲開始時自動建立，換場景也不會消失。
///
/// 音效：Sfx.Play("名字")，檔案放在 Assets/Resources/Audio
/// 音樂：自動換，檔案是 Assets/Resources/Audio 裡的
///   music_menu（主選單）、music_battle（打小怪）、music_boss（Boss 戰）
/// 音量：MusicVolume、SfxVolume（0～1），會存在玩家電腦上
/// </summary>
public class AudioManager : MonoBehaviour
{
    private const string Folder = "Audio/";
    private const string MusicKey = "Volume.Music";
    private const string SfxKey = "Volume.Sfx";
    private const int VoiceCount = 16;
    private const float SameSoundGap = 0.04f;   // 同一個音效太密集會很吵，至少隔這麼久
    private const float FadeTime = 0.8f;

    public static AudioManager Instance { get; private set; }

    private static float musicVolume = -1f;
    private static float sfxVolume = -1f;

    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    private AudioSource[] voices;
    private int nextVoice;

    private AudioSource musicA;
    private AudioSource musicB;
    private string currentTrack = "";
    private float duck = 1f;
    private float nextTrackCheck;
    private GameManager game;

    /// <summary>現在在播哪一首（測試用）</summary>
    public string CurrentTrack => currentTrack;
    /// <summary>播過幾個音效（測試用）</summary>
    public int PlayedCount { get; private set; }
    /// <summary>上一個播的音效（測試用）</summary>
    public string LastPlayed { get; private set; }

    public static float MusicVolume
    {
        get
        {
            if (musicVolume < 0f) musicVolume = PlayerPrefs.GetFloat(MusicKey, 0.5f);
            return musicVolume;
        }
        set
        {
            musicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, musicVolume);
        }
    }

    public static float SfxVolume
    {
        get
        {
            if (sfxVolume < 0f) sfxVolume = PlayerPrefs.GetFloat(SfxKey, 0.8f);
            return sfxVolume;
        }
        set
        {
            sfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxKey, sfxVolume);
        }
    }

    public static void Ensure()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("AudioManager (auto)");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        Instance = this;
        voices = new AudioSource[VoiceCount];
        for (int i = 0; i < VoiceCount; i++) voices[i] = AddSource(false);
        musicA = AddSource(true);
        musicB = AddSource(true);

        // 先載入全部音效，第一次播的時候才不會卡一下
        foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Audio")) clips[clip.name] = clip;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private AudioSource AddSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        return source;
    }

    private AudioClip Find(string clipName)
    {
        if (clips.TryGetValue(clipName, out AudioClip clip)) return clip;
        clip = Resources.Load<AudioClip>(Folder + clipName);
        clips[clipName] = clip;
        if (clip == null) Debug.LogWarning("找不到音效 Assets/Resources/" + Folder + clipName);
        return clip;
    }

    public void PlaySfx(string clipName, float volume, float pitchRandom)
    {
        AudioClip clip = Find(clipName);
        if (clip == null) return;

        float now = Time.realtimeSinceStartup;
        if (lastPlayed.TryGetValue(clipName, out float last) && now - last < SameSoundGap) return;
        lastPlayed[clipName] = now;
        PlayedCount++;
        LastPlayed = clipName;
        if (SfxVolume <= 0f) return;

        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        voice.clip = clip;
        voice.volume = volume * SfxVolume;
        voice.pitch = 1f + Random.Range(-pitchRandom, pitchRandom);   // 每次音高差一點點，連續播才不會單調
        voice.Play();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;   // 遊戲暫停時音樂照樣播
        if (Time.unscaledTime >= nextTrackCheck)
        {
            nextTrackCheck = Time.unscaledTime + 0.25f;
            SetTrack(WantedTrack());
        }

        // 商店、暫停、失敗畫面時音樂小聲一點
        duck = Mathf.MoveTowards(duck, Time.timeScale <= 0f ? 0.4f : 1f, dt * 2f);
        float target = MusicVolume * duck;
        musicA.volume = Mathf.MoveTowards(musicA.volume, target, dt / FadeTime);
        musicB.volume = Mathf.MoveTowards(musicB.volume, 0f, dt / FadeTime);
        if (musicB.isPlaying && musicB.volume <= 0f) musicB.Stop();
    }

    private string WantedTrack()
    {
        if (game == null) game = FindFirstObjectByType<GameManager>();
        if (game != null) return game.BossFightActive ? "music_boss" : "music_battle";
        return FindFirstObjectByType<MainMenuUI>() != null ? "music_menu" : "";
    }

    private void SetTrack(string track)
    {
        if (track == currentTrack) return;
        currentTrack = track;

        // 舊的淡出、新的淡入
        AudioSource old = musicA;
        musicA = musicB;
        musicB = old;
        musicA.Stop();
        musicA.volume = 0f;
        if (track == "") return;
        AudioClip clip = Find(track);
        if (clip == null) return;
        musicA.clip = clip;
        musicA.Play();
    }
}

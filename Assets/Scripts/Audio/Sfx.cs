using UnityEngine;

/// <summary>
/// 播放音效（組員 E）。任何人都可以用，一行就好：
///   Sfx.Play("hit");          // 播 Assets/Resources/Audio/hit
///   Sfx.Play("hit", 0.5f);    // 小聲一點
///
/// 想換音效：把新的 wav / mp3 / ogg 用「一樣的檔名」蓋掉 Assets/Resources/Audio 裡的檔案就好，不用改程式。
/// 找不到檔案時只會在 Console 提醒一次，不會出錯。
/// </summary>
public static class Sfx
{
    public static void Play(string clipName, float volume = 1f, float pitchRandom = 0.06f)
    {
        if (!Application.isPlaying) return;
        AudioManager.Ensure();
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(clipName, volume, pitchRandom);
    }
}

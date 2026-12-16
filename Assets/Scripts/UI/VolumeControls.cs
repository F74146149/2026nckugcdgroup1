using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 音量拉桿和震動開關（組員 E），暫停選單和主選單的設定都用這個。
/// </summary>
public static class VolumeControls
{
    /// <summary>在 parent 中間放上三列設定，y = 第一列離中間多高</summary>
    public static void Build(Transform parent, float y)
    {
        Row(parent, "Music", y, AudioManager.MusicVolume, v => AudioManager.MusicVolume = v);
        Row(parent, "Sound", y - 65f, AudioManager.SfxVolume, v =>
        {
            AudioManager.SfxVolume = v;
            Sfx.Play("click");   // 拉的時候聽得到現在多大聲
        });

        TMP_Text label = null;
        Button toggle = UIBuilder.Button(parent, "Shake", new Vector2(0.5f, 0.5f), new Vector2(0f, y - 140f), new Vector2(420f, 52f), () =>
        {
            GameFeel.Enabled = !GameFeel.Enabled;
            label.text = ShakeLabel();
        });
        label = toggle.GetComponentInChildren<TMP_Text>();
        label.text = ShakeLabel();
    }

    private static string ShakeLabel()
    {
        return "Screen Shake: " + (GameFeel.Enabled ? "ON" : "OFF");
    }

    private static void Row(Transform parent, string name, float y, float value, UnityAction<float> onChanged)
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        UIBuilder.Text(parent, name + " Label", name, 32f, TextAlignmentOptions.Right, center, new Vector2(-250f, y), new Vector2(160f, 50f));
        UIBuilder.Slider(parent, name + " Slider", center, new Vector2(50f, y), new Vector2(400f, 40f), value, onChanged);
    }
}

using TMPro;
using UnityEngine;

/// <summary>
/// 幀數表（組員 E）：遊戲中按 F3 開關，顯示在畫面右下角。
///   FPS   = 平均每秒幾張
///   Worst = 最近一秒最慢的那一張花了幾毫秒（超過 33 就會感覺卡一下）
/// </summary>
public class FpsMeter : MonoBehaviour
{
    private static FpsMeter instance;

    private TMP_Text text;
    private GameObject panel;
    private float windowStart;
    private int frames;
    private float worst;

    public bool IsShowing => panel != null && panel.activeSelf;

    public static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("FpsMeter (auto)");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FpsMeter>();
    }

    public void Toggle()
    {
        if (panel == null) Build();
        else panel.SetActive(!panel.activeSelf);
        windowStart = Time.unscaledTime;
        frames = 0;
        worst = 0f;
    }

    private void Build()
    {
        Canvas canvas = UIBuilder.Canvas("FpsCanvas", 500);
        canvas.transform.SetParent(transform, false);
        panel = canvas.gameObject;
        text = UIBuilder.Text(canvas.transform, "Fps", "", 26f, TextAlignmentOptions.BottomRight,
                              new Vector2(1f, 0f), new Vector2(-24f, 16f), new Vector2(600f, 40f));
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F3)) Toggle();
        if (!IsShowing) return;

        frames++;
        worst = Mathf.Max(worst, Time.unscaledDeltaTime);
        float elapsed = Time.unscaledTime - windowStart;
        if (elapsed < 1f) return;

        text.text = "FPS " + (frames / elapsed).ToString("0") + "   Worst " + (worst * 1000f).ToString("0") + " ms";
        text.color = worst > 0.033f ? new Color(1f, 0.5f, 0.4f) : Color.white;
        windowStart = Time.unscaledTime;
        frames = 0;
        worst = 0f;
    }
}

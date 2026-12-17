using UnityEngine;

/// <summary>
/// 打擊感（組員 E）：鏡頭震動、打中時停頓一瞬間。遊戲開始時自動建立。
///
///   GameFeel.Shake(0.15f, 0.2f);   // 震多大（格）、多久（秒）
///   GameFeel.HitStop(0.05f);       // 停頓幾秒（很短，不會感覺卡）
///   GameFeel.SlowMotion(0.1f, 0.7f); // 慢動作：變成幾倍速、幾秒（大招用）
///
/// 玩家可以在暫停選單關掉（Screen Shake）。
/// </summary>
public class GameFeel : MonoBehaviour
{
    private const string EnabledKey = "Feel.Shake";
    private const float StopScale = 0.05f;
    private const float StopGap = 0.15f;   // 兩次停頓至少隔這麼久，不然連續打中會覺得卡

    private static GameFeel instance;
    private static int enabledCache = -1;

    private Transform cam;
    private Vector3 camBase;
    private float shakeSize;
    private float shakeTime;
    private float shakeLeft;
    private float stopUntil;
    private bool stopping;
    private float stopScale = StopScale;   // 現在是把時間變成幾倍（停頓、慢動作）

    /// <summary>玩家有沒有開震動和停頓</summary>
    public static bool Enabled
    {
        get
        {
            if (enabledCache < 0) enabledCache = PlayerPrefs.GetInt(EnabledKey, 1);
            return enabledCache == 1;
        }
        set
        {
            enabledCache = value ? 1 : 0;
            PlayerPrefs.SetInt(EnabledKey, enabledCache);
        }
    }

    /// <summary>現在是不是停頓的那一瞬間</summary>
    public static bool IsStopped => instance != null && instance.stopping;

    /// <summary>震動了幾次、停頓了幾次（測試用）</summary>
    public static int ShakeCount { get; private set; }
    public static int StopCount { get; private set; }

    public static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GameFeel (auto)");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameFeel>();
    }

    public static void Shake(float size, float seconds)
    {
        if (instance == null || !Enabled) return;
        // 正在震更大的就不要蓋掉
        float current = instance.shakeLeft > 0f ? instance.shakeSize * (instance.shakeLeft / instance.shakeTime) : 0f;
        if (size < current) return;
        instance.shakeSize = size;
        instance.shakeTime = instance.shakeLeft = Mathf.Max(0.01f, seconds);
        ShakeCount++;
    }

    public static void HitStop(float seconds)
    {
        // 遊戲暫停中（商店、暫停選單）不要動時間
        if (instance == null || !Enabled || Time.timeScale != 1f) return;
        // 用真實時間算，不受遊戲變慢影響
        float now = Time.realtimeSinceStartup;
        if (now < instance.stopUntil + StopGap) return;
        instance.stopping = true;
        instance.stopUntil = now + seconds;
        instance.stopScale = StopScale;
        Time.timeScale = StopScale;
        StopCount++;
    }

    /// <summary>慢動作 seconds 秒（真實時間）。正在停頓的話會直接換成慢動作</summary>
    public static void SlowMotion(float scale, float seconds)
    {
        if (instance == null || !Enabled || Time.timeScale <= 0f) return;
        if (!instance.stopping && Time.timeScale != 1f) return;   // 時間被別人改過，不要動
        instance.stopping = true;
        instance.stopUntil = Time.realtimeSinceStartup + seconds;
        instance.stopScale = Mathf.Clamp(scale, 0.02f, 1f);
        Time.timeScale = instance.stopScale;
    }

    private void Update()
    {
        if (!stopping || Time.realtimeSinceStartup < stopUntil) return;
        stopping = false;
        // 停頓的時候剛好打開商店、死掉（時間變成 0），就不要把時間改回來
        if (Mathf.Approximately(Time.timeScale, stopScale)) Time.timeScale = 1f;
    }

    private void LateUpdate()
    {
        if (cam == null)
        {
            if (shakeLeft <= 0f || Camera.main == null) return;
            cam = Camera.main.transform;
            camBase = cam.localPosition;
        }
        if (shakeLeft <= 0f) return;

        shakeLeft -= Time.unscaledDeltaTime;
        if (shakeLeft <= 0f || Time.timeScale <= 0f)
        {
            shakeLeft = 0f;
            cam.localPosition = camBase;
            return;
        }
        float size = shakeSize * (shakeLeft / shakeTime);
        Vector2 offset = new Vector2(Mathf.PerlinNoise(Time.unscaledTime * 35f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.unscaledTime * 35f) - 0.5f) * 2f * size;
        cam.localPosition = camBase + (Vector3)offset;
    }
}

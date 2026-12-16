using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 每次進場景時自動建立「不用放進場景」的東西（組員 E）：
///   音效（AudioManager）、打擊感（GameFeel）、幀數表（FpsMeter，按 F3）、
///   遊戲場景的額外 UI（GameUI：魔力體力條、暫停選單、操作提示、敵人箭頭…）
///
/// 用程式建立，就不用改 SampleScene，跟隊友合併時比較不會衝突。
/// </summary>
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;   // 避免重複訂閱（Enter Play Mode 不重新載入時）
        SceneManager.sceneLoaded += HandleSceneLoaded;
        FrameRateCap.Apply();
        Setup();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Setup();
    }

    private static void Setup()
    {
        if (!Application.isPlaying) return;
        AudioManager.Ensure();
        GameFeel.Ensure();
        FpsMeter.Ensure();

        // 有 GameManager 的場景才是真正的遊戲場景（測試場景、主選單不用）
        if (Object.FindFirstObjectByType<GameManager>() != null) GameUI.Ensure();
    }
}

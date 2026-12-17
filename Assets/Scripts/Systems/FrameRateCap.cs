using UnityEngine;

/// <summary>
/// 在 Unity 編輯器裡把幀數限制在螢幕的更新率（組員 E）。
///
/// 編輯器預設不限制，這個遊戲會跑到每秒幾百、上千張，把顯示卡和 CPU 都吃滿，
/// 快速移動滑鼠時就沒有餘力處理滑鼠訊號，看起來一頓一頓的。螢幕也顯示不了那麼多張，限制住反而比較順。
/// （快速轉滑鼠會卡的主要原因是滑鼠回報太頻繁，那個由 Editor/FastMouseFix 處理。）
/// 輸出成執行檔時用 Quality 設定的垂直同步（VSync），這裡不管。
/// </summary>
public static class FrameRateCap
{
    private static int oldVSync;

    public static void Apply()
    {
#if UNITY_EDITOR
        if (Application.isBatchMode) return;   // 自動測試不限制
        oldVSync = QualitySettings.vSyncCount;
        QualitySettings.vSyncCount = 0;        // 不是 0 的話 targetFrameRate 會被忽略
        Application.targetFrameRate = Mathf.Max(60, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
        Application.quitting -= Restore;
        Application.quitting += Restore;
#endif
    }

    private static void Restore()
    {
        Application.quitting -= Restore;
        QualitySettings.vSyncCount = oldVSync;
        Application.targetFrameRate = -1;
    }
}

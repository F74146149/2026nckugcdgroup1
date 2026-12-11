using TMPro;
using UnityEngine;

/// <summary>
/// 畫面上方顯示房間和波數（組員 E）：
///   無限模式：「Room 7    Wave 2 / 4」、「Room 10    BOSS」
///   一般模式：「Room 1 / 3    Wave 2 / 3」
/// 自動找場景裡的 GameManager、WaveManager；找不到（例如測試場景）就不顯示。
/// </summary>
public class RunProgressUI : MonoBehaviour
{
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private string format = "Room {0} / {1}    Wave {2} / {3}";
    [SerializeField] private string clearedFormat = "Room {0} / {1}    Cleared!";
    [SerializeField] private string bossFormat = "Room {0} / {1}    BOSS";
    [Header("無限模式")]
    [SerializeField] private string endlessFormat = "Room {0}    Wave {2} / {3}";
    [SerializeField] private string endlessClearedFormat = "Room {0}    Cleared!";
    [SerializeField] private string endlessBossFormat = "Room {0}    BOSS";

    private GameManager game;
    private WaveManager waves;
    private float nextSearchTime;
    private string shown;

    private void Update()
    {
        if (progressText == null) return;

        if ((game == null || waves == null) && Time.unscaledTime >= nextSearchTime)
        {
            nextSearchTime = Time.unscaledTime + 1f;
            if (game == null) game = FindFirstObjectByType<GameManager>();
            if (waves == null) waves = FindFirstObjectByType<WaveManager>();
        }

        string text = "";
        if (game != null && waves != null && game.CurrentRoom > 0)
        {
            bool endless = game.Endless;
            if (game.BossFightActive)
                text = string.Format(endless ? endlessBossFormat : bossFormat, game.CurrentRoom, game.RoomsToWin);
            else if (waves.spawning)
                text = string.Format(endless ? endlessFormat : format, game.CurrentRoom, game.RoomsToWin, Mathf.Max(1, waves.CurrentWave), waves.TotalWaves);
            else
                text = string.Format(endless ? endlessClearedFormat : clearedFormat, game.CurrentRoom, game.RoomsToWin);
        }

        if (text != shown)
        {
            shown = text;
            progressText.text = text;
        }
    }
}

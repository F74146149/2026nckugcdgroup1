using UnityEngine;

/// <summary>
/// 遊戲場景的額外 UI（組員 E），進遊戲時由 GameBootstrap 自動建立，不用放進場景。
/// 每一塊是獨立的程式：
///   ResourceBarsUI   魔力、體力條（左上角）
///   EnemyIndicatorUI 剩幾隻敵人、畫面外敵人的箭頭
///   ControlHintsUI   操作提示、武器說明
///   BossBarUI        Boss 的大血條（畫面上方）
///   UltimateUI       大招圖示（右下角）、放大招時的招式名稱
///   BannerUI         「ROOM 3」「Boss 名字」的大字
///   GroundWeaponLabels 地上武器的名字、「[F]」提示
///   PauseMenu        Esc 暫停選單
/// </summary>
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    public Canvas Canvas { get; private set; }

    public static void Ensure()
    {
        if (Instance != null) return;
        Canvas canvas = UIBuilder.Canvas("GameUI (auto)", -1);   // 在商店、勝敗畫面下面
        GameUI ui = canvas.gameObject.AddComponent<GameUI>();
        Instance = ui;
        ui.Canvas = canvas;

        ui.AddPart<ResourceBarsUI>("Resource Bars");
        ui.AddPart<EnemyIndicatorUI>("Enemy Indicator");
        ui.AddPart<ControlHintsUI>("Control Hints");
        ui.AddPart<BossBarUI>("Boss Bar");
        ui.AddPart<UltimateUI>("Ultimate");
        ui.AddPart<BannerUI>("Banner");
        canvas.gameObject.AddComponent<GroundWeaponLabels>();
        new GameObject("PauseMenu (auto)").AddComponent<PauseMenu>();
    }

    private void AddPart<T>(string partName) where T : Component
    {
        UIBuilder.Fill(transform, partName).gameObject.AddComponent<T>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}

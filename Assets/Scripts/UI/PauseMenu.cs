using TMPro;
using UnityEngine;

/// <summary>
/// 暫停選單（組員 E）：按 Esc 打開、再按一次關掉。
/// 有繼續、音量、震動開關、回主選單、離開遊戲。商店開著時也可以按（關掉後回到商店）。
/// </summary>
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }

    public bool IsOpen { get; private set; }

    private GameObject panel;
    private float timeScaleBefore = 1f;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Toggle();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        // 失敗、勝利畫面時不開
        if (IsOpen || (GameResultUI.Instance != null && GameResultUI.Instance.IsShowing)) return;
        if (panel == null) Build();

        IsOpen = true;
        // 打中停頓的那一瞬間按到：關掉選單後要回到正常速度，不是停頓的速度
        timeScaleBefore = GameFeel.IsStopped ? 1f : Time.timeScale;
        Time.timeScale = 0f;
        panel.SetActive(true);
        Sfx.Play("click");
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        panel.SetActive(false);
        Time.timeScale = timeScaleBefore;
        PlayerPrefs.Save();
    }

    private void Build()
    {
        Canvas canvas = UIBuilder.Canvas("PauseCanvas", 300);   // 蓋在所有 UI 上面
        canvas.transform.SetParent(transform, false);
        panel = canvas.gameObject;

        UIBuilder.Box(UIBuilder.Fill(canvas.transform, "Dim"), new Color(0f, 0f, 0f, 0.7f), true);
        Vector2 center = new Vector2(0.5f, 0.5f);
        RectTransform box = UIBuilder.Rect(canvas.transform, "Box", center, Vector2.zero, new Vector2(860f, 860f));
        UIBuilder.Box(box, UIBuilder.Dark, true);

        TMP_Text title = UIBuilder.Text(box, "Title", "PAUSED", 64f, TextAlignmentOptions.Center, center, new Vector2(0f, 350f), new Vector2(800f, 80f));
        title.color = UIBuilder.Gold;
        title.fontStyle = FontStyles.Bold;

        UIBuilder.Button(box, "RESUME", center, new Vector2(0f, 250f), new Vector2(420f, 70f), Close);
        VolumeControls.Build(box, 155f);

        TMP_Text keys = UIBuilder.Text(box, "Keys",
            "<color=#EDC259>WASD</color> Move    <color=#EDC259>Mouse</color> Aim    <color=#EDC259>Left Click</color> Attack\n" +
            "<color=#EDC259>F</color> Pick up weapon    <color=#EDC259>E</color> Magic gun    <color=#EDC259>F3</color> Show FPS",
            25f, TextAlignmentOptions.Center, center, new Vector2(0f, -95f), new Vector2(840f, 90f));
        keys.lineSpacing = 20f;

        UIBuilder.Button(box, "MAIN MENU", center, new Vector2(0f, -220f), new Vector2(420f, 70f), GoToMainMenu);
        UIBuilder.Button(box, "QUIT GAME", center, new Vector2(0f, -310f), new Vector2(420f, 70f), Quit);
    }

    private void GoToMainMenu()
    {
        Close();
        Time.timeScale = 1f;
        if (GameResultUI.Instance != null) GameResultUI.Instance.GoToMainMenu();
    }

    private void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}

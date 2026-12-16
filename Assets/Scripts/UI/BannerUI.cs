using TMPro;
using UnityEngine;

/// <summary>
/// 畫面上方的大字（組員 E）：進新房間「ROOM 3」、Boss 出現時的名字。
/// </summary>
public class BannerUI : MonoBehaviour
{
    private const float ShowTime = 2.2f;

    private TMP_Text title;
    private TMP_Text subtitle;
    private CanvasGroup group;
    private GameManager game;
    private float left;

    /// <summary>上面寫什麼（測試用）</summary>
    public string Title => title != null ? title.text : "";

    private void Awake()
    {
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        title = UIBuilder.Text(transform, "Title", "", 76f, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1600f, 90f));
        title.color = UIBuilder.Gold;
        title.fontStyle = FontStyles.Bold;
        subtitle = UIBuilder.Text(transform, "Subtitle", "", 32f, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -240f), new Vector2(1600f, 44f));
    }

    private void Start()
    {
        game = FindFirstObjectByType<GameManager>();
        if (game == null) return;
        game.OnRoomStarted += HandleRoom;
        game.OnBossSpawned += HandleBoss;
        if (game.CurrentRoom > 0) HandleRoom(game.CurrentRoom, 0);   // 第 1 間可能比 UI 早開始
    }

    private void OnDestroy()
    {
        if (game == null) return;
        game.OnRoomStarted -= HandleRoom;
        game.OnBossSpawned -= HandleBoss;
    }

    private void HandleRoom(int room, int total)
    {
        Show("ROOM " + room, game.IsBossRoom(room) ? "Something powerful lies ahead..." : "Defeat every wave");
        Sfx.Play("room_start");
    }

    private void HandleBoss()
    {
        BossBase boss = game.CurrentBoss != null ? game.CurrentBoss.GetComponent<BossBase>() : null;
        Show(boss != null ? boss.DisplayName : "TOMB GUARDIAN", boss != null ? boss.Subtitle : "Protector of the halls");
        Sfx.Play("boss_roar");
        GameFeel.Shake(0.3f, 0.6f);
    }

    public void Show(string titleText, string subtitleText)
    {
        title.text = titleText;
        subtitle.text = subtitleText;
        left = ShowTime;
    }

    private void Update()
    {
        if (left <= 0f) return;
        left -= Time.unscaledDeltaTime;
        float shown = ShowTime - left;
        group.alpha = Mathf.Clamp01(Mathf.Min(shown / 0.25f, left / 0.5f));
    }
}

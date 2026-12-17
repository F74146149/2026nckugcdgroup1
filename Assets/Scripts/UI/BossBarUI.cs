using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss 的大血條（組員 E）：畫面上方中間，Boss 出現時淡入。
/// 兩條直線是換階段的地方（66%、33%）。被打掉的血會先變白，再慢慢縮回去。
/// </summary>
public class BossBarUI : MonoBehaviour
{
    private const float Width = 960f;

    private static readonly Color HealthColor = new Color(0.86f, 0.14f, 0.12f);
    private static readonly Color HurtColor = new Color(1f, 0.82f, 0.55f);

    private CanvasGroup group;
    private RectTransform fill;
    private RectTransform hurt;
    private Image fillImage;
    private TMP_Text nameText;
    private TMP_Text numberText;
    private GameManager game;
    private GameObject boss;
    private EnemyController enemy;
    private float maxHealth;
    private float shown = 1f;
    private int shownNumber = -1;

    /// <summary>現在顯示幾成血（測試用）</summary>
    public float Shown01 => fill != null ? fill.anchorMax.x : 0f;
    public bool IsShowing => group != null && group.alpha > 0.5f;

    private void Awake()
    {
        Vector2 top = new Vector2(0.5f, 1f);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        RectTransform border = UIBuilder.Rect(transform, "Bar", top, new Vector2(0f, -94f), new Vector2(Width, 40f));
        UIBuilder.Box(border, UIBuilder.Gold);
        RectTransform back = UIBuilder.Fill(border, "Back");
        back.offsetMin = Vector2.one * 3f;
        back.offsetMax = Vector2.one * -3f;
        UIBuilder.Box(back, new Color(0.07f, 0.03f, 0.03f, 1f));
        hurt = UIBuilder.Fill(back, "Hurt");
        UIBuilder.Box(hurt, HurtColor);
        fill = UIBuilder.Fill(back, "Fill");
        fillImage = UIBuilder.Box(fill, HealthColor);

        foreach (float at in new[] { 0.33f, 0.66f })
        {
            RectTransform mark = UIBuilder.Fill(back, "Phase " + at);
            mark.anchorMin = new Vector2(at, 0f);
            mark.anchorMax = new Vector2(at, 1f);
            mark.offsetMin = new Vector2(-1.5f, 0f);
            mark.offsetMax = new Vector2(1.5f, 0f);
            UIBuilder.Box(mark, UIBuilder.Gold);
        }
        Vector2 middle = new Vector2(0.5f, 0.5f);
        nameText = UIBuilder.Text(border, "Name", "", 27f, TextAlignmentOptions.Center, middle, Vector2.zero, new Vector2(Width, 40f));
        nameText.color = Color.white;
        nameText.fontStyle = FontStyles.Bold;
        numberText = UIBuilder.Text(border, "Number", "", 19f, TextAlignmentOptions.Right, middle, new Vector2(-14f, 0f), new Vector2(Width - 28f, 40f));
        numberText.color = new Color(1f, 1f, 1f, 0.85f);
    }

    private void Update()
    {
        if (game == null) game = FindFirstObjectByType<GameManager>();
        GameObject current = game != null && game.BossFightActive ? game.CurrentBoss : null;
        if (current != boss)
        {
            boss = current;
            if (boss != null)
            {
                enemy = boss.GetComponent<EnemyController>();
                maxHealth = Mathf.Max(1f, enemy.currentHealth);
                shown = 1f;
                shownNumber = -1;
                BossBase info = boss.GetComponent<BossBase>();
                nameText.text = info != null ? info.DisplayName : "BOSS";
            }
        }

        bool show = boss != null && enemy != null;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        float left = show ? Mathf.Clamp01(enemy.currentHealth / maxHealth) : 0f;
        fill.anchorMax = new Vector2(left, 1f);
        shown = left > shown ? left : Mathf.MoveTowards(shown, left, UltFx.Delta * Mathf.Max(0.12f, (shown - left) * 2.5f));
        hurt.anchorMax = new Vector2(shown, 1f);
        if (!show) return;

        // 最後階段血條會閃
        fillImage.color = left <= 0.33f ? Color.Lerp(HealthColor, new Color(1f, 0.45f, 0.1f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f)) : HealthColor;
        int number = Mathf.CeilToInt(enemy.currentHealth);
        if (number == shownNumber) return;
        shownNumber = number;
        numberText.text = number + " / " + Mathf.CeilToInt(maxHealth);
    }
}

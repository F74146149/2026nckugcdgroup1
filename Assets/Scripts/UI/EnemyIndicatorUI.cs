using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 剩餘敵人提示（組員 E）：
///   右上角金幣下面顯示「Enemies 5」
///   這一波剩 5 隻以下（或 Boss 戰）時，畫面外的敵人會在螢幕邊緣出現箭頭，不用整張地圖找
/// </summary>
public class EnemyIndicatorUI : MonoBehaviour
{
    private const int ShowArrowsWhenLeft = 5;
    private const float EdgeMargin = 70f;

    private static readonly Color ArrowColor = new Color(1f, 0.45f, 0.3f, 0.95f);
    private static readonly Color BossArrowColor = new Color(1f, 0.82f, 0.25f, 1f);

    private readonly List<RectTransform> arrows = new List<RectTransform>();
    private readonly List<Image> arrowImages = new List<Image>();
    private RectTransform area;
    private TMP_Text countText;
    private WaveManager waves;
    private GameManager game;
    private Camera cam;
    private Sprite arrowSprite;
    private int shownCount = -1;

    /// <summary>現在顯示幾個箭頭（測試用）</summary>
    public int ArrowsShown { get; private set; }

    private void Awake()
    {
        area = (RectTransform)transform;
        countText = UIBuilder.Text(transform, "Enemy Count", "", 32f, TextAlignmentOptions.TopRight, new Vector2(1f, 1f), new Vector2(-40f, -104f), new Vector2(420f, 44f));
        arrowSprite = MakeArrow();
    }

    private void Start()
    {
        waves = FindFirstObjectByType<WaveManager>();
        game = FindFirstObjectByType<GameManager>();
    }

    private void LateUpdate()
    {
        if (waves == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        bool bossFight = game != null && game.BossFightActive && game.CurrentBoss != null;
        int left = waves.AliveEnemies + (bossFight ? 1 : 0);
        if (left != shownCount)
        {
            shownCount = left;
            countText.text = left > 0 ? "Enemies " + left : "";
        }

        int used = 0;
        if (Time.timeScale > 0f)
        {
            if (bossFight) used = Point(game.CurrentBoss.transform.position, BossArrowColor, 1.4f, used);
            if (left <= ShowArrowsWhenLeft)
            {
                foreach (Transform enemy in waves.transform)
                {
                    if (enemy.gameObject.activeInHierarchy) used = Point(enemy.position, ArrowColor, 1f, used);
                }
            }
        }
        ArrowsShown = used;
        for (int i = used; i < arrows.Count; i++) arrows[i].gameObject.SetActive(false);
    }

    // 敵人在畫面外就放一個箭頭，回傳用了幾個
    private int Point(Vector3 enemyPosition, Color color, float size, int index)
    {
        Vector3 view = cam.WorldToViewportPoint(enemyPosition);
        if (view.x > 0.01f && view.x < 0.99f && view.y > 0.01f && view.y < 0.99f) return index;

        if (index >= arrows.Count) AddArrow();
        RectTransform arrow = arrows[index];
        Vector2 half = area.rect.size * 0.5f;
        Vector2 toEnemy = new Vector2((view.x - 0.5f) * area.rect.width, (view.y - 0.5f) * area.rect.height);

        // 沿著敵人的方向，走到畫面邊緣（留一點邊）
        Vector2 limit = half - Vector2.one * EdgeMargin;
        float scale = Mathf.Min(limit.x / Mathf.Max(1f, Mathf.Abs(toEnemy.x)), limit.y / Mathf.Max(1f, Mathf.Abs(toEnemy.y)));
        arrow.anchoredPosition = toEnemy * scale;
        arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toEnemy.y, toEnemy.x) * Mathf.Rad2Deg);
        arrow.localScale = Vector3.one * size * (1f + 0.12f * Mathf.Sin(Time.time * 7f));
        arrowImages[index].color = color;
        arrow.gameObject.SetActive(true);
        return index + 1;
    }

    private void AddArrow()
    {
        RectTransform rt = UIBuilder.Rect(transform, "Arrow", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 48f));
        Image image = UIBuilder.Box(rt, ArrowColor);
        image.sprite = arrowSprite;
        arrows.Add(rt);
        arrowImages.Add(image);
    }

    // 畫一個朝右的三角形
    private static Sprite MakeArrow()
    {
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float halfHeight = (n - 2 - x) * 0.5f;
                float d = Mathf.Abs(y - (n - 1) * 0.5f);
                bool inside = x >= 3 && d <= halfHeight;
                bool border = inside && (x < 6 || d > halfHeight - 2.5f);
                tex.SetPixel(x, y, !inside ? Color.clear : border ? new Color(0.1f, 0.06f, 0.04f, 1f) : Color.white);
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}

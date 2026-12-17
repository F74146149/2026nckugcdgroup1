using UnityEngine;

/// <summary>
/// 敵人的範圍攻擊（組員 E）：地上先出現紅圈預警，時間到才爆炸，還站在圈裡的玩家會受傷。
/// 用 EnemyBlast.Spawn(位置, 半徑, 幾秒後爆炸, 扣幾格血) 產生。
/// </summary>
public class EnemyBlast : MonoBehaviour
{
    private const int Segments = 40;
    private const float FadeTime = 0.25f;

    private static readonly Color WarnColor = new Color(1f, 0.25f, 0.15f);
    private static Material lineMaterial;

    private LineRenderer edge;    // 爆炸範圍
    private LineRenderer grow;    // 從中間往外長，碰到外圈就爆
    private float radius;
    private float delay;
    private int damage;
    private float timer;
    private Color blastColor = new Color(1f, 0.45f, 0.15f);
    private bool pillar;

    /// <summary>爆炸的顏色</summary>
    public EnemyBlast Tint(Color color) { blastColor = color; return this; }

    /// <summary>爆炸時噴出一道光柱</summary>
    public EnemyBlast Pillar() { pillar = true; return this; }

    /// <summary>有東西從天上掉下來（圖片在 Resources/Ult，例如 blade）</summary>
    public EnemyBlast Falling(string sprite, float size, Color color)
    {
        const float fall = 0.22f;
        Vector2 ground = transform.position;
        FxSprite fx = UltFx.Glow(sprite, ground + Vector2.up * 11f, size, color, fall).Turn(-90f).MoveTo(ground + Vector2.up * size * 0.42f)
            .Accelerate().Fade(0f, 0.02f).Wait(Mathf.Max(0f, delay - fall));
        fx.Order(63);
        // 插在地上，過一下子才消失
        UltFx.Glow(sprite, ground + Vector2.up * size * 0.42f, size, color, 0.5f).Turn(-90f).Fade(0f, 0.4f).Wait(delay).Order(63);
        return this;
    }

    public bool HasExploded { get; private set; }
    /// <summary>有沒有打到玩家（測試用）</summary>
    public bool HitPlayer { get; private set; }

    public static EnemyBlast Spawn(Vector2 position, float radius, float delay, int damage)
    {
        GameObject go = new GameObject("EnemyBlast");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        EnemyBlast blast = go.AddComponent<EnemyBlast>();
        blast.radius = radius;
        blast.delay = Mathf.Max(0.05f, delay);
        blast.damage = damage;
        blast.edge = MakeRing(go.transform, "Edge", 0.08f);
        blast.grow = MakeRing(go.transform, "Grow", 0.14f);
        SetCircle(blast.edge, radius);
        SetCircle(blast.grow, 0.05f);
        return blast;
    }

    private static LineRenderer MakeRing(Transform parent, string ringName, float width)
    {
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        GameObject go = new GameObject(ringName);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.material = lineMaterial;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = WarnColor;
        line.sortingOrder = 40;
        line.positionCount = Segments;
        return line;
    }

    private static void SetCircle(LineRenderer line, float r)
    {
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.1f));
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (!HasExploded)
        {
            float t = Mathf.Clamp01(timer / delay);
            SetCircle(grow, Mathf.Max(0.05f, radius * t));
            Color c = WarnColor;
            c.a = 0.45f + 0.55f * t;
            edge.startColor = edge.endColor = c;
            grow.startColor = grow.endColor = c;
            if (timer >= delay) Explode();
            return;
        }

        // 爆炸後閃一下白色再消失
        float f = (timer - delay) / FadeTime;
        if (f >= 1f)
        {
            Destroy(gameObject);
            return;
        }
        Color fade = Color.Lerp(Color.white, WarnColor, f);
        fade.a = 1f - f;
        edge.startColor = edge.endColor = fade;
        grow.startColor = grow.endColor = fade;
        edge.startWidth = edge.endWidth = Mathf.Lerp(0.35f, 0.05f, f);
    }

    private void Explode()
    {
        HasExploded = true;
        Color fire = blastColor;
        UltFx.Blast(transform.position, radius, fire);
        if (pillar) UltFx.Glow("pillar", (Vector2)transform.position + Vector2.up * radius * 2f, 1f, fire, 0.45f)
            .Stretch(new Vector2(radius * 1.8f, radius * 0.4f), new Vector2(radius * 0.6f, radius * 1.05f)).Fade(0f, 0.35f).Order(61);
        Sfx.Play("explode", 0.7f);

        PlayerController controller = EnemyHazard.Player;
        if (controller == null) return;
        // 玩家身體大約半格，所以加一點點
        if (Vector2.Distance(controller.transform.position, transform.position) > radius + EnemyHazard.PlayerRadius) return;
        HitPlayer = true;
        controller.TakeDamage_P(damage);
    }
}

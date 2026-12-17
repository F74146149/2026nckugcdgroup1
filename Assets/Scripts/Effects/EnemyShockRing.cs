using UnityEngine;

/// <summary>
/// 敵人的震波（組員 E）：一圈震波從中間往外擴散，碰到就受傷。
/// 圈上有缺口，玩家要從缺口穿過去（缺口的位置會先用綠色的線提示）。
/// </summary>
public class EnemyShockRing : MonoBehaviour
{
    private const int Points = 60;
    private const float HalfThickness = 0.35f;
    private static readonly Color SafeColor = new Color(0.45f, 1f, 0.6f);

    private LineRenderer[] arcs;
    private LineRenderer[] hints;
    private Vector2 center;
    private float maxRadius;
    private float speed;
    private float warn;
    private float gapStart;
    private float gapWidth;
    private int gaps;
    private int damage;
    private Color color;
    private float timer;
    private bool done;

    public float Radius { get; private set; }
    public bool HitPlayer { get; private set; }

    /// <summary>gapAngle = 第一個缺口的中間朝幾度，gapWidth = 缺口幾度寬，gaps = 幾個缺口（平均分布）</summary>
    public static EnemyShockRing Spawn(Vector2 center, float maxRadius, float speed, float warn, int damage,
                                       float gapAngle, float gapWidth, int gaps, Color color)
    {
        GameObject go = new GameObject("EnemyShockRing");
        EnemyShockRing ring = go.AddComponent<EnemyShockRing>();
        ring.center = center;
        ring.maxRadius = maxRadius;
        ring.speed = speed;
        ring.warn = warn;
        ring.damage = damage;
        ring.gapStart = gapAngle - gapWidth * 0.5f;
        ring.gapWidth = gapWidth;
        ring.gaps = Mathf.Max(1, gaps);
        ring.color = color;
        ring.arcs = new LineRenderer[ring.gaps];
        ring.hints = new LineRenderer[ring.gaps];
        for (int i = 0; i < ring.gaps; i++)
        {
            LineRenderer arc = EnemyHazard.Line(go.transform, "Arc", Points, 0.9f, 45);
            arc.sharedMaterial = UltFx.BeamMaterial;
            arc.textureMode = LineTextureMode.Tile;
            arc.textureScale = new Vector2(0.4f, 1f);
            arc.startColor = arc.endColor = color;
            arc.enabled = false;
            ring.arcs[i] = arc;

            // 缺口的提示：一條從中間往外、越來越寬的淡綠色
            LineRenderer hint = EnemyHazard.Line(go.transform, "Gap", 2, 0.1f, 39);
            float a = (gapAngle + i * 360f / ring.gaps) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float reach = Mathf.Min(maxRadius, 8f);
            hint.SetPosition(0, center + dir * 0.8f);
            hint.SetPosition(1, center + dir * reach);
            hint.startWidth = 0.8f * 2f * Mathf.Tan(gapWidth * 0.5f * Mathf.Deg2Rad) * 0.8f;
            hint.endWidth = reach * 2f * Mathf.Tan(gapWidth * 0.5f * Mathf.Deg2Rad) * 0.8f;
            ring.hints[i] = hint;
        }
        ring.Radius = 0.5f;
        ring.Draw();
        return ring;
    }

    /// <summary>這個方向是不是缺口</summary>
    public bool IsGap(float degrees)
    {
        float step = 360f / gaps;
        return Mathf.Repeat(degrees - gapStart, step) <= gapWidth;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer >= warn)
        {
            if (!arcs[0].enabled)
            {
                foreach (LineRenderer arc in arcs) arc.enabled = true;
                Sfx.Play("slam", 0.8f);
                GameFeel.Shake(0.18f, 0.25f);
                UltFx.Blast(center, 1.6f, color);
            }
            Radius += speed * Time.deltaTime;
            if (Radius >= maxRadius)
            {
                Destroy(gameObject);
                return;
            }
            TryHit();
        }
        Draw();
    }

    private void TryHit()
    {
        if (done) return;
        PlayerController player = EnemyHazard.Player;
        if (player == null) return;
        Vector2 to = (Vector2)player.transform.position - center;
        if (Mathf.Abs(to.magnitude - Radius) > HalfThickness + EnemyHazard.PlayerRadius * 0.5f) return;
        if (IsGap(Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg)) return;
        done = true;   // 一圈只會打到一次
        HitPlayer = true;
        player.TakeDamage_P(damage);
    }

    private void Draw()
    {
        float hintAlpha = timer < warn ? 0.22f * Mathf.Clamp01(timer / Mathf.Max(0.01f, warn * 0.6f)) : Mathf.Max(0f, 0.22f - (timer - warn) * 0.25f);
        foreach (LineRenderer hint in hints)
        {
            Color h = SafeColor;
            h.a = hintAlpha;
            hint.startColor = hint.endColor = h;
        }

        Color c = color;
        c.a = Mathf.Clamp01((maxRadius - Radius) / 2.5f);
        for (int g = 0; g < gaps; g++)
        {
            LineRenderer arc = arcs[g];
            arc.startColor = arc.endColor = c;
            float from = gapStart + gapWidth + g * 360f / gaps;
            float sweep = 360f / gaps - gapWidth;
            for (int i = 0; i < Points; i++)
            {
                float a = (from + sweep * i / (Points - 1f)) * Mathf.Deg2Rad;
                arc.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Radius);
            }
        }
    }
}

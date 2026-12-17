using UnityEngine;

/// <summary>
/// 敵人的光束（組員 E）：先出現紅色的細線和寬寬的淡紅色範圍，時間到才射出光束，碰到的玩家會受傷。
/// spin 不是 0 的話，射出後會慢慢旋轉，玩家要跟著繞圈閃。
/// </summary>
public class EnemyBeam : MonoBehaviour
{
    private const float FadeTime = 0.25f;

    private LineRenderer line;    // 中間的細線
    private LineRenderer area;    // 會打到的範圍
    private LineRenderer turnHint;// 會往哪邊轉
    private FxBeam beam;
    private Vector2 origin;
    private Transform follow;
    private bool hasFollow;
    private float angle;
    private float spin;
    private float length;
    private float width;
    private float warn;
    private float active;
    private int damage;
    private float timer;
    private bool fired;

    public bool IsActive => fired && timer < warn + active;
    /// <summary>有沒有打到玩家（測試用）</summary>
    public bool HitPlayer { get; private set; }

    public static EnemyBeam Spawn(Vector2 origin, float angle, float length, float width, float warn, float active,
                                  int damage, Color color, float spin = 0f, Transform follow = null)
    {
        GameObject go = new GameObject("EnemyBeam");
        EnemyBeam b = go.AddComponent<EnemyBeam>();
        b.origin = origin;
        b.angle = angle;
        b.length = length;
        b.width = width;
        b.warn = Mathf.Max(0.1f, warn);
        b.active = active;
        b.damage = damage;
        b.spin = spin;
        b.follow = follow;
        b.hasFollow = follow != null;
        b.area = EnemyHazard.Line(go.transform, "Area", 2, width, 39);
        b.line = EnemyHazard.Line(go.transform, "Line", 2, 0.06f, 40);
        if (spin != 0f) b.turnHint = EnemyHazard.Line(go.transform, "Turn", 12, 0.07f, 40);
        b.beam = FxBeam.Create(color, 60);
        b.beam.transform.SetParent(go.transform, false);
        b.beam.gameObject.SetActive(false);
        b.Draw();
        return b;
    }

    private Vector2 End => origin + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * length;

    private void Update()
    {
        if (hasFollow)
        {
            // 放光束的 Boss 死了，光束也消失
            if (follow == null) { Destroy(gameObject); return; }
            origin = follow.position;
        }

        timer += Time.deltaTime;
        if (!fired && timer >= warn)
        {
            fired = true;
            line.enabled = area.enabled = false;
            if (turnHint != null) turnHint.enabled = false;
            beam.gameObject.SetActive(true);
            Sfx.Play("beam", 0.7f);
            GameFeel.Shake(0.12f, 0.2f);
            UltFx.SparksTowards(origin, End - origin, 20f, EnemyHazard.WarnColor, 8, 8f, 0.4f);
        }
        if (timer >= warn + active + FadeTime)
        {
            Destroy(gameObject);
            return;
        }
        if (IsActive)
        {
            angle += spin * Time.deltaTime;
            TryHit();
        }
        Draw();
    }

    private void TryHit()
    {
        PlayerController player = EnemyHazard.Player;
        if (player == null) return;
        if (EnemyHazard.DistanceToLine(player.transform.position, origin, End) > width * 0.5f + EnemyHazard.PlayerRadius * 0.6f) return;
        HitPlayer = true;
        player.TakeDamage_P(damage);
    }

    private void Draw()
    {
        if (!fired)
        {
            float t = Mathf.Clamp01(timer / warn);
            Color c = EnemyHazard.WarnColor;
            c.a = 0.5f + 0.5f * t;
            line.startColor = line.endColor = c;
            c.a = Mathf.Lerp(0.05f, 0.28f, t);
            area.startColor = area.endColor = c;
            area.startWidth = area.endWidth = width * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
            line.SetPosition(0, origin); line.SetPosition(1, End);
            area.SetPosition(0, origin); area.SetPosition(1, End);
            if (turnHint != null)
            {
                // 小弧線：光束等一下往這邊轉
                c.a = 0.8f * t;
                turnHint.startColor = c;
                c.a = 0f;
                turnHint.endColor = c;
                for (int i = 0; i < turnHint.positionCount; i++)
                {
                    float a = (angle + Mathf.Sign(spin) * 28f * i / (turnHint.positionCount - 1f)) * Mathf.Deg2Rad;
                    turnHint.SetPosition(i, origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.6f);
                }
            }
            return;
        }

        float since = timer - warn;
        float open = Mathf.Clamp01(since / 0.08f);
        float close = 1f - Mathf.Clamp01((since - active) / FadeTime);
        beam.Set(origin, End, width * open * Mathf.Lerp(0.2f, 1f, close), close);
    }
}

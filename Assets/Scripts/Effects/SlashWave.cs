using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 劍氣（組員 E）：往前飛的半月形劍氣，穿過路上所有敵人（同一隻只打一次），
/// 碰到牆或石頭就消失，飛一段距離後慢慢變淡消失。
/// 用 SlashWave.Spawn(位置, 方向, 傷害, 顏色) 產生。
/// </summary>
public class SlashWave : MonoBehaviour
{
    private const float Speed = 12f;
    private const float Lifetime = 0.75f;      // 大約飛 9 格
    private const float ArcRadius = 1.1f;      // 半月的大小
    private const float ArcHalfAngle = 65f;    // 半月張開的角度
    private const float HitRadius = 0.9f;
    private const int Points = 20;

    private static Material lineMaterial;
    private static readonly ContactFilter2D Solid = new ContactFilter2D { useTriggers = false };

    private readonly List<Collider2D> found = new List<Collider2D>();
    private readonly HashSet<EnemyController> hit = new HashSet<EnemyController>();

    private Vector2 direction;
    private float damage;
    private Color color;
    private float age;
    private LineRenderer line;

    public int EnemiesHit => hit.Count;

    public static SlashWave Spawn(Vector2 position, Vector2 direction, float damage, Color color)
    {
        GameObject go = new GameObject("SlashWave");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        SlashWave wave = go.AddComponent<SlashWave>();
        wave.direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
        wave.damage = damage;
        wave.color = color;
        wave.Build();
        Sfx.Play("wave");
        return wave;
    }

    private void Build()
    {
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));

        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.material = lineMaterial;
        line.sortingOrder = 60;
        line.numCapVertices = 4;
        line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.5f, 0.28f), new Keyframe(1f, 0.02f));
        line.positionCount = Points;
        // 半月弧：凸的那邊朝前
        for (int i = 0; i < Points; i++)
        {
            float a = Mathf.Lerp(-ArcHalfAngle, ArcHalfAngle, i / (float)(Points - 1)) * Mathf.Deg2Rad;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * ArcRadius - ArcRadius * 0.6f, Mathf.Sin(a) * ArcRadius, -0.1f));
        }
        SetAlpha(1f);
    }

    private void SetAlpha(float alpha)
    {
        Color c = color;
        c.a = alpha;
        line.startColor = c;
        line.endColor = c;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(direction * Speed * Time.deltaTime);
        float t = age / Lifetime;
        SetAlpha(t < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.6f) / 0.4f));

        Physics2D.OverlapCircle(transform.position, HitRadius, Solid, found);
        foreach (Collider2D col in found)
        {
            EnemyController enemy = col.GetComponentInParent<EnemyController>();
            if (enemy != null)
            {
                if (!hit.Add(enemy)) continue;
                float dealt = DamageCalculator.Calculate(damage, out bool isCrit);
                enemy.Knockback();
                enemy.TakeDamage_E(dealt);
                HitEffects.EnemyHit(enemy.gameObject, dealt, isCrit);
            }
            else if (col.CompareTag("Wall") && Vector2.Distance(col.ClosestPoint(transform.position), transform.position) < 0.35f)
            {
                Destroy(gameObject);   // 撞到牆、石頭
                return;
            }
        }
    }
}

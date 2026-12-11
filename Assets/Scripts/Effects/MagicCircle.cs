using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 法器的法陣（組員 E）：放在地上，內圈慢慢長到外圈（倒數），長滿就爆炸，
/// 打到圓圈裡所有的敵人（套用攻擊力、爆擊），然後閃一下消失。
/// 用 MagicCircle.Spawn(位置, 半徑, 幾秒後爆炸, 傷害, 顏色) 產生。
/// </summary>
public class MagicCircle : MonoBehaviour
{
    private const float FadeTime = 0.25f;
    private const int Segments = 48;

    private static Material lineMaterial;

    private float radius;
    private float delay;
    private float damage;
    private Color color;
    private float timer;
    private LineRenderer outer;
    private LineRenderer inner;

    public bool HasExploded { get; private set; }
    public float Radius => radius;
    /// <summary>爆炸打到幾隻敵人</summary>
    public int EnemiesHit { get; private set; }

    public static MagicCircle Spawn(Vector2 position, float radius, float delay, float damage, Color color)
    {
        GameObject go = new GameObject("MagicCircle");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        MagicCircle circle = go.AddComponent<MagicCircle>();
        circle.radius = Mathf.Max(0.1f, radius);
        circle.delay = Mathf.Max(0f, delay);
        circle.damage = damage;
        circle.color = color;
        circle.Build();
        return circle;
    }

    private void Build()
    {
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        outer = MakeRing("Outer", 0.06f);
        inner = MakeRing("Inner", 0.04f);
        SetCircle(outer, radius);
        SetCircle(inner, 0.01f);
    }

    private LineRenderer MakeRing(string name, float width)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(transform, false);
        LineRenderer lr = child.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.material = lineMaterial;
        lr.startWidth = lr.endWidth = width;
        lr.startColor = lr.endColor = color;
        lr.sortingOrder = 50;
        lr.positionCount = Segments;
        return lr;
    }

    private static void SetCircle(LineRenderer lr, float r)
    {
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.1f));
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (!HasExploded)
        {
            // 倒數：內圈從中間長到外圈
            float p = delay > 0f ? Mathf.Clamp01(timer / delay) : 1f;
            SetCircle(inner, Mathf.Max(0.01f, radius * p));
            if (timer >= delay) Explode();
            return;
        }

        // 爆炸後閃白再淡出
        float f = Mathf.Clamp01((timer - delay) / FadeTime);
        Color c = Color.Lerp(Color.white, color, f);
        c.a = 1f - f;
        outer.startColor = outer.endColor = c;
        inner.startColor = inner.endColor = c;
        if (f >= 1f) Destroy(gameObject);
    }

    private void Explode()
    {
        HasExploded = true;
        SetCircle(inner, radius);
        outer.startWidth = outer.endWidth = 0.18f;
        inner.startWidth = inner.endWidth = 0.12f;

        var hit = new HashSet<EnemyController>();
        foreach (Collider2D col in Physics2D.OverlapCircleAll(transform.position, radius))
        {
            if (col.isTrigger) continue;   // 只看敵人的身體
            EnemyController enemy = col.GetComponentInParent<EnemyController>();
            if (enemy == null || !hit.Add(enemy)) continue;

            float dealt = DamageCalculator.Calculate(damage, out bool isCrit);
            enemy.TakeDamage_E(dealt);
            HitEffects.EnemyHit(enemy.gameObject, dealt, isCrit);
        }
        EnemiesHit = hit.Count;
    }
}

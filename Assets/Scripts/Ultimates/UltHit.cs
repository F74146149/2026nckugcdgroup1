using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 大招打敵人用的（組員 E）：圓形、長條、單一目標。都會套用攻擊力加成和爆擊。
/// </summary>
public static class UltHit
{
    private static readonly ContactFilter2D Solid = new ContactFilter2D { useTriggers = false };
    private static readonly List<Collider2D> found = new List<Collider2D>();
    private static readonly HashSet<EnemyController> hit = new HashSet<EnemyController>();

    /// <summary>總共造成多少傷害、打到幾次（測試用）</summary>
    public static float TotalDamage { get; private set; }
    public static int TotalHits { get; private set; }

    public static void ResetCounters()
    {
        TotalDamage = 0f;
        TotalHits = 0;
    }

    /// <summary>圓形範圍，回傳打到幾隻</summary>
    public static int Circle(Vector2 center, float radius, float damage, bool knockback = false)
    {
        Physics2D.OverlapCircle(center, radius, Solid, found);
        return HitAll(damage, knockback);
    }

    /// <summary>從 a 到 b 的長條</summary>
    public static int Line(Vector2 a, Vector2 b, float halfWidth, float damage, bool knockback = false)
    {
        Vector2 d = b - a;
        Physics2D.OverlapBox((a + b) * 0.5f, new Vector2(d.magnitude, halfWidth * 2f), Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, Solid, found);
        return HitAll(damage, knockback);
    }

    private static int HitAll(float damage, bool knockback)
    {
        hit.Clear();
        foreach (Collider2D col in found)
        {
            EnemyController enemy = col.GetComponentInParent<EnemyController>();
            if (enemy != null) hit.Add(enemy);
        }
        foreach (EnemyController enemy in hit) One(enemy, damage, knockback);
        return hit.Count;
    }

    public static void One(EnemyController enemy, float damage, bool knockback = false)
    {
        if (enemy == null) return;
        float dealt = Mathf.Max(1f, Mathf.Round(DamageCalculator.Calculate(damage, out bool isCrit)));
        TotalDamage += dealt;
        TotalHits++;
        if (knockback) enemy.Knockback();
        else enemy.Hold(0.25f);   // 被大招打中會頓住一下，不會走出範圍
        enemy.TakeDamage_E(dealt, true);
        HitEffects.EnemyHit(enemy.gameObject, dealt, isCrit, 0.9f);
    }

    /// <summary>範圍裡還活著的敵人，離中心近的排前面</summary>
    public static List<EnemyController> EnemiesNear(Vector2 center, float radius)
    {
        Physics2D.OverlapCircle(center, radius, Solid, found);
        var list = new List<EnemyController>();
        foreach (Collider2D col in found)
        {
            EnemyController enemy = col.GetComponentInParent<EnemyController>();
            if (enemy != null && enemy.currentHealth > 0f && !list.Contains(enemy)) list.Add(enemy);
        }
        list.Sort((x, y) => ((Vector2)x.transform.position - center).sqrMagnitude.CompareTo(((Vector2)y.transform.position - center).sqrMagnitude));
        return list;
    }
}

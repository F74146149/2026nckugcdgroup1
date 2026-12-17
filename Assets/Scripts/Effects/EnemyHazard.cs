using UnityEngine;

/// <summary>
/// 敵人範圍攻擊的共用部分（組員 E）：找玩家、扣血、畫預警用的線。
/// 所有招式都一樣：先出現紅色預警（打不到人），時間到才真的攻擊。
/// </summary>
public static class EnemyHazard
{
    public static readonly Color WarnColor = new Color(1f, 0.25f, 0.15f);
    /// <summary>玩家身體大約的半徑（格）</summary>
    public const float PlayerRadius = 0.3f;

    private static PlayerController player;

    public static PlayerController Player
    {
        get
        {
            if (player == null)
            {
                GameObject found = GameObject.FindWithTag("Player");
                if (found != null) player = found.GetComponent<PlayerController>();
            }
            return player;
        }
    }

    /// <summary>點 p 到線段 a–b 的距離</summary>
    public static float DistanceToLine(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    public static LineRenderer Line(Transform parent, string name, int points, float width, int order = 40, bool loop = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = loop;
        line.sharedMaterial = UltFx.SolidMaterial;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = WarnColor;
        line.sortingOrder = order;
        line.positionCount = points;
        return line;
    }
}

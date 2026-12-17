using UnityEngine;

/// <summary>
/// 敵人的扇形攻擊（組員 E）：先出現紅色扇形，時間到揮出一道大斬擊，站在扇形裡的玩家會受傷。
/// </summary>
public class EnemyCone : MonoBehaviour
{
    private const int Segments = 28;

    private Mesh mesh;
    private MeshRenderer fill;
    private LineRenderer edge;
    private Vector2 origin;
    private Vector2 direction;
    private float radius;
    private float halfAngle;
    private float delay;
    private int damage;
    private Color color;
    private bool flip;
    private float timer;
    private MaterialPropertyBlock block;

    public bool HitPlayer { get; private set; }

    public static EnemyCone Spawn(Vector2 origin, Vector2 direction, float radius, float angle, float delay, int damage, Color color, bool flip = false)
    {
        GameObject go = new GameObject("EnemyCone");
        go.transform.position = new Vector3(origin.x, origin.y, 0f);
        EnemyCone cone = go.AddComponent<EnemyCone>();
        cone.origin = origin;
        cone.direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        cone.radius = radius;
        cone.halfAngle = angle * 0.5f;
        cone.delay = Mathf.Max(0.05f, delay);
        cone.damage = damage;
        cone.color = color;
        cone.flip = flip;
        cone.Build();
        return cone;
    }

    private void Build()
    {
        float middle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        var vertices = new Vector3[Segments + 2];
        var triangles = new int[Segments * 3];
        edge = EnemyHazard.Line(transform, "Edge", Segments + 2, 0.08f, 40, true);
        edge.SetPosition(0, origin);
        for (int i = 0; i <= Segments; i++)
        {
            float a = (middle - halfAngle + 2f * halfAngle * i / Segments) * Mathf.Deg2Rad;
            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            vertices[i + 1] = p;
            edge.SetPosition(i + 1, origin + p);
            if (i < Segments)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 2;
                triangles[i * 3 + 2] = i + 1;
            }
        }
        mesh = new Mesh { vertices = vertices, triangles = triangles };
        GameObject go = new GameObject("Fill");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        fill = go.AddComponent<MeshRenderer>();
        fill.sharedMaterial = UltFx.SolidMaterial;
        fill.sortingOrder = 39;
        SetColors(0f);
    }

    private void SetColors(float t)
    {
        Color c = EnemyHazard.WarnColor;
        c.a = 0.5f + 0.5f * t;
        edge.startColor = edge.endColor = c;
        c.a = Mathf.Lerp(0.06f, 0.3f, t);
        // Mesh 沒有自己的顏色，整片設成一樣
        var colors = new Color[Segments + 2];
        for (int i = 0; i < colors.Length; i++) colors[i] = c;
        mesh.colors = colors;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (timer < delay)
        {
            SetColors(timer / delay);
            return;
        }

        Sfx.Play("swing_heavy");
        GameFeel.Shake(0.16f, 0.2f);
        // 一道大斬擊
        float middle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        float side = flip ? -1f : 1f;
        UltFx.Glow("crescent", origin, radius * 2f, color, 0.3f).Turn(middle - side * 35f, side * 260f).Size(radius * 1.5f, radius * 2.15f).Fade(0f, 0.22f).Order(62);
        UltFx.SparksTowards(origin + direction * radius * 0.6f, direction, halfAngle, color, 14, 8f, 0.4f);

        PlayerController player = EnemyHazard.Player;
        if (player != null)
        {
            Vector2 to = (Vector2)player.transform.position - origin;
            bool near = to.magnitude <= radius + EnemyHazard.PlayerRadius;
            if (near && (to.magnitude < 0.6f || Vector2.Angle(direction, to) <= halfAngle + 4f))
            {
                HitPlayer = true;
                player.TakeDamage_P(damage);
            }
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}

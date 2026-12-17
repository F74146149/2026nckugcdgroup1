using UnityEngine;

/// <summary>
/// 只會炸到敵人的爆炸（組員 E）：爆炸甲蟲被玩家打死時用。等一下下才炸，連環爆才看得出來。
/// </summary>
public class FriendlyBlast : MonoBehaviour
{
    private static readonly Color BlastColor = new Color(0.45f, 1f, 0.75f);

    private float radius;
    private float timer;
    private float damage;

    public static void Spawn(Vector2 position, float radius, float delay, float damage)
    {
        GameObject go = new GameObject("FriendlyBlast");
        go.transform.position = position;
        FriendlyBlast blast = go.AddComponent<FriendlyBlast>();
        blast.radius = radius;
        blast.timer = delay;
        blast.damage = damage;
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Vector2 center = transform.position;
        UltFx.Blast(center, radius, BlastColor);
        UltFx.Glow("cracks", center, radius * 2f, BlastColor, 0.6f).Turn(Random.Range(0f, 360f)).Fade(0f, 0.5f).Order(37);
        Sfx.Play("explode", 0.6f, 0.1f);
        float dealt = Mathf.Max(1f, Mathf.Round(damage));
        foreach (EnemyController enemy in UltHit.EnemiesNear(center, radius))
        {
            enemy.TakeDamage_E(dealt, true);
            HitEffects.EnemyHit(enemy.gameObject, dealt, false, 0.3f);
        }
        Destroy(gameObject);
    }
}

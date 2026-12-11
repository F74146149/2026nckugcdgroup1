using UnityEngine;

// 類別名稱要跟檔名（ProjectileController.cs）一樣，Unity 才找得到這支程式
public class ProjectileController : MonoBehaviour
{
    private Rigidbody2D rb;
    [SerializeField]private int damage = 3;
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    
    void Update()
    {
        
    }

    // 弓、弩射出來的箭可以指定傷害；沒指定就用 Prefab 上的 damage（槍）
    private float damageOverride = -1f;

    public void Launch(Vector2 direction,float speed)
    {
        rb.linearVelocity = direction.normalized * speed;
    }

    /// <summary>
    /// 弓、弩用：指定傷害和顏色，子彈會轉向飛行方向、變成細長的箭，5 秒後自動消失（組員 E）
    /// </summary>
    public void Launch(Vector2 direction, float speed, float arrowDamage, Color color)
    {
        damageOverride = arrowDamage;
        Launch(direction, speed);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        transform.localScale = new Vector3(0.7f, 0.15f, 1f);

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = color;

        Destroy(gameObject, 5f);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        EnemyController enemy = collision.GetComponentInParent<EnemyController>();

        if (enemy != null)
        {
            // 套用被動能力（攻擊力、爆擊）後的傷害（組員 E 的 DamageCalculator）
            float baseDamage = damageOverride >= 0f ? damageOverride : damage;
            float dealt = DamageCalculator.Calculate(baseDamage, out bool isCrit);
            enemy.TakeDamage_E(dealt);
            HitEffects.EnemyHit(enemy.gameObject, dealt, isCrit);

            Destroy(gameObject);
        } else if (collision.CompareTag("Wall"))
        {
            Destroy(gameObject);
        }
    }
}

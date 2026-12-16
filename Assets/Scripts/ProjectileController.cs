using System.Collections.Generic;
using UnityEngine;

// 類別名稱要跟檔名（ProjectileController.cs）一樣，Unity 才找得到這支程式
public class ProjectileController : MonoBehaviour
{
    private Rigidbody2D rb;
    [SerializeField]private int damage = 3;
    [Tooltip("弓、弩、飛刀射出去時換成這張箭的圖（箭頭朝右，灰白色，會染成武器的顏色）")]
    [SerializeField]private Sprite arrowSprite;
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

    // 貫穿箭：打中敵人不會消失，穿過去繼續飛（同一隻只打一次）
    private bool pierce;
    private readonly HashSet<EnemyController> pierced = new HashSet<EnemyController>();

    /// <summary>
    /// 弓、弩、飛刀用：指定傷害和顏色，子彈會轉向飛行方向、變成細長的箭，5 秒後自動消失（組員 E）
    /// size = 大小倍率，piercing = 穿過敵人
    /// </summary>
    public void Launch(Vector2 direction, float speed, float arrowDamage, Color color, float size = 1f, bool piercing = false)
    {
        pierce = piercing;
        damageOverride = arrowDamage;
        Launch(direction, speed);

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        transform.localScale = new Vector3(0.7f * size, 0.15f * size, 1f);

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = color;
            if (arrowSprite != null)
            {
                // 上面的大小是給碰撞用的，圖片自己拉成 0.95 x 0.3 格
                sr.sprite = arrowSprite;
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = new Vector2(1.35f, 2f);
            }
        }

        Destroy(gameObject, 5f);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        EnemyController enemy = collision.GetComponentInParent<EnemyController>();

        if (enemy != null)
        {
            // 套用被動能力（攻擊力、爆擊）後的傷害（組員 E 的 DamageCalculator）
            float baseDamage = damageOverride >= 0f ? damageOverride : damage;
            if (pierce && !pierced.Add(enemy)) return;   // 貫穿時同一隻只打一次
            float dealt = DamageCalculator.Calculate(baseDamage, out bool isCrit);
            enemy.TakeDamage_E(dealt);
            HitEffects.EnemyHit(enemy.gameObject, dealt, isCrit);

            if (!pierce) Destroy(gameObject);
        } else if (collision.CompareTag("Wall"))
        {
            Destroy(gameObject);
        }
    }
}

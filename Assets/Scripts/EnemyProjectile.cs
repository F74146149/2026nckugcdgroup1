using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyProjectile : MonoBehaviour
{
    private int damage;

    public void Launch(Vector2 direction, float speed, int shotDamage)
    {
        damage = shotDamage;
        GetComponent<Rigidbody2D>().linearVelocity = direction.normalized * speed;
        Destroy(gameObject, 3f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<EnemyController>() != null)
            return;

        // 只有打到玩家的「身體」才扣血。
        // 玩家的劍（攻擊判定）是掛在玩家底下的 Trigger，以前用 GetComponentInParent 會把「打到劍」也算成打到玩家。
        PlayerController player = null;
        if (!other.isTrigger && other.attachedRigidbody != null)
            player = other.attachedRigidbody.GetComponent<PlayerController>();

        if (player != null)
        {
            player.TakeDamage_P(damage);
            Destroy(gameObject);
        }
        else if (other.CompareTag("Wall") ||
                 other.gameObject.layer == LayerMask.NameToLayer("Wall"))
        {
            Destroy(gameObject);
        }
    }
}
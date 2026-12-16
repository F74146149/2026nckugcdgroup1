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

    /// <summary>被玩家的近戰武器砍掉（組員 E）</summary>
    public void CutDown()
    {
        Cuts++;
        DeathBurst.Spawn(transform.position, new Color(1f, 0.6f, 0.3f), 5, 0.5f);
        Sfx.Play("hit", 0.4f);
        Destroy(gameObject);
    }

    /// <summary>砍掉過幾顆（測試用）</summary>
    public static int Cuts { get; private set; }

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
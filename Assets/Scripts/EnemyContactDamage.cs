using UnityEngine;

public class EnemyContactDamage : MonoBehaviour
{
    [Tooltip("扣幾格血（玩家基礎只有 3 格）")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float cooldown = 1f;

    private float nextHitTime;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (Time.time < nextHitTime)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
            return;

        nextHitTime = Time.time + cooldown;
        player.TakeDamage_P(damage);
    }
}
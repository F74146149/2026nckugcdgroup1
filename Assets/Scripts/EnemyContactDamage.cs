using UnityEngine;

public class EnemyContactDamage : MonoBehaviour
{
    [Tooltip("扣幾格血（玩家基礎只有 3 格）")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float cooldown = 1f;

    private float nextHitTime;
    private EnemyController owner;

    public int Damage => damage;

    /// <summary>難度提高時多扣幾格（GameManager 的難度曲線用）</summary>
    public void AddDamage(int extra)
    {
        damage = Mathf.Max(0, damage + extra);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (Time.time < nextHitTime)
            return;

        // 只算玩家的身體；玩家的劍（Trigger）碰到不算
        if (other.isTrigger)
            return;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
            return;

        // 剛被近戰打中、站不穩的敵人不會傷到玩家
        if (owner == null) owner = GetComponentInParent<EnemyController>();
        if (owner != null && owner.IsStaggered)
            return;

        nextHitTime = Time.time + cooldown;
        player.TakeDamage_P(damage);
    }
}
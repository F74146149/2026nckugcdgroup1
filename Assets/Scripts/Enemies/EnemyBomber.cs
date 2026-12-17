using UnityEngine;

/// <summary>
/// 爆炸甲蟲（組員 E）：跑得很快、血很少，衝到玩家旁邊就開始閃爍，接著爆炸。
///   開始閃爍後打退牠可以中斷引爆。
///   先把牠打死，爆炸會改成炸到旁邊的敵人（不會炸到玩家），可以一次炸一整群。
/// </summary>
public class EnemyBomber : EnemyBehaviour
{
    [Tooltip("離玩家幾格開始引爆")]
    [SerializeField] private float triggerRange = 1.7f;
    [SerializeField] private float blastRadius = 2.3f;
    [Tooltip("開始閃爍後幾秒爆炸")]
    [SerializeField] private float fuseTime = 0.65f;
    [Tooltip("被玩家打死時，對旁邊敵人的傷害 = 自己最大血量 x 這個數字")]
    [SerializeField] private float friendlyDamage = 2f;

    private EnemyBlast blast;
    private float explodeAt;
    private bool exploded;

    public override bool Busy => blast != null;

    public override void Tick(float distance)
    {
        if (blast == null)
        {
            if (distance <= triggerRange && Time.time >= nextAttack)
            {
                blast = EnemyBlast.Spawn(Me, blastRadius, fuseTime, Damage).Tint(new Color(1f, 0.4f, 0.2f));
                explodeAt = Time.time + fuseTime;
                Sfx.Play("ready", 0.5f);
                return;
            }
            enemy.WalkTo(Target, distance < 4f ? Speed * 1.15f : Speed);
            return;
        }

        // 閃爍，越來越快
        float left = explodeAt - Time.time;
        bool bright = Mathf.Repeat(left * Mathf.Lerp(18f, 8f, left / fuseTime), 1f) < 0.5f;
        // 一邊閃一邊繼續慢慢追，紅圈跟著牠走
        if (distance > 0.8f) enemy.WalkTo(Target, Speed * 0.55f);
        blast.transform.position = Me;
        enemy.SetTint(bright ? new Color(1f, 0.3f, 0.2f) : Color.white);
        if (left > 0f) return;

        exploded = true;
        blast = null;         // 讓它自己爆完，不要收掉
        enemy.SelfDestruct();
    }

    public override void Interrupt()
    {
        base.Interrupt();
        nextAttack = Time.time + 0.4f;
    }

    protected override void CancelWarnings()
    {
        base.CancelWarnings();
        if (blast != null && !blast.HasExploded) Destroy(blast.gameObject);
        blast = null;
    }

    public override void OnDied()
    {
        if (exploded) return;
        CancelWarnings();
        FriendlyBlast.Spawn(Me, blastRadius + 0.3f, 0.12f, enemy.MaxHealth * friendlyDamage);
    }
}

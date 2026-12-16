using System.Collections;
using UnityEngine;

/// <summary>
/// 近戰型 Boss「阿匹斯公牛」（組員 E）：
///   衝撞：先出現紅線預告方向，然後高速衝過去。撞到牆會暈 1.2 秒，是打牠的好機會
///   踩踏：玩家太近時，以自己為中心的紅圈爆炸
///   血量剩一半：連續衝 3 次，預告時間變短
/// </summary>
public class ChargerBoss : BossBase
{
    [Header("衝撞")]
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashTime = 0.8f;
    [Tooltip("衝之前紅線預告幾秒")]
    [SerializeField] private float aimTime = 0.8f;
    [Tooltip("撞到牆暈幾秒")]
    [SerializeField] private float stunTime = 1.2f;
    [SerializeField] private float stompRadius = 2.8f;

    private LineRenderer aimLine;
    private bool dashing;
    private bool hitWall;
    private bool lastWasStomp;

    /// <summary>衝了幾次、撞牆暈了幾次（測試用）</summary>
    public int Dashes { get; private set; }
    public int Stuns { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        GameObject go = new GameObject("AimLine");
        go.transform.SetParent(transform, false);
        aimLine = go.AddComponent<LineRenderer>();
        aimLine.useWorldSpace = true;
        aimLine.material = new Material(Shader.Find("Sprites/Default"));
        aimLine.sortingOrder = 30;
        aimLine.positionCount = 2;
        aimLine.enabled = false;
    }

    protected override IEnumerator Act()
    {
        yield return Chase(Enraged ? 0.6f : 1.2f, 2f);

        // 貼很近就踩地板，但不會連續踩兩次（下一輪一定是衝撞）
        if (ToPlayer.magnitude < stompRadius && !lastWasStomp)
        {
            lastWasStomp = true;
            yield return Stomp();
            yield break;
        }
        lastWasStomp = false;

        int dashes = Enraged ? 3 : 1;
        for (int i = 0; i < dashes; i++)
        {
            hitWall = false;
            yield return Dash(Enraged ? aimTime * 0.6f : aimTime);
            if (hitWall)
            {
                yield return Stun();
                yield break;   // 撞牆就中斷連續衝撞
            }
        }
        yield return new WaitForSeconds(0.6f);
    }

    private IEnumerator Stomp()
    {
        velocity = Vector2.zero;
        EnemyBlast.Spawn(rb.position, stompRadius, 0.7f, Damage);
        yield return new WaitForSeconds(0.7f);
        Sfx.Play("slam");
        GameFeel.Shake(0.2f, 0.25f);
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator Dash(float warnTime)
    {
        velocity = Vector2.zero;
        Vector2 dir = ToPlayer.normalized;
        float length = dashSpeed * dashTime;
        aimLine.enabled = true;
        for (float t = 0f; t < warnTime; t += Time.deltaTime)
        {
            // 最後 0.2 秒方向固定，這時候閃開就不會被撞到
            if (t < warnTime - 0.2f) dir = ToPlayer.normalized;
            float p = t / warnTime;
            aimLine.SetPosition(0, rb.position);
            aimLine.SetPosition(1, rb.position + dir * length);
            aimLine.startWidth = aimLine.endWidth = Mathf.Lerp(0.1f, 1.1f, p);
            aimLine.startColor = aimLine.endColor = new Color(1f, 0.2f, 0.1f, Mathf.Lerp(0.15f, 0.4f, p));
            Tint(Color.Lerp(baseColor, new Color(1f, 0.35f, 0.3f), p));
            yield return null;
        }
        aimLine.enabled = false;
        Tint(baseColor);

        Dashes++;
        Sfx.Play("dash");
        dashing = true;
        bool hitPlayer = false;
        for (float t = 0f; t < dashTime && !hitWall; t += Time.deltaTime)
        {
            velocity = dir * dashSpeed;
            // 撞到玩家（同一次衝撞只算一次；玩家也有 1 秒無敵時間）
            if (!hitPlayer && ToPlayer.magnitude < transform.lossyScale.x * 0.5f + 0.7f)
            {
                hitPlayer = true;
                PlayerController target = player != null ? player.GetComponent<PlayerController>() : null;
                if (target != null) target.TakeDamage_P(Damage);
            }
            yield return null;
        }
        dashing = false;
        velocity = Vector2.zero;
    }

    private IEnumerator Stun()
    {
        Stuns++;
        velocity = Vector2.zero;
        Sfx.Play("slam");
        GameFeel.Shake(0.25f, 0.3f);
        FloatingText.Spawn(transform.position + Vector3.up * 1.4f, "Stunned!", UIBuilder.Gold);
        for (float t = 0f; t < stunTime; t += Time.deltaTime)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 18f) * 7f);   // 暈頭轉向
            yield return null;
        }
        transform.rotation = Quaternion.identity;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (dashing && collision.collider.CompareTag("Wall")) hitWall = true;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        // 一開始就貼著牆往牆裡衝
        if (dashing && collision.collider.CompareTag("Wall") && collision.contactCount > 0 &&
            Vector2.Dot(collision.GetContact(0).normal, velocity.normalized) < -0.5f) hitWall = true;
    }
}

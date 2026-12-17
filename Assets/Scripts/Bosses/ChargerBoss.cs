using System.Collections;
using UnityEngine;

/// <summary>
/// 近戰型 Boss「阿匹斯公牛」（組員 E）：
///   衝撞：先出現紅線預告方向，然後高速衝過去。撞到牆會暈 1.2 秒，是打牠的好機會
///   踩踏：玩家太近時，以自己為中心的紅圈爆炸
///   地裂：好幾條爆炸往外裂開，朝玩家的方向延伸
///   落石：玩家附近一直掉石頭
///   震地：一圈一圈有缺口的震波，要從缺口穿過去
///   階段越後面：連續衝更多次、衝過的地方會爆炸、地裂和落石變多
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

    private static readonly Color FireColor = new Color(1f, 0.5f, 0.15f);
    private static readonly Color RockColor = new Color(1f, 0.75f, 0.4f);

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
        yield return Chase(1.1f * Rest, 2f);

        // 貼很近就踩地板，但不會連續踩兩次（下一輪一定是衝撞）
        if (ToPlayer.magnitude < stompRadius && !lastWasStomp)
        {
            lastWasStomp = true;
            Using("Stomp");
            yield return Stomp();
            yield break;
        }
        lastWasStomp = false;

        switch (NextAttack(5))
        {
            case 0:
            case 1: yield return Rampage(); break;   // 衝撞是主要的招式，比較常出現
            case 2: yield return Fissure(); break;
            case 3: yield return RockFall(); break;
            default: yield return Quake(); break;
        }
        yield return new WaitForSeconds(0.6f * Rest);
    }

    // 連續衝撞：階段 1 衝 2 次、階段 2 衝 3 次、階段 3 衝 4 次
    private IEnumerator Rampage()
    {
        Using("Rampage");
        int dashes = 1 + Phase;
        for (int i = 0; i < dashes; i++)
        {
            hitWall = false;
            yield return Dash(aimTime * (i == 0 ? 1f : 0.65f) * (Phase == 3 ? 0.8f : 1f));
            if (hitWall)
            {
                yield return Stun();
                yield break;   // 撞牆就中斷連續衝撞
            }
        }
    }

    // 地裂：一條一條爆炸從腳下往外延伸
    private IEnumerator Fissure()
    {
        Using("Fissure");
        velocity = Vector2.zero;
        int lines = Phase == 1 ? 3 : Phase == 2 ? 5 : 8;
        float spread = Phase == 3 ? 315f : 35f * (lines - 1);
        float middle = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg;
        Tint(FireColor);
        UltFx.Gather(rb.position, 3f, FireColor, 18, 0.5f);
        yield return new WaitForSeconds(0.35f);
        Tint(baseColor);
        Sfx.Play("slam");
        GameFeel.Shake(0.25f, 0.4f);
        UltFx.Glow("cracks", rb.position, 5f, FireColor, 1.4f).Size(2f, 6f).Fade(0f, 0.8f).Order(38);
        for (int i = 0; i < lines; i++)
        {
            Vector2 dir = Direction(middle - spread * 0.5f + spread * i / (lines - 1f));
            for (int k = 0; k < 8; k++)
                EnemyBlast.Spawn(rb.position + dir * (2f + k * 1.7f), 1f, 0.55f + k * 0.11f, Damage).Tint(FireColor).Pillar();
        }
        yield return new WaitForSeconds(1.2f);
    }

    // 落石
    private IEnumerator RockFall()
    {
        Using("RockFall");
        velocity = Vector2.zero;
        Sfx.Play("boss_roar", 0.6f);
        int rocks = 8 + Phase * 4;
        for (int i = 0; i < rocks; i++)
        {
            // 每三顆有一顆瞄準玩家
            Vector2 target = rb.position + ToPlayer + (i % 3 == 0 ? Vector2.zero : Random.insideUnitCircle * 5f);
            EnemyBlast.Spawn(target, 1.45f, 0.85f, Damage).Tint(RockColor);
            UltFx.Solid("puff", target, 3f, new Color(0.45f, 0.36f, 0.26f, 0.7f), 0.7f).Size(1.2f, 4f).Fade(0f, 0.5f).Wait(0.85f).Order(36);
            yield return new WaitForSeconds(0.13f);
        }
        yield return new WaitForSeconds(0.6f);
    }

    // 震地：連續跺腳
    private IEnumerator Quake()
    {
        Using("Quake");
        velocity = Vector2.zero;
        Tint(FireColor);
        yield return ShockRings(1 + Phase, 1.05f - Phase * 0.1f, 7f, 62f, 2, FireColor);
        Tint(baseColor);
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator Stomp()
    {
        velocity = Vector2.zero;
        EnemyBlast.Spawn(rb.position, stompRadius, 0.7f, Damage).Tint(FireColor);
        yield return new WaitForSeconds(0.7f);
        Sfx.Play("slam");
        GameFeel.Shake(0.2f, 0.25f);
        UltFx.Glow("cracks", rb.position, stompRadius * 2f, FireColor, 0.9f).Size(stompRadius, stompRadius * 2.2f).Fade(0f, 0.6f).Order(38);
        yield return new WaitForSeconds(0.5f * Rest);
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
        float nextTrail = 0.1f;
        for (float t = 0f; t < dashTime && !hitWall; t += Time.deltaTime)
        {
            velocity = dir * dashSpeed;
            // 殘影；階段 2 以後衝過的地方會爆炸
            if (t >= nextTrail)
            {
                nextTrail = t + 0.12f;
                UltFx.Ghost(sprite, rb.position, new Color(1f, 0.4f, 0.2f, 0.5f), 0.3f).Order(0);
                if (Phase >= 2) EnemyBlast.Spawn(rb.position, 1.1f, 0.65f, Damage).Tint(FireColor).Pillar();
            }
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

using System.Collections;
using UnityEngine;

/// <summary>
/// 巨劍型 Boss「陵墓守衛」（組員 E）：一直靠近玩家，輪流使用：
///   三連斬：往前的紅色扇形，一刀比一刀大
///   跳砍：跳到玩家頭上砸下來，落地有震波
///   劍雨：天上掉下一堆巨劍
///   十字光束：四道光束，接著換成斜的四道
///   震地：一圈一圈有缺口的震波（階段 2 以後）
///   階段越後面：每一招的次數都變多、休息變短
/// </summary>
public class GuardianBoss : BossBase
{
    [Header("招式")]
    [SerializeField] private float cleaveRadius = 4f;
    [SerializeField] private float leapRadius = 2.6f;
    [Tooltip("最遠可以跳幾格")]
    [SerializeField] private float leapDistance = 12f;

    private static readonly Color GoldLight = new Color(1f, 0.78f, 0.3f);

    private Collider2D body;

    /// <summary>跳了幾次（測試用）</summary>
    public int Leaps { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Collider2D>();
    }

    protected override IEnumerator Act()
    {
        yield return Chase(1.2f * Rest, 2.2f);

        // 玩家在旁邊就砍，離很遠就跳過去；其他時候輪流放招
        float distance = ToPlayer.magnitude;
        if (distance < cleaveRadius && LastAttack != "Cleave") yield return Cleave();
        else if (distance > 8f && LastAttack != "Leap") yield return Leap();
        else
        {
            switch (NextAttack(Phase == 1 ? 4 : 5))
            {
                case 0: yield return Cleave(); break;
                case 1: yield return Leap(); break;
                case 2: yield return SwordRain(); break;
                case 3: yield return CrossBeams(); break;
                default: yield return Quake(); break;
            }
        }
        yield return new WaitForSeconds(0.5f * Rest);
    }

    private IEnumerator Cleave()
    {
        Using("Cleave");
        int cuts = 2 + Phase;
        for (int i = 0; i < cuts; i++)
        {
            velocity = Vector2.zero;
            bool last = i == cuts - 1;
            float warn = (i == 0 ? 0.65f : 0.42f) * (last ? 1.3f : 1f);
            float radius = last ? cleaveRadius * 1.45f : cleaveRadius;
            Vector2 dir = ToPlayer.normalized;
            EnemyCone.Spawn(rb.position, dir, radius, last ? 150f : 105f, warn, Damage, GoldLight, i % 2 == 1);
            Tint(GoldLight);
            yield return new WaitForSeconds(warn);
            Tint(baseColor);
            // 每一刀往前踏一步
            velocity = dir * moveSpeed * 2.2f;
            yield return new WaitForSeconds(0.16f);
        }
        velocity = Vector2.zero;
        yield return new WaitForSeconds(0.4f);
    }

    private IEnumerator Leap()
    {
        Using("Leap");
        int leaps = Phase;
        for (int i = 0; i < leaps; i++)
        {
            velocity = Vector2.zero;
            Vector2 from = rb.position;
            Vector2 to = from + Vector2.ClampMagnitude(ToPlayer, leapDistance);
            EnemyBlast.Spawn(to, leapRadius, 0.95f, Damage).Tint(GoldLight);
            Tint(GoldLight);
            yield return new WaitForSeconds(0.35f);
            Tint(baseColor);

            // 在空中：變大一點（看起來比較高），這時候打不到
            Leaps++;
            Sfx.Play("dash");
            Vector3 normal = transform.localScale;
            if (body != null) body.enabled = false;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float p = t / 0.6f;
                float high = Mathf.Sin(p * Mathf.PI);
                rb.position = Vector2.Lerp(from, to, p) + Vector2.up * high * 2.2f;
                transform.localScale = normal * (1f + 0.35f * high);
                yield return null;
            }
            rb.position = to;
            transform.localScale = normal;
            if (body != null) body.enabled = true;

            Sfx.Play("slam");
            GameFeel.Shake(0.35f, 0.4f);
            UltFx.Glow("cracks", to, leapRadius * 2.4f, GoldLight, 1.2f).Size(leapRadius, leapRadius * 3f).Fade(0f, 0.8f).Order(38);
            if (Phase >= 2)
            {
                float toPlayer = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg;
                EnemyShockRing.Spawn(to, 10f, 7f, 0.35f, Damage, toPlayer + Random.Range(-60f, 60f), 75f, 2, GoldLight);
            }
            yield return new WaitForSeconds(0.55f * Rest);
        }
        yield return new WaitForSeconds(0.4f);
    }

    private IEnumerator SwordRain()
    {
        Using("SwordRain");
        velocity = Vector2.zero;
        Sfx.Play("cast");
        UltFx.Glow("sigil_outer", rb.position, 6f, GoldLight, 1.6f).Size(1f, 6f).Turn(0f, 80f).Fade(0.2f, 0.5f).Order(37);
        yield return new WaitForSeconds(0.4f);

        // 先一排劍往玩家的方向插過去，接著玩家附近到處掉
        Vector2 dir = ToPlayer.normalized;
        for (int i = 0; i < 6; i++)
            EnemyBlast.Spawn(rb.position + dir * (2f + i * 1.9f), 1.1f, 0.7f + i * 0.1f, Damage).Tint(GoldLight).Falling("blade", 3.6f, GoldLight);
        int swords = 6 + Phase * 5;
        for (int i = 0; i < swords; i++)
        {
            Vector2 target = rb.position + ToPlayer + (i % 3 == 0 ? Vector2.zero : Random.insideUnitCircle * 5f);
            EnemyBlast.Spawn(target, 1.15f, 0.85f, Damage).Tint(GoldLight).Falling("blade", 3.6f, GoldLight);
            yield return new WaitForSeconds(0.14f);
        }
        yield return new WaitForSeconds(0.6f);
    }

    private IEnumerator CrossBeams()
    {
        Using("CrossBeams");
        velocity = Vector2.zero;
        float start = Random.Range(0f, 90f);
        for (int i = 0; i < 1 + Phase; i++)
        {
            for (int k = 0; k < 4; k++)
                EnemyBeam.Spawn(rb.position, start + i * 45f + k * 90f, 20f, 1.2f, 0.85f, 0.45f, Damage, GoldLight);
            Tint(GoldLight);
            yield return new WaitForSeconds(0.8f);
            Tint(baseColor);
        }
        yield return new WaitForSeconds(0.8f);
    }

    private IEnumerator Quake()
    {
        Using("Quake");
        velocity = Vector2.zero;
        Tint(GoldLight);
        yield return ShockRings(Phase + 1, 0.85f, 7.5f, 62f, 2, GoldLight);
        Tint(baseColor);
        yield return new WaitForSeconds(0.5f);
    }
}

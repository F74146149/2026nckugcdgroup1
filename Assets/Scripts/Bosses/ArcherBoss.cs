using System.Collections;
using UnityEngine;

/// <summary>
/// 遠距型 Boss「阿努比斯獵人」（組員 E）：跟玩家保持距離、繞著走，輪流使用：
///   連射：瞄準玩家連射 3 次，每次 3 支扇形
///   環射：往四面八方射一圈
///   箭雨：玩家附近出現好幾個紅圈
///   追魂箭：會轉彎追著玩家的箭
///   審判光束：瞄準玩家的光束，階段 3 一次三道
///   階段 2 以後：多了「十字光陣」（一排直的、一排橫的光束，站在中間的空格）和「旋轉彈幕」
/// </summary>
public class ArcherBoss : BossBase
{
    [Header("距離、子彈")]
    [SerializeField] private float keepDistance = 6f;
    [SerializeField] private float shotSpeed = 7.5f;

    private static readonly Color SoulColor = new Color(0.35f, 1f, 0.75f);
    private static readonly Color BeamColor = new Color(1f, 0.75f, 0.25f);

    protected override IEnumerator Act()
    {
        yield return Strafe(1.1f * Rest, keepDistance);

        switch (NextAttack(Phase == 1 ? 5 : 7))
        {
            case 0: yield return Volley(); break;
            case 1: yield return Ring(); break;
            case 2: yield return ArrowRain(); break;
            case 3: yield return SoulArrows(); break;
            case 4: yield return Judgement(); break;
            case 5: yield return LightGrid(); break;
            default: yield return Spiral(); break;
        }
    }

    // 追魂箭
    private IEnumerator SoulArrows()
    {
        Using("SoulArrows");
        UltFx.Gather(rb.position, 3f, SoulColor, 20, 0.45f);
        yield return new WaitForSeconds(0.4f);
        yield return HomingShots(3 + Phase * 2, shotSpeed * 0.8f, 130f, SoulColor);
        yield return new WaitForSeconds(0.6f * Rest);
    }

    // 審判光束：瞄準玩家，一道接一道
    private IEnumerator Judgement()
    {
        Using("Judgement");
        velocity = Vector2.zero;
        int shots = 2 + Phase;
        for (int i = 0; i < shots; i++)
        {
            float angle = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg;
            EnemyBeam.Spawn(rb.position, angle, 28f, 1f, 0.7f, 0.35f, Damage, BeamColor);
            if (Phase == 3)
            {
                EnemyBeam.Spawn(rb.position, angle - 22f, 28f, 0.8f, 0.7f, 0.35f, Damage, BeamColor);
                EnemyBeam.Spawn(rb.position, angle + 22f, 28f, 0.8f, 0.7f, 0.35f, Damage, BeamColor);
            }
            Tint(BeamColor);
            yield return new WaitForSeconds(0.55f);
            Tint(baseColor);
        }
        yield return new WaitForSeconds(0.8f);
    }

    // 十字光陣：一排直的光束，接著一排橫的
    private IEnumerator LightGrid()
    {
        Using("LightGrid");
        const float spacing = 3.4f;
        const float half = 15f;
        Sfx.Play("cast");
        for (int pass = 0; pass < (Phase == 3 ? 3 : 2); pass++)
        {
            Vector2 center = rb.position + ToPlayer;
            bool vertical = pass % 2 == 0;
            float shift = Random.Range(-spacing * 0.5f, spacing * 0.5f);
            for (int i = -3; i <= 3; i++)
            {
                float offset = i * spacing + shift;
                Vector2 from = center + (vertical ? new Vector2(offset, -half) : new Vector2(-half, offset));
                EnemyBeam.Spawn(from, vertical ? 90f : 0f, half * 2f, 0.9f, 0.95f, 0.35f, Damage, BeamColor);
            }
            yield return new WaitForSeconds(0.75f);
        }
        yield return new WaitForSeconds(0.7f);
    }

    private IEnumerator Volley()
    {
        Using("Volley");
        int shots = 2 + Phase;
        for (int i = 0; i < shots; i++)
        {
            Tint(new Color(1f, 0.6f, 0.5f));
            yield return new WaitForSeconds(0.22f);
            Tint(baseColor);
            ShootFan(ToPlayer, Enraged ? 5 : 3, Enraged ? 50f : 30f, shotSpeed);
            yield return new WaitForSeconds(0.25f);
        }
    }

    private IEnumerator Ring()
    {
        Using("Ring");
        int rings = 1 + Phase;
        int bullets = Enraged ? 16 : 12;
        for (int i = 0; i < rings; i++)
        {
            Tint(new Color(1f, 0.6f, 0.5f));
            yield return new WaitForSeconds(0.35f);
            Tint(baseColor);
            ShootRing(bullets, shotSpeed * 0.75f, i * 180f / bullets);   // 每一圈錯開，剛好填在上一圈的空隙
            yield return new WaitForSeconds(0.3f);
        }
    }

    private IEnumerator ArrowRain()
    {
        Using("ArrowRain");
        int blasts = 4 + Phase * 3;
        for (int i = 0; i < blasts; i++)
        {
            // 第一個瞄準玩家腳下，其他落在附近
            Vector2 target = rb.position + ToPlayer + (i == 0 ? Vector2.zero : Random.insideUnitCircle * 3.5f);
            EnemyBlast.Spawn(target, 1.3f, 0.95f, Damage).Tint(BeamColor).Falling("arrow", 3.2f, BeamColor);
            yield return new WaitForSeconds(0.13f);
        }
        yield return new WaitForSeconds(0.7f);
    }

    private IEnumerator Spiral()
    {
        Using("Spiral");
        float angle = Random.Range(0f, 360f);
        for (int i = 0; i < 24 + Phase * 8; i++)
        {
            Shoot(Direction(angle), shotSpeed * 0.7f);
            Shoot(Direction(angle + 180f), shotSpeed * 0.7f);
            if (i % 3 == 0) Sfx.Play("enemy_shoot", 0.6f);
            angle += 17f;
            yield return new WaitForSeconds(0.06f);
        }
        yield return new WaitForSeconds(0.5f);
    }
}

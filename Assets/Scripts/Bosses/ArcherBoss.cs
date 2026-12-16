using System.Collections;
using UnityEngine;

/// <summary>
/// 遠距型 Boss「阿努比斯獵人」（組員 E）：跟玩家保持距離、繞著走，輪流使用：
///   連射：瞄準玩家連射 3 次，每次 3 支扇形
///   環射：往四面八方射一圈
///   箭雨：玩家附近出現好幾個紅圈
///   血量剩一半：多一招旋轉彈幕，子彈也變多
/// </summary>
public class ArcherBoss : BossBase
{
    [Header("距離、子彈")]
    [SerializeField] private float keepDistance = 6f;
    [SerializeField] private float shotSpeed = 7.5f;

    private int pattern;

    /// <summary>上一招（測試用）</summary>
    public string LastPattern { get; private set; } = "";

    protected override IEnumerator Act()
    {
        yield return Strafe(Enraged ? 0.7f : 1.2f, keepDistance);

        int patterns = Enraged ? 4 : 3;
        switch (pattern++ % patterns)
        {
            case 0: yield return Volley(); break;
            case 1: yield return Ring(); break;
            case 2: yield return ArrowRain(); break;
            default: yield return Spiral(); break;
        }
    }

    private IEnumerator Volley()
    {
        LastPattern = "Volley";
        int shots = Enraged ? 4 : 3;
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
        LastPattern = "Ring";
        int rings = Enraged ? 3 : 2;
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
        LastPattern = "ArrowRain";
        int blasts = Enraged ? 7 : 5;
        for (int i = 0; i < blasts; i++)
        {
            // 第一個瞄準玩家腳下，其他落在附近
            Vector2 target = rb.position + ToPlayer + (i == 0 ? Vector2.zero : Random.insideUnitCircle * 3.5f);
            EnemyBlast.Spawn(target, 1.3f, 0.95f, Damage);
            yield return new WaitForSeconds(0.16f);
        }
        yield return new WaitForSeconds(0.7f);
    }

    private IEnumerator Spiral()
    {
        LastPattern = "Spiral";
        float angle = Random.Range(0f, 360f);
        for (int i = 0; i < 30; i++)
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

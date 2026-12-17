using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 七把武器的大招（組員 E）。每一招是一個 coroutine，開場（變暗、招式名稱）在 UltimateController。
/// damage = 武器資料裡的 Ultimate Damage，每一招再分成好幾下。
/// </summary>
public partial class UltimateController
{
    private const float AimRange = 11f;   // 放在滑鼠位置的大招，最遠多遠
    private static readonly Color Dust = new Color(0.42f, 0.34f, 0.26f, 0.75f);
    private static readonly Color Smoke = new Color(0.1f, 0.02f, 0.18f, 0.95f);

    private static Vector2 Dir(float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    // 目標上方的天空，但不要高到畫面外面
    private Vector2 InSky(Vector2 target, float height)
    {
        return target + Vector2.up * Mathf.Clamp(Center.y + 7f - target.y, 3f, height);
    }

    private float Aim => sword != null ? sword.angle : 0f;

    private Vector2 AimPoint
    {
        get
        {
            Vector2 to = (sword != null ? sword.MouseWorld : Center) - Center;
            return Center + Vector2.ClampMagnitude(to, AimRange);
        }
    }

    // 一道光柱從地上噴出來
    private static void Pillar(Vector2 ground, float width, float height, Color color, float life, float delay = 0f)
    {
        // 圖片是 1:4，中心在圖的中間
        UltFx.Glow("pillar", ground + Vector2.up * height * 0.5f, 1f, color, life)
            .Stretch(new Vector2(width * 1.5f, height * 0.12f), new Vector2(width * 0.55f, height * 0.25f)).Fade(0f, life * 0.75f).Wait(delay).Order(104);
        UltFx.Glow("glow", ground, width * 2.2f, color, life * 0.8f).Fade(0f, life * 0.6f).Wait(delay).Order(103);
    }

    // 大爆炸：閃光、光線、三圈光環、裂痕
    private static void BigImpact(Vector2 at, float radius, Color color)
    {
        UltScreen.Flash(Color.Lerp(color, Color.white, 0.5f), 0.85f, 0.36f);
        GameFeel.Shake(0.65f, 0.65f);
        UltFx.Glow("cracks", at, radius * 2f, color, 1.7f).Size(radius * 0.8f, radius * 2.3f).Grow(0.5f).Turn(Random.Range(0f, 360f)).Fade(0f, 1.4f).Order(47);
        UltFx.Glow("rays", at, radius * 2.5f, color, 0.7f).Size(radius * 0.8f, radius * 3.4f).Turn(Random.Range(0f, 360f), 30f).Fade(0f, 0.6f);
        UltFx.Glow("glow", at, radius * 2f, color, 0.55f).Size(radius * 1.2f, radius * 3.6f).Fade(0f, 0.5f);
        UltFx.Ring(at, radius * 0.75f, color, 0.5f);
        UltFx.Ring(at, radius * 1.1f, color, 0.6f, 0.07f);
        UltFx.Ring(at, radius * 1.55f, color, 0.75f, 0.16f);
        UltFx.Sparks(at, color, 90, radius * 3.2f, 0.75f, 1.1f);
    }

    // ==================================================================
    // 刀：BLADES OF RA（大範圍）
    // 12 把光劍繞著玩家展開 → 飛上天 → 一把一把落在敵人頭上 → 最後一把巨劍
    // ==================================================================
    private IEnumerator BladesOfRa(float damage, Color color)
    {
        const int ring = 12;
        const float open = 0.6f;
        var blades = new FxSprite[ring];
        for (int i = 0; i < ring; i++)
        {
            blades[i] = UltFx.Glow("blade", Center, 3.4f, color, open + 0.4f).Size(1.2f, 3.6f).Fade(0.12f, 0.05f).Wait(i * 0.022f).Order(106);
        }
        Sfx.Play("ult_blades");
        for (float t = 0f; t < open; t += UltFx.Delta)
        {
            float p = t / open;
            float e = 1f - (1f - p) * (1f - p) * (1f - p);
            for (int i = 0; i < ring; i++)
            {
                float a = i * 360f / ring + e * 150f;
                blades[i].Place(Center + Dir(a) * Mathf.Lerp(0.8f, 3.1f, e), a);
            }
            yield return null;
        }
        // 全部射向天空
        for (int i = 0; i < ring; i++)
        {
            float a = i * 360f / ring + 150f;
            blades[i].End(0.01f);
            UltFx.Glow("blade", Center + Dir(a) * 3.1f, 3.6f, color, 0.26f).Turn(a).MoveTo(Center + Dir(a) * 17f).Accelerate().Fade(0f, 0.05f).Order(106);
            UltFx.Glow("streak", Center + Dir(a) * 7f, 1f, color, 0.3f).Stretch(new Vector2(2f, 3f), new Vector2(13f, 1.2f)).Turn(a).Fade(0.05f, 0.2f).Order(105);
        }
        Sfx.Play("wave");
        GameFeel.Shake(0.2f, 0.2f);
        yield return Pause(0.24f);

        // 劍雨
        GameFeel.SlowMotion(0.35f, 1.5f);
        const int rain = 18;
        for (int i = 0; i < rain; i++)
        {
            List<EnemyController> near = UltHit.EnemiesNear(Center, 10f);
            Vector2 target = near.Count > 0 && i % 4 != 3
                ? (Vector2)near[i % near.Count].transform.position
                : Center + Random.insideUnitCircle * 8f;
            StartCoroutine(DropBlade(target, 4.4f, 1.9f, damage * 0.14f, color));
            yield return Pause(Mathf.Lerp(0.085f, 0.045f, i / (float)rain));
        }
        yield return Pause(0.25f);

        // 最後一把巨劍
        UltScreen.Dark(0.86f, 0.15f);
        UltScreen.Zoom(0.95f, 8f);
        Vector2 ground = Center + Vector2.down * 0.3f;
        UltFx.Glow("sigil_outer", ground, 17f, color, 1.5f).Size(5f, 18f).Turn(0f, 60f).Fade(0.1f, 0.6f).Order(48);
        UltFx.Gather(ground + Vector2.up * 5f, 6f, color, 50, 0.3f);
        yield return Pause(0.32f);
        const float size = 11.5f;
        UltScreen.Zoom(1.42f, 12f);
        UltFx.Glow("blade", ground + Vector2.up * 22f, size, color, 0.15f).Turn(-90f).MoveTo(ground + Vector2.up * size * 0.44f).Accelerate().Fade(0f, 0.01f).Order(112);
        UltFx.Glow("streak", ground + Vector2.up * 11f, 1f, color, 0.4f).Stretch(new Vector2(22f, 5f), new Vector2(24f, 1.5f)).Turn(90f).Fade(0.1f, 0.25f).Order(105);
        yield return Pause(0.15f);
        UltFx.Glow("blade", ground + Vector2.up * size * 0.44f, size, color, 1.1f).Turn(-90f).Fade(0f, 0.7f).Order(112);
        Pillar(ground, 6f, 13f, color, 0.5f);
        Sfx.Play("ult_boom", 1f, 0f);
        BigImpact(ground, 8.5f, color);
        UltHit.Circle(ground, 9.5f, damage * 0.6f, true);
        yield return Pause(0.65f);
    }

    private IEnumerator DropBlade(Vector2 target, float size, float radius, float damage, Color color)
    {
        const float fall = 0.15f;
        Vector2 from = target + new Vector2(Random.Range(-3f, 3f), 12f);
        Vector2 dir = (target - from).normalized;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 stuck = target - dir * size * 0.42f;
        UltFx.Glow("blade", from, size, color, fall).Turn(angle).MoveTo(stuck).Accelerate().Fade(0f, 0.01f).Order(108);
        UltFx.Glow("streak", (from + target) * 0.5f, 1f, color, fall + 0.12f).Stretch(new Vector2(13f, 2f), new Vector2(13f, 0.6f)).Turn(angle).Fade(0.08f, 0.12f).Order(105);
        yield return Pause(fall);
        UltFx.Glow("blade", stuck, size, color, 0.75f).Turn(angle).Fade(0f, 0.5f).Order(108);
        UltFx.Glow("cracks", target, radius * 2.4f, color, 0.9f).Turn(Random.Range(0f, 360f)).Fade(0f, 0.7f).Order(47);
        UltFx.Blast(target, radius, color);
        Sfx.Play("ult_hit", 0.8f, 0.12f);
        GameFeel.Shake(0.2f, 0.15f);
        UltHit.Circle(target, radius, damage);
    }

    // ==================================================================
    // 斧頭：TOMB BREAKER（大範圍）
    // 高高跳起 → 砸地 → 地面裂開，光柱一圈一圈往外噴
    // ==================================================================
    private IEnumerator TombBreaker(float damage, Color color)
    {
        Vector2 ground = Center;
        Vector2 sky = ground + Vector2.up * 5.5f;
        ShowPlayer(false);
        Sfx.Play("dash");
        UltFx.Solid("puff", ground, 4f, Dust, 0.6f).Size(1.5f, 5f).Fade(0f, 0.5f).Order(47);
        UltFx.Ghost(body, ground, Color.white, 0.5f).MoveTo(sky).Fade(0f, 0f).Order(110);
        WeaponImage(ground + Vector2.up * 0.8f, 4f, 0.5f, false, Color.white).MoveTo(sky + Vector2.up * 1.1f).Turn(90f, 720f).Fade(0f, 0f).Order(111);
        UltFx.Glow("streak", (ground + sky) * 0.5f, 1f, color, 0.4f).Stretch(new Vector2(2f, 5f), new Vector2(9f, 2f)).Turn(90f).Fade(0f, 0.3f).Order(105);
        UltScreen.Zoom(1.05f, 8f);
        yield return Pause(0.34f);
        // 停在最高點，斧頭發光
        UltFx.Gather(sky + Vector2.up, 4f, color, 40, 0.22f);
        UltFx.Glow("rays", sky + Vector2.up, 7f, color, 0.3f).Size(2f, 8f).Fade(0.1f, 0.1f).Order(109);
        UltFx.Glow("sigil_outer", ground, 15f, color, 1.1f).Size(18f, 14f).Turn(0f, -90f).Fade(0.1f, 0.5f).Order(48);
        yield return Pause(0.16f);
        GameFeel.SlowMotion(0.05f, 0.5f);
        UltFx.Ghost(body, sky, Color.white, 0.13f).MoveTo(ground).Accelerate().Fade(0f, 0f).Order(110);
        WeaponImage(sky + Vector2.up, 7f, 0.13f, false, Color.white).Turn(60f, -1150f).MoveTo(ground + Vector2.up * 2.5f).Accelerate().Fade(0f, 0f).Order(112);
        UltFx.Glow("streak", (ground + sky) * 0.5f, 1f, color, 0.35f).Stretch(new Vector2(4f, 9f), new Vector2(14f, 4f)).Turn(90f).Fade(0.08f, 0.2f).Order(109);
        yield return Pause(0.13f);

        // 巨大的斧頭插在地上
        WeaponImage(ground + Vector2.up * 3f, 7f, 0.75f, false, Color.white).Turn(-90f).Fade(0f, 0.3f).Order(112);
        UltFx.Glow("glow", ground + Vector2.up * 1.5f, 6f, color, 0.75f).Size(9f, 6f).Fade(0f, 0.5f).Order(109);
        Sfx.Play("ult_boom", 1f, 0f);
        UltScreen.Zoom(1.38f, 12f);
        BigImpact(ground, 7.5f, color);
        UltFx.Glow("cracks", ground, 18f, color, 1.9f).Size(7f, 19f).Grow(0.5f).Turn(Random.Range(0f, 360f)).Fade(0f, 1.5f).Order(47);
        Pillar(ground, 5f, 13f, color, 0.8f);
        UltHit.Circle(ground, 4.2f, damage * 0.4f, true);
        yield return Pause(0.12f);

        // 光柱一圈一圈往外
        float[] radii = { 2.8f, 4.9f, 7f, 9.2f };
        for (int ringIndex = 0; ringIndex < radii.Length; ringIndex++)
        {
            float r = radii[ringIndex];
            int count = 6 + ringIndex * 5;
            float offset = ringIndex * 17f;
            for (int i = 0; i < count; i++)
            {
                Vector2 outward = Dir(offset + i * 360f / count);
                Vector2 p = ground + outward * r;
                Pillar(p, 1.5f, Random.Range(3.5f, 6f), color, 0.55f, Random.Range(0f, 0.05f));
                if (i % 2 == 0) UltFx.Solid("puff", p, 2f, Dust, 0.7f).Size(0.8f, 2.8f).MoveTo(p + outward * 1.2f).Fade(0f, 0.6f).Order(60);
            }
            UltFx.Ring(ground, r + 1f, color, 0.4f);
            Sfx.Play("ult_hit", 0.9f, 0.1f);
            GameFeel.Shake(0.4f - ringIndex * 0.06f, 0.2f);
            UltHit.Circle(ground, r + 0.9f, damage * 0.15f, true);
            yield return Pause(0.13f);
        }
        ShowPlayer(true);
        yield return Pause(0.45f);
    }

    // ==================================================================
    // 匕首：ANUBIS EXECUTION（單體）
    // 死神的頭出現在敵人背後 → 玩家消失，十幾道斬擊 → 停頓 → 最後一刀 X
    // ==================================================================
    private EnemyController FindPrey()
    {
        EnemyController best = null;
        float bestScore = float.MaxValue;
        Vector2 cursor = sword != null ? sword.MouseWorld : Center;
        foreach (EnemyController enemy in UltHit.EnemiesNear(Center, AimRange))
        {
            float score = Vector2.Distance(enemy.transform.position, cursor);
            if (enemy.GetComponent<BossHealthBar>() != null) score -= 100f;   // Boss 優先
            if (score >= bestScore) continue;
            bestScore = score;
            best = enemy;
        }
        return best;
    }

    private IEnumerator AnubisExecution(float damage, Color color)
    {
        EnemyController prey = FindPrey();
        Vector2 at = prey != null ? (Vector2)prey.transform.position : AimPoint;
        GameFeel.SlowMotion(0.04f, 2.2f);
        UltScreen.Dark(0.82f, 0.12f);
        UltScreen.Zoom(0.9f, 8f);

        // 玩家化成一陣煙消失
        UltFx.Solid("puff", Center, 3f, Smoke, 0.5f).Size(1f, 4f).Fade(0f, 0.4f).Order(60);
        UltFx.Sparks(Center, color, 24, 6f, 0.45f);
        ShowPlayer(false);
        Sfx.Play("blink");
        FxSprite jackal = UltFx.Glow("jackal", at + Vector2.up * 1.6f, 8f, color, 4f).Size(5f, 9f).Fade(0.3f, 0.1f).Flicker(0.25f).Order(49);
        FxSprite seal = UltFx.Glow("sigil_outer", at, 7f, color, 4f).Size(3f, 7.5f).Turn(0f, 120f).Fade(0.2f, 0.2f).Order(48);
        yield return Pause(0.32f);

        const int cuts = 16;
        float last = Random.Range(0f, 180f);
        for (int i = 0; i < cuts; i++)
        {
            // 目標死了就換旁邊的，都沒有就直接收尾
            if (prey == null || prey.currentHealth <= 0f)
            {
                List<EnemyController> near = UltHit.EnemiesNear(at, 5f);
                prey = near.Count > 0 ? near[0] : null;
                if (prey == null) break;
            }
            at = prey.transform.position;
            last += Random.Range(50f, 130f);
            Vector2 d = Dir(last);
            Vector2 off = Random.insideUnitCircle * 0.45f;
            UltFx.Glow("streak", at + off, 1f, color, 0.26f).Stretch(new Vector2(5f, 4.5f), new Vector2(15f, 1.4f)).Turn(last).Fade(0f, 0.2f).Order(114);
            UltFx.Glow("crescent", at + off - d * 1.2f, 4.4f, color, 0.2f).Size(3.4f, 5f).Turn(last + Random.Range(-25f, 25f)).Fade(0f, 0.16f).Order(113);
            UltFx.Ghost(body, at - d * 3.4f, new Color(0.75f, 0.5f, 1f, 0.9f), 0.14f).MoveTo(at + d * 3.4f).Fade(0f, 0.1f).Order(110);
            UltFx.SparksTowards(at, d, 22f, color, 7, 13f, 0.4f, 0.4f);
            Sfx.Play("ult_slash", 0.8f, 0.15f);
            GameFeel.Shake(0.14f, 0.1f);
            UltHit.One(prey, damage * 0.034f);
            yield return Pause(Mathf.Lerp(0.1f, 0.04f, i / (float)cuts));
        }

        // 安靜一下
        UltScreen.Dark(0.94f, 0.08f);
        UltScreen.Zoom(0.78f, 12f);
        if (prey != null) at = prey.transform.position;
        UltFx.Gather(at, 5f, color, 40, 0.3f);
        yield return Pause(0.34f);

        // 最後一刀 X
        jackal.End(0.05f);
        seal.End(0.3f);
        UltFx.Glow("jackal", at + Vector2.up * 1.2f, 10f, color, 0.5f).Size(9f, 17f).Fade(0f, 0.45f).Order(109);
        for (int i = 0; i < 2; i++)
        {
            float a = i == 0 ? 38f : 142f;
            UltFx.Glow("streak", at, 1f, color, 0.6f).Stretch(new Vector2(16f, 22f), new Vector2(38f, 5f)).Turn(a).Fade(0f, 0.5f).Order(116);
            UltFx.Glow("streak", at, 1f, Color.white, 0.4f).Stretch(new Vector2(20f, 7f), new Vector2(40f, 1.5f)).Turn(a).Fade(0f, 0.32f).Order(117);
            UltFx.SparksTowards(at, Dir(a), 12f, color, 22, 24f, 0.6f, 0.7f);
            UltFx.SparksTowards(at, Dir(a + 180f), 12f, color, 22, 24f, 0.6f, 0.7f);
            Sfx.Play("ult_slash", 1f, 0.2f);
            if (i == 0) yield return Pause(0.07f);
        }
        Sfx.Play("ult_boom", 1f, 0f);
        UltScreen.Flash(Color.white, 1f, 0.35f);
        UltScreen.Zoom(1.2f, 14f);
        GameFeel.Shake(0.6f, 0.55f);
        UltFx.Ring(at, 5f, color, 0.5f);
        UltFx.Ring(at, 9f, color, 0.65f, 0.06f);
        UltFx.Glow("rays", at, 10f, color, 0.6f).Size(4f, 16f).Turn(0f, 40f).Fade(0f, 0.5f);
        if (prey != null) UltHit.One(prey, damage * 0.456f);
        yield return Pause(0.12f);

        ShowPlayer(true);
        UltFx.Solid("puff", Center, 3f, Smoke, 0.4f).Size(1f, 3.4f).Fade(0f, 0.35f).Order(60);
        UltFx.Sparks(Center, color, 16, 5f, 0.4f);
        yield return Pause(0.45f);
    }

    // ==================================================================
    // 蓄力刀：WINGS OF HORUS（前方長條，高傷害）
    // 展開翅膀 → 舉起巨大的光劍 → 往前劈下
    // ==================================================================
    private IEnumerator WingsOfHorus(float damage, Color color)
    {
        Color feather = Color.Lerp(color, new Color(1f, 0.85f, 0.45f), 0.35f);
        UltFx.Glow("wings", Center + Vector2.up * 1.1f, 1f, color, 2.1f).Stretch(new Vector2(1.5f, 7f), new Vector2(12f, 11f)).Grow(0.45f).Fade(0.12f, 0.6f).Order(49);
        Color back = feather;
        back.a = 0.5f;
        UltFx.Glow("wings", Center + Vector2.up * 1.3f, 1f, back, 2.1f).Stretch(new Vector2(1f, 8f), new Vector2(17f, 14.5f)).Grow(0.7f).Fade(0.25f, 0.8f).Order(48).Flicker(0.4f);
        Sfx.Play("ult_wings");
        GameFeel.Shake(0.15f, 0.3f);
        UltScreen.Zoom(1.15f, 5f);
        UltFx.Sparks(Center, feather, 40, 7f, 0.6f, 1.2f);

        // 光劍往後舉高，越來越大
        const float length = 15f;
        const float raise = 0.62f;
        float aim = Aim;
        float side = Mathf.Cos(aim * Mathf.Deg2Rad) >= 0f ? 1f : -1f;   // 永遠從上面劈下來
        FxSprite blade = UltFx.Glow("blade", Center, length, color, raise + 0.4f).Size(3f, length).Fade(0.1f, 0.02f).Order(112);
        for (float t = 0f; t < raise; t += UltFx.Delta)
        {
            if (t < raise - 0.12f) aim = Aim;   // 最後一下子方向固定
            float p = t / raise;
            float e = 1f - (1f - p) * (1f - p);
            float a = aim + side * Mathf.Lerp(60f, 128f, e);
            float size = Mathf.Lerp(3f, length, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / (raise + 0.4f)), 3f));
            blade.Place(Center + Dir(a) * size * 0.47f, a);
            if (Random.value < 0.6f) UltFx.Gather(Center + Dir(a) * size * 0.5f, 4f, color, 3, 0.25f);
            yield return null;
        }
        blade.End(0.02f);

        // 劈下
        Sfx.Play("swing_heavy");
        Sfx.Play("ult_slash");
        const float swing = 0.13f;
        Color trail = color;
        trail.a = 0.45f;
        float from = aim + side * 128f;
        float previous = from;
        for (float t = 0f; t < swing;)
        {
            yield return null;
            t += UltFx.Delta;
            float p = Mathf.Clamp01(t / swing);
            float now = Mathf.Lerp(from, aim, p * p);
            for (int k = 1; k <= 4; k++)
            {
                float a = Mathf.Lerp(previous, now, k / 4f);
                UltFx.Glow("blade", Center + Dir(a) * length * 0.47f, length, trail, 0.18f).Turn(a).Fade(0f, 0.16f).Order(110);
            }
            previous = now;
        }
        UltHit.Circle(Center, 6f, damage * 0.2f, true);

        // 沿著劈下的方向一路炸開
        Vector2 d = Dir(aim);
        Vector2 end = Center + d * 16f;
        Sfx.Play("ult_boom", 1f, 0f);
        UltScreen.Flash(Color.Lerp(color, Color.white, 0.5f), 1f, 0.34f);
        UltScreen.Zoom(1.3f, 14f);
        GameFeel.Shake(0.7f, 0.6f);
        UltFx.Glow("blade", Center + d * length * 0.47f, length, color, 0.7f).Turn(aim).Fade(0f, 0.55f).Order(112);
        UltFx.Glow("streak", Center + d * 9f, 1f, color, 0.8f).Stretch(new Vector2(20f, 46f), new Vector2(44f, 8f)).Turn(aim).Fade(0f, 0.65f).Order(111);
        UltHit.Line(Center, end, 2f, damage * 0.8f, true);
        for (int k = 0; k < 10; k++)
        {
            Vector2 p = Center + d * (1.5f + k * 1.55f);
            Pillar(p, 2.6f, 7f, color, 0.6f, k * 0.02f);
            UltFx.Glow("cracks", p, 4.5f, color, 1.5f).Turn(Random.Range(0f, 360f)).Fade(0f, 1.1f).Wait(k * 0.02f).Order(47);
            UltFx.Ring(p, 2.4f, color, 0.4f, k * 0.02f);
            UltFx.Sparks(p, color, 8, 10f, 0.6f, 0.8f);
        }
        yield return Pause(0.75f);
    }

    // ==================================================================
    // 弓：RAIN OF NEITH（大範圍，放在滑鼠位置）
    // 一箭射上天 → 天上打開法陣 → 箭雨 → 最後一支巨箭
    // ==================================================================
    private IEnumerator RainOfNeith(float damage, Color color)
    {
        const float radius = 5.8f;
        UltFx.Glow("arrow", Center + Vector2.up * 1.5f, 5f, color, 0.3f).Size(2f, 5.5f).Turn(90f).Fade(0.08f, 0.02f).Order(110);
        UltFx.Gather(Center + Vector2.up * 2f, 3.5f, color, 30, 0.28f);
        yield return Pause(0.3f);
        Vector2 target = AimPoint;
        UltFx.Glow("arrow", Center + Vector2.up * 1.5f, 5.5f, color, 0.28f).Turn(90f).MoveTo(Center + Vector2.up * 19f).Accelerate().Fade(0f, 0.02f).Order(110);
        UltFx.Glow("streak", Center + Vector2.up * 7f, 1f, color, 0.4f).Stretch(new Vector2(4f, 8f), new Vector2(18f, 2f)).Turn(90f).Fade(0.05f, 0.3f).Order(109);
        UltFx.Ring(Center, 3f, color, 0.4f);
        Sfx.Play("bow_shoot");
        Sfx.Play("wave");
        GameFeel.Shake(0.25f, 0.2f);
        yield return Pause(0.22f);

        // 從這裡開始可以走路
        LockPlayer(false);
        UltScreen.Dark(0.58f, 0.3f);
        UltScreen.Zoom(1.4f, 5f);
        const float seconds = 2.1f;
        Vector2 sky = InSky(target, 6.6f);
        // 地上的法陣、天上的法陣（壓扁，看起來像在頭頂上）
        UltFx.Glow("sigil_outer", target, radius * 2f, color, seconds + 0.9f).Size(3f, radius * 2.15f).Grow(0.45f).Turn(0f, 45f).Fade(0.2f, 0.5f).Order(47);
        UltFx.Glow("sigil_inner", target, radius * 2f, color, seconds + 0.9f).Size(2f, radius * 2.05f).Grow(0.6f).Turn(0f, -60f).Fade(0.2f, 0.5f).Order(47);
        UltFx.Glow("sigil_outer", sky, 1f, color, seconds + 0.6f).Stretch(new Vector2(3f, 1f), new Vector2(radius * 2.1f, radius * 0.6f)).Grow(0.5f).Fade(0.2f, 0.4f).Order(118);
        UltFx.Glow("glow", sky, 1f, color, seconds + 0.6f).Stretch(new Vector2(4f, 1.5f), new Vector2(radius * 3f, radius * 1.1f)).Grow(0.5f).Fade(0.2f, 0.4f).Order(117);
        yield return Pause(0.2f);

        float nextArrow = 0f;
        float nextTick = 0.14f;
        int ticks = 0;
        for (float t = 0f; t < seconds; t += UltFx.Delta)
        {
            while (nextArrow <= t)
            {
                nextArrow += 0.011f;
                DropArrow(target + Random.insideUnitCircle * radius, color);
            }
            if (t >= nextTick && ticks < 10)
            {
                nextTick += 0.2f;
                ticks++;
                UltHit.Circle(target, radius, damage * 0.065f);
                Sfx.Play("ult_arrows", 0.8f, 0.1f);
                GameFeel.Shake(0.12f, 0.15f);
            }
            yield return null;
        }

        // 最後一支巨箭
        const float size = 10f;
        UltFx.Gather(sky, 5f, color, 30, 0.22f);
        yield return Pause(0.22f);
        UltFx.Glow("arrow", target + Vector2.up * 22f, size, color, 0.14f).Turn(-90f).MoveTo(target + Vector2.up * size * 0.45f).Accelerate().Fade(0f, 0.01f).Order(114);
        yield return Pause(0.14f);
        UltFx.Glow("arrow", target + Vector2.up * size * 0.45f, size, color, 0.8f).Turn(-90f).Fade(0f, 0.6f).Order(114);
        Pillar(target, 4.5f, 12f, color, 0.5f);
        Sfx.Play("ult_boom", 1f, 0f);
        BigImpact(target, radius, color);
        UltHit.Circle(target, radius + 0.8f, damage * 0.35f, true);
        yield return Pause(0.4f);
    }

    private static void DropArrow(Vector2 target, Color color)
    {
        const float fall = 0.17f;
        Vector2 from = target + new Vector2(Random.Range(-0.5f, 0.5f), 8f);
        Vector2 dir = (target - from).normalized;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        UltFx.Glow("arrow", from, 2.8f, color, fall).Turn(angle).MoveTo(target - dir * 1.3f).Accelerate().Fade(0.03f, 0.01f).Order(115);
        UltFx.Glow("arrow", target - dir * 1.3f, 2.8f, color, 0.3f).Turn(angle).Fade(0f, 0.25f).Wait(fall).Order(106);
        if (Random.value < 0.5f) UltFx.Glow("ring", target, 1f, color, 0.28f).Size(0.2f, 1.7f).Fade(0f, 0.22f).Wait(fall).Order(105);
        else UltFx.Glow("glow", target, 1f, color, 0.2f).Size(1.8f, 0.6f).Fade(0f, 0.15f).Wait(fall).Order(105);
    }

    // ==================================================================
    // 弩：WADJET'S FANG（前方長條，高傷害）
    // 背後出現眼鏡蛇女神、前面出現三個法陣 → 蓄力 → 持續的毒液光束，跟著滑鼠慢慢轉
    // ==================================================================
    private static readonly float[] GateAt = { 2.1f, 3.5f, 5.2f };
    private static readonly float[] GateSize = { 2.6f, 4f, 5.8f };

    private IEnumerator WadjetsFang(float damage, Color color)
    {
        const float charge = 0.55f;
        const float fire = 1.5f;
        const float length = 24f;
        float aim = Aim;
        var gates = new FxSprite[GateAt.Length];
        for (int i = 0; i < gates.Length; i++)
        {
            // 側面看的法陣：壓扁
            gates[i] = UltFx.Glow("sigil_outer", Center, 1f, color, charge + fire + 0.5f)
                .Stretch(new Vector2(0.2f, GateSize[i] * 0.3f), new Vector2(GateSize[i] * 0.34f, GateSize[i])).Fade(0.15f, 0.4f).Wait(i * 0.1f).Order(i == 0 ? 104 : 121);
        }
        UltFx.Glow("cobra", Center + Vector2.up * 0.9f, 8f, color, charge + fire + 0.5f).Size(7f, 14f).Grow(0.5f).Fade(0.25f, 0.4f).Flicker(0.3f).Order(49).Follow(transform);
        FxSprite ball = UltFx.Glow("glow", Center, 3f, color, charge + fire + 0.4f).Size(0.5f, 5.5f).Grow(charge).Fade(0.1f, 0.3f).Flicker(0.3f).Order(122);
        Sfx.Play("ult_charge");
        UltScreen.Zoom(1.1f, 5f);

        for (float t = 0f; t < charge; t += UltFx.Delta)
        {
            aim = Mathf.MoveTowardsAngle(aim, Aim, 220f * UltFx.Delta);
            PlaceFang(gates, ball, aim);
            if (Random.value < 0.7f) UltFx.Gather(Center + Dir(aim) * 2.6f, 4f, color, 4, 0.25f);
            yield return null;
        }

        // 發射
        Sfx.Play("ult_beam", 1f, 0f);
        UltScreen.Flash(color, 0.5f, 0.3f);
        UltScreen.Zoom(1.3f, 10f);
        GameFeel.SlowMotion(0.4f, fire);
        FxBeam beam = Temporary(FxBeam.Create(color, 116));
        FxBeam halo = Temporary(FxBeam.Create(Color.Lerp(color, new Color(0.1f, 0.6f, 0.2f), 0.5f), 114));
        const int tickCount = 14;
        int ticks = 0;
        float nextRing = 0f;
        for (float t = 0f; t < fire; t += UltFx.Delta)
        {
            aim = Mathf.MoveTowardsAngle(aim, Aim, 85f * UltFx.Delta);
            Vector2 d = Dir(aim);
            Vector2 from = Center + d * 2.4f;
            Vector2 to = from + d * length * Mathf.Clamp01(t / 0.1f + 0.05f);
            float close = Mathf.Clamp01((fire - t) / 0.16f);
            float pulse = 1f + 0.18f * Mathf.Sin(t * 60f);
            beam.Set(from, to, 1.5f * pulse * close, close);
            halo.Set(from, to, 2.9f * pulse * close, close * 0.55f);
            PlaceFang(gates, ball, aim);
            if (t >= nextRing)
            {
                nextRing = t + 0.06f;
                // 沿著光束飛出去的光環
                UltFx.Glow("ring", from, 1f, color, 0.3f).Stretch(new Vector2(0.7f, 2.2f), new Vector2(1.5f, 4.6f)).Turn(aim).MoveTo(from + d * 15f).Accelerate().Fade(0.03f, 0.1f).Order(118);
                UltFx.SparksTowards(from + d * Random.Range(0f, 10f), d, 50f, color, 5, 10f, 0.5f);
                GameFeel.Shake(0.22f, 0.12f);
            }
            if (ticks < tickCount && t >= 0.06f + ticks * (fire - 0.15f) / tickCount)
            {
                ticks++;
                UltHit.Line(Center, from + d * length, 1.35f, damage / tickCount);
                foreach (EnemyController enemy in UltHit.EnemiesNear(Center + d * 8f, 9f))
                {
                    Vector2 p = enemy.transform.position;
                    if (EnemyHazard.DistanceToLine(p, Center, to) < 1.8f) UltFx.Blast(p, 0.9f, color);
                }
            }
            yield return null;
        }
        UltFx.Ring(Center + Dir(aim) * 2.4f, 3.5f, color, 0.4f);
        beam.gameObject.SetActive(false);
        halo.gameObject.SetActive(false);
        yield return Pause(0.3f);
    }

    private void PlaceFang(FxSprite[] gates, FxSprite ball, float aim)
    {
        Vector2 d = Dir(aim);
        for (int i = 0; i < gates.Length; i++) gates[i].Place(Center + d * GateAt[i], aim);
        ball.Place(Center + d * 2.6f, 0f);
    }

    // ==================================================================
    // 法杖：FALLING SUN（大範圍，放在滑鼠位置）
    // 天上出現太陽，越來越大 → 砸下來 → 地面燃燒
    // ==================================================================
    private IEnumerator FallingSun(float damage, Color color)
    {
        const float radius = 7f;
        Vector2 target = AimPoint;
        Vector2 sky = InSky(target, 6.5f);
        Color hot = Color.Lerp(color, new Color(1f, 0.85f, 0.4f), 0.5f);
        UltScreen.Dark(0.8f, 0.2f, new Color(0.09f, 0.02f, 0f));
        UltScreen.Zoom(1.42f, 4f);
        Sfx.Play("ult_charge");

        const float grow = 0.95f;
        UltFx.Glow("sigil_outer", target, radius * 2f, color, grow + 0.8f).Size(4f, radius * 2.2f).Grow(0.6f).Turn(0f, 50f).Fade(0.2f, 0.4f).Order(48);
        UltFx.Glow("sigil_inner", target, radius * 2f, color, grow + 0.8f).Size(radius * 2.6f, radius * 2f).Grow(0.6f).Turn(0f, -70f).Fade(0.3f, 0.4f).Order(48);
        UltFx.Glow("rays", sky, 12f, hot, grow + 0.1f).Size(2f, 17f).Turn(0f, 25f).Fade(0.3f, 0.1f).Order(108);
        UltFx.Glow("glow", sky, 10f, color, grow + 0.1f).Size(2f, 19f).Fade(0.2f, 0.1f).Order(107);
        UltFx.Glow("sun", sky, 8f, hot, grow + 0.02f).Size(0.5f, 8f).Turn(0f, 45f).Fade(0.1f, 0f).Order(112);
        for (float t = 0f; t < grow; t += UltFx.Delta)
        {
            if (Random.value < 0.8f) UltFx.Gather(sky, 9f, hot, 4, 0.45f);
            GameFeel.Shake(0.05f + 0.14f * t / grow, 0.1f);
            yield return null;
        }

        // 墜落
        GameFeel.SlowMotion(0.05f, 0.5f);
        const float fall = 0.24f;
        Sfx.Play("wave");
        UltFx.Glow("sun", sky, 8f, hot, fall).Size(8f, 9.5f).Turn(45f, 200f).MoveTo(target + Vector2.up * 0.5f).Accelerate().Fade(0f, 0f).Order(112);
        UltFx.Glow("streak", (sky + target) * 0.5f, 1f, color, fall + 0.2f).Stretch(new Vector2(6f, 30f), new Vector2(17f, 34f)).Turn(90f).Fade(0.15f, 0.2f).Order(106);
        yield return Pause(fall);

        Sfx.Play("ult_boom", 1f, 0f);
        Sfx.Play("explode");
        UltScreen.Zoom(1.45f, 14f);
        BigImpact(target, radius, color);
        UltScreen.Flash(new Color(1f, 0.8f, 0.5f), 1f, 0.45f);
        UltFx.Glow("sun", target, 10f, hot, 0.5f).Size(9f, 21f).Turn(0f, 90f).Fade(0f, 0.42f).Order(111);
        for (int i = 0; i < 12; i++) Pillar(target + Dir(i * 30f) * radius * 0.72f, 2.2f, 7f, color, 0.7f, 0.04f + (i % 3) * 0.05f);
        UltHit.Circle(target, radius, damage * 0.8f, true);
        StartCoroutine(BurnGround(target, radius, damage * 0.04f, color));
        yield return Pause(0.6f);
    }

    // 地面繼續燒一下子（這時候玩家已經可以動了）
    private IEnumerator BurnGround(Vector2 target, float radius, float damage, Color color)
    {
        const int ticks = 5;
        UltFx.Glow("cracks", target, radius * 2.2f, color, ticks * 0.4f + 0.4f).Turn(40f).Fade(0.2f, 0.9f).Flicker(0.5f).Order(2);
        for (int i = 0; i < ticks; i++)
        {
            for (int k = 0; k < 9; k++)
                Pillar(target + Random.insideUnitCircle * radius, 0.9f, Random.Range(1.6f, 3.2f), color, 0.5f, Random.Range(0f, 0.35f));
            yield return Pause(0.4f);
            UltHit.Circle(target, radius, damage);
        }
    }
}

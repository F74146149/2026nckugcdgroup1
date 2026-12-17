using UnityEngine;

/// <summary>
/// 打擊特效（組員 E）。
///
///   HitEffects.EnemyHit(敵人, 傷害, 是否爆擊)
///     → 敵人一瞬間變白 + 頭上跳出傷害數字（爆擊是黃色、比較大）
///     WeaponHitBox、ProjectileController 打中敵人時已經會呼叫
///
///   HitEffects.PlayerHit(玩家)
///     → 玩家閃紅色（大約閃到無敵時間結束）
///     PlayerHealthDisplay 發現血量變少時已經會呼叫
/// </summary>
public static class HitEffects
{
    public static float EnemyWhiteTime = 0.08f;
    public static Color PlayerFlashColor = new Color(1f, 0.25f, 0.25f);
    private static float nextBlockText;

    /// <param name="scatter">數字散開多遠（大招連續打很多下時才不會全部疊在一起）</param>
    public static void EnemyHit(GameObject enemy, float damage, bool isCrit, float scatter = 0f)
    {
        if (enemy == null) return;

        // 被盾牌擋住：不閃白、不跳傷害數字
        if (enemy.TryGetComponent(out EnemyController controller) && controller.LastHitBlocked)
        {
            if (Time.time >= nextBlockText || Time.time < nextBlockText - 1f)
            {
                nextBlockText = Time.time + 0.25f;
                FloatingText.Spawn(enemy.transform.position + Vector3.up * 0.8f, "Blocked", new Color(0.75f, 0.85f, 1f));
            }
            Sfx.Play("empty", 0.7f);
            return;
        }

        HitFlash.FlashWhite(enemy, EnemyWhiteTime);
        DamagePopup.Spawn(enemy.transform.position + Vector3.up * 0.6f + (Vector3)(Random.insideUnitCircle * scatter), damage, isCrit);

        Sfx.Play(isCrit ? "crit" : "hit", 0.8f);
        if (isCrit)
        {
            // 爆擊：停頓一瞬間、鏡頭震一下（大招不停頓，動畫才會順）
            if (scatter <= 0f && !UltimateController.IsBusy) GameFeel.HitStop(0.05f);
            GameFeel.Shake(0.1f, 0.15f);
        }
    }

    /// <summary>敵人死掉：噴碎片、音效；Boss 死掉會震比較大</summary>
    public static void EnemyDied(GameObject enemy)
    {
        if (enemy == null) return;
        bool isBoss = enemy.GetComponent<BossHealthBar>() != null;
        DeathBurst.Spawn(enemy.transform.position, isBoss ? new Color(1f, 0.75f, 0.3f) : new Color(0.85f, 0.75f, 0.55f), isBoss ? 60 : 12, isBoss ? 2f : 1f);
        Sfx.Play(isBoss ? "boss_die" : "enemy_die", isBoss ? 1f : 0.7f);
        if (isBoss)
        {
            GameFeel.HitStop(0.15f);
            GameFeel.Shake(0.4f, 0.6f);
        }
    }

    public static void PlayerHit(GameObject player)
    {
        if (player == null) return;

        // 0.08 秒一亮一暗，閃 6 下 ≈ 0.9 秒，跟玩家 1 秒的無敵時間差不多
        HitFlash.Flash(player, PlayerFlashColor, 0.08f, 6);
        Sfx.Play("player_hurt");
        GameFeel.HitStop(0.07f);
        GameFeel.Shake(0.22f, 0.25f);
    }
}

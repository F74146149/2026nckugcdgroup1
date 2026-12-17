using UnityEngine;

/// <summary>
/// 一間房間的難度（GameManager 依照第幾間房間算出來，交給 WaveManager 套到生出來的敵人身上）。
/// 第 1 間全部是 1 倍，越後面越強。
/// </summary>
[System.Serializable]
public struct RoomDifficulty
{
    public int room;
    /// <summary>敵人血量幾倍</summary>
    public float healthMultiplier;
    /// <summary>敵人移動速度幾倍</summary>
    public float speedMultiplier;
    /// <summary>敵人攻擊頻率幾倍（2 = 兩次攻擊之間只等一半的時間）</summary>
    public float attackRate;
    /// <summary>每波敵人數量幾倍</summary>
    public float countMultiplier;
    /// <summary>敵人掉的金幣幾倍</summary>
    public float goldMultiplier;
    /// <summary>敵人攻擊多扣幾格</summary>
    public int extraDamage;
    /// <summary>這間有幾波（0 = 用 WaveManager 自己的設定）</summary>
    public int waves;

    /// <summary>沒有加強（第 1 間的難度）</summary>
    public static RoomDifficulty Normal => new RoomDifficulty
    {
        room = 1,
        healthMultiplier = 1f,
        speedMultiplier = 1f,
        attackRate = 1f,
        countMultiplier = 1f,
        goldMultiplier = 1f,
        extraDamage = 0,
        waves = 0,
    };

    /// <summary>把難度套到一隻剛生出來的敵人身上（要在它開始動之前呼叫）</summary>
    public void ApplyTo(EnemyController enemy)
    {
        if (enemy == null) return;

        enemy.currentHealth *= healthMultiplier;
        enemy.EnemySpeed *= speedMultiplier;
        if (attackRate > 0f) enemy.attackCooldown /= attackRate;
        enemy.contactDamage += extraDamage;   // 近戰、遠程子彈都用這個
        enemy.goldDrop = Mathf.RoundToInt(enemy.goldDrop * goldMultiplier);

        EnemyContactDamage contact = enemy.GetComponentInChildren<EnemyContactDamage>(true);
        if (contact != null) contact.AddDamage(extraDamage);   // 衝撞敵人

        EnemyBehaviour behaviour = enemy.GetComponent<EnemyBehaviour>();
        if (behaviour != null) behaviour.Room = Mathf.Max(1, room);   // 越後面招式越難（例如一次射更多發）
    }

    public override string ToString()
    {
        return "Room " + room + ": HP x" + healthMultiplier.ToString("0.00") + ", speed x" + speedMultiplier.ToString("0.00") +
               ", attack rate x" + attackRate.ToString("0.00") + ", count x" + countMultiplier.ToString("0.00") + ", gold x" + goldMultiplier.ToString("0.00") +
               ", +" + extraDamage + " damage, " + waves + " waves";
    }
}

using UnityEngine;
using System.Collections.Generic;


public class WeaponHitBox : MonoBehaviour
{
    private SwordController weaponController;
    private HashSet<EnemyController> hitEnemies = new HashSet<EnemyController>();

    // ===== 讓武器圖片跟攻擊範圍一致（組員 E）=====
    // 換武器時：圖片縮放成 WeaponData 的 Weapon Length，刀柄放在玩家旁邊。
    // 攻擊範圍就是「從刀柄到刀尖、揮過的那個扇形」（SweepHit），所以「看到砍到哪裡」就是「打得到哪裡」。
    [Header("Fit hitbox to sprite")]
    [Tooltip("換武器時自動調整圖片大小和攻擊範圍")]
    [SerializeField] private bool fitToSprite = true;
    [Tooltip("刀柄離玩家中心多遠（Unity 單位）")]
    [SerializeField] private float gripDistance = 0.35f;
    [Tooltip("WeaponData 沒設定長度時用這個長度")]
    [SerializeField] private float defaultLength = 2f;

    private SpriteRenderer spriteRenderer;
    private WeaponManager weaponManager;
    private Sprite fittedSprite;
    private float fittedLength = -1f;

    /// <summary>武器尖端離玩家中心多遠（弓、弩從這裡射出箭）</summary>
    public float TipDistance => gripDistance + (fittedLength > 0f ? fittedLength : defaultLength);

    void Start()
    {
        weaponController = GetComponentInParent<SwordController>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        weaponManager = GetComponentInParent<WeaponManager>();
        FitIfChanged();
    }

    void Update()
    {
        // 撿到新武器時圖片會換掉，這裡發現了就重新調整
        FitIfChanged();
    }

    /// <summary>打中一隻敵人（同一刀只會打中同一隻一次）</summary>
    private void Hit(EnemyController enemy)
    {
        if (enemy == null || hitEnemies.Contains(enemy)) return;
        if (weaponController == null) weaponController = GetComponentInParent<SwordController>();

        hitEnemies.Add(enemy);

        WeaponData weapon = weaponController.CurrentWeapon;
        if (weapon != null) enemy.Knockback(weapon.PushDistance, weapon.StaggerTime);
        else enemy.Knockback();

        // 套用被動能力（攻擊力、爆擊）後的傷害（組員 E 的 DamageCalculator）
        float damage = DamageCalculator.Calculate(weaponController.CurrentDamage, out bool isCrit);
        enemy.TakeDamage_E(damage);
        HitEffects.EnemyHit(enemy.gameObject, damage, isCrit);
    }

    /// <summary>
    /// 揮砍時由 SwordController 每一幀呼叫：這一幀劍從 fromOffset 掃到 toOffset（相對瞄準方向 aimAngle 的角度），
    /// 掃過的扇形裡有敵人就算打中。
    /// 劍甩得很快時，物理碰撞每秒只檢查 50 次，可能一次就跳過敵人，所以用掃過的角度自己算。
    /// </summary>
    public void SweepHit(Vector2 pivot, float aimAngle, float fromOffset, float toOffset)
    {
        float length = fittedLength > 0f ? fittedLength : defaultLength;
        float inner = gripDistance;
        float outer = gripDistance + length;
        float low = Mathf.Min(fromOffset, toOffset);
        float high = Mathf.Max(fromOffset, toOffset);

        // 用同一個清單重複裝結果，不會每一幀產生垃圾
        Physics2D.OverlapCircle(pivot, outer + 1.5f, EnemyFilter, nearby);
        foreach (Collider2D col in nearby)
        {
            if (col.isTrigger) continue;   // 只看敵人的身體
            EnemyController enemy = col.GetComponentInParent<EnemyController>();
            if (enemy == null || hitEnemies.Contains(enemy)) continue;

            Vector2 toEnemy = (Vector2)col.bounds.center - pivot;
            float distance = toEnemy.magnitude;
            float radius = Mathf.Max(col.bounds.extents.x, col.bounds.extents.y);

            // 太近（在刀柄裡面）或太遠（超過刀尖）就打不到
            if (distance + radius < inner || distance - radius > outer) continue;

            if (InSweep(toEnemy, radius, aimAngle, low, high)) Hit(enemy);
        }

        // 順便砍掉飛過來的敵人子彈
        Physics2D.OverlapCircle(pivot, outer + 0.5f, BulletFilter, nearby);
        foreach (Collider2D col in nearby)
        {
            EnemyProjectile bullet = col.GetComponentInParent<EnemyProjectile>();
            if (bullet == null) continue;
            Vector2 toBullet = (Vector2)col.bounds.center - pivot;
            float radius = Mathf.Max(col.bounds.extents.x, col.bounds.extents.y);
            if (InSweep(toBullet, radius, aimAngle, low, high)) bullet.CutDown();
        }
    }

    // 這個東西在不在劍掃過的扇形裡（low～high 是相對瞄準方向的角度）
    private static bool InSweep(Vector2 toTarget, float radius, float aimAngle, float low, float high)
    {
        // 在瞄準方向的幾度，以及它本身佔幾度（越近佔越多）
        float distance = toTarget.magnitude;
        float offset = Mathf.DeltaAngle(aimAngle, Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg);
        float halfWidth = distance > radius ? Mathf.Asin(radius / distance) * Mathf.Rad2Deg : 180f;

        // 迴旋斬會掃超過 180 度，所以多比對轉一圈之後的角度
        for (int turn = -1; turn <= 1; turn++)
        {
            float o = offset + turn * 360f;
            if (o + halfWidth >= low && o - halfWidth <= high) return true;
        }
        return false;
    }

    private readonly List<Collider2D> nearby = new List<Collider2D>();
    private static readonly ContactFilter2D BulletFilter = new ContactFilter2D { useTriggers = true };
    private static readonly ContactFilter2D EnemyFilter = new ContactFilter2D { useTriggers = false };

    public void ResetHitEnemies()
    {
        hitEnemies.Clear();
    }

    // ===== 讓武器圖片跟攻擊範圍一致 =====

    private void FitIfChanged()
    {
        if (!fitToSprite || spriteRenderer == null || spriteRenderer.sprite == null) return;

        float length = defaultLength;
        if (weaponManager != null && weaponManager.CurrentWeaponData != null)
        {
            length = weaponManager.CurrentWeaponData.WeaponLength;
        }

        if (spriteRenderer.sprite == fittedSprite && Mathf.Approximately(length, fittedLength)) return;
        FitToSprite(spriteRenderer.sprite, length);
    }

    /// <summary>把圖片縮放成 length 長，刀柄放在玩家旁邊</summary>
    public void FitToSprite(Sprite sprite, float length)
    {
        fittedSprite = sprite;
        fittedLength = length;

        // 1. 圖片的實際形狀（匯入圖片時 Unity 依透明度描出來的外框）
        List<Vector2[]> paths = new List<Vector2[]>();
        List<Vector2> buffer = new List<Vector2>();
        int shapeCount = sprite.GetPhysicsShapeCount();
        for (int i = 0; i < shapeCount; i++)
        {
            buffer.Clear();
            sprite.GetPhysicsShape(i, buffer);
            if (buffer.Count >= 3) paths.Add(buffer.ToArray());
        }
        if (paths.Count == 0)
        {
            // 沒有外框資料就用整張圖的範圍
            Bounds b = sprite.bounds;
            paths.Add(new[]
            {
                new Vector2(b.min.x, b.min.y), new Vector2(b.max.x, b.min.y),
                new Vector2(b.max.x, b.max.y), new Vector2(b.min.x, b.max.y),
            });
        }

        // 2. 形狀的範圍（圖片是橫的，刀柄在左邊）
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (Vector2[] path in paths)
        {
            foreach (Vector2 p in path)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
        }
        float spriteLength = maxX - minX;
        if (spriteLength <= 0.0001f) return;

        // 3. 縮放成指定長度，刀柄（最左邊）放在離玩家 gripDistance 的地方，上下置中
        float scale = length / spriteLength;
        transform.localScale = new Vector3(scale, scale, 1f);
        transform.localPosition = new Vector3(
            gripDistance - minX * scale,
            -(minY + maxY) * 0.5f * scale,
            transform.localPosition.z);

        // 4. 劍身上的 Collider 全部關掉。
        //    打到敵人是用上面的 SweepHit 算的，不需要 Collider。開著的話，Unity 會把劍當成玩家身體的一部分：
        //    轉滑鼠時每次都要重算形狀，而且劍掃過地上的武器、水、敵人都會觸發一堆碰撞事件。
        foreach (Collider2D col in GetComponents<Collider2D>()) col.enabled = false;
    }
}

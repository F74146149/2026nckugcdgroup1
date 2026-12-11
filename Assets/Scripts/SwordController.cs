using UnityEngine;

/// <summary>
/// 拿在手上的武器（SwordPivot 上）。依照 WeaponData 的攻擊方式動作：
///   Swing        揮砍（刀、重型刀、快速刀）：點一下揮一刀，可以連擊
///   ChargeSwing  蓄力揮砍（蓄力刀）：按住蓄力、放開揮一刀，蓄越久越痛
///   ChargeShot   蓄力射擊（弓）：按住拉弓、放開射箭，蓄力不夠射不出去
///   Shot         直接射擊（弩）：點一下就射
///   Cast         指定施放（法器）：在滑鼠的位置放法陣，一下子後爆炸
/// </summary>
public class SwordController : MonoBehaviour
{
    private Camera mainCamera;
    private SkillController skillController;
    private WeaponHitBox weaponHitBox;
    //近戰攻擊系統
    private bool isAttacking = false;
    /// <summary>整段攻擊（前搖＋揮砍＋後搖）期間都是 true</summary>
    public bool IsCurrentlyAttacking => isAttacking;
    private float attackTimer = 0f;
    [SerializeField] private WeaponData weaponData;

    private AttackData currentAttack;

    public float CurrentDamage { get; private set; }

    private float currentAttackDuration;

    public float angle;
    private float startAngle = 0f;

    private int MaxComboStep =>
    weaponData != null && weaponData.ComboAttacks != null
    ? weaponData.ComboAttacks.Length
    : 0;

    private int comboStep = 0;
    private float comboResetTimer = 0f;
    private bool comboQueued = false;

    // ===== 揮劍動作（組員 E）=====
    // 平常劍放在瞄準方向的旁邊；攻擊分成三段：
    //   前搖：劍往後拉（打不到人）
    //   揮砍：劍快速甩到另一邊（這段才打得到人）
    //   後搖：劍停在另一邊收招（打不到人）
    // 三段的時間照 AttackData 的 duration 按比例切，所以改 duration 或攻擊速度，動作會跟著變快變慢。
    [Header("Swing animation")]
    [Tooltip("平常劍放在瞄準方向旁邊幾度（0 = 直直指向滑鼠）")]
    [Range(0f, 150f)] [SerializeField] private float restAngle = 80f;
    [Tooltip("前搖：攻擊時間的前百分之幾用來把劍往後拉（這段打不到人）")]
    [Range(0f, 0.6f)] [SerializeField] private float windupRatio = 0.3f;
    [Tooltip("後搖：攻擊時間的最後百分之幾劍停在另一邊收招（這段打不到人）")]
    [Range(0f, 0.6f)] [SerializeField] private float recoveryRatio = 0.25f;
    [Tooltip("前搖時劍比起始位置多往後拉幾度")]
    [SerializeField] private float windupPullBack = 20f;
    [Tooltip("揮砍時甩過頭幾度，後搖再收回來")]
    [SerializeField] private float followThrough = 10f;
    [Tooltip("停手後，劍回到原本那一邊的速度（越大越快）")]
    [SerializeField] private float returnSharpness = 12f;
    [Tooltip("攻擊速度倍率：2 = 揮兩倍快（前搖、揮砍、後搖一起變短）")]
    [Min(0.1f)] public float attackSpeedMultiplier = 1f;

    [Header("Charge / ranged / cast weapons")]
    [Tooltip("弓、弩射出的箭（留空 = 用槍的子彈 Prefab）")]
    [SerializeField] private GameObject projectilePrefab;
    [Tooltip("蓄力時武器慢慢變成這個顏色")]
    [SerializeField] private Color chargeColor = new Color(1f, 0.7f, 0.25f);
    [Tooltip("蓄力刀蓄力時，劍最多再往後拉幾度")]
    [SerializeField] private float chargePullBack = 45f;

    public enum SwingPhase { Idle, Windup, Swing, Recovery }

    /// <summary>現在是哪一段動作</summary>
    public SwingPhase Phase { get; private set; } = SwingPhase.Idle;

    /// <summary>只有「揮砍」那一段劍才打得到敵人</summary>
    public bool IsHitboxActive => isAttacking && Phase == SwingPhase.Swing;

    /// <summary>劍現在偏離瞄準方向幾度（正 = 逆時針那一邊）</summary>
    public float CurrentOffset => currentOffset;

    /// <summary>正在蓄力（蓄力刀、弓）</summary>
    public bool IsCharging => charging;
    /// <summary>蓄力了幾成（0～1）</summary>
    public float Charge01 => weaponData != null ? Mathf.Clamp01(chargeTimer / weaponData.ChargeTime) : 0f;
    /// <summary>射出幾發了（測試用）</summary>
    public int ShotsFired { get; private set; }
    public ProjectileController LastProjectile { get; private set; }
    public MagicCircle LastCast { get; private set; }
    public WeaponData CurrentWeapon => weaponData;

    private float currentOffset;      // 劍現在偏離瞄準方向幾度
    private float restOffset;         // 沒在攻擊時，劍要停在偏幾度的地方
    private float attackFromOffset;   // 這一刀開始時劍在哪
    private float windupTarget;       // 前搖拉到哪
    private float swingEnd;           // 揮到哪
    private float recoveryEnd;        // 收招停在哪
    private float activeWindupRatio;  // 這一刀的前搖比例（蓄力刀放開時沒有前搖，蓄力就是前搖）

    private bool charging;
    private float chargeTimer;
    private float chargeDamageMultiplier = 1f;
    private float nextFireTime;
    private Vector2 mouseWorld;
    private SpriteRenderer weaponSprite;
    private Color weaponBaseColor = Color.white;

    void Start()
    {
        mainCamera = Camera.main;
        skillController = GetComponentInParent<SkillController>();
        weaponHitBox = GetComponentInChildren<WeaponHitBox>();
        if (weaponHitBox != null) weaponSprite = weaponHitBox.GetComponent<SpriteRenderer>();

        // 沒指定箭的話，用槍的子彈
        if (projectilePrefab == null && skillController != null)
        {
            GunContorller gun = skillController.GetComponentInChildren<GunContorller>(true);
            if (gun != null) projectilePrefab = gun.ProjectilePrefab;
        }

        restOffset = DefaultRestOffset();
        currentOffset = restOffset;
    }

    void OnDisable()
    {
        // 切成槍的時候劍會被關掉，順便取消蓄力
        if (charging) EndCharge();
    }

    void Update()
    {
        if (mainCamera != null)
        {
            Vector3 mousePosition = Input.mousePosition;
            mousePosition.z = -mainCamera.transform.position.z;
            Vector3 worldMousePosition = mainCamera.ScreenToWorldPoint(mousePosition);
            mouseWorld = worldMousePosition;

            Vector2 direction = (Vector2)(worldMousePosition - transform.position);
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            if (angle < 0)
            {
                angle += 360f;
            }
        }

        if (Input.GetMouseButtonDown(0)) PressAttack();
        if (Input.GetMouseButtonUp(0)) ReleaseAttack();

        if (isAttacking)
        {
            AttackRotation();
            return;
        }

        if (charging)
        {
            UpdateCharge();
            return;
        }

        // ===== 沒在攻擊：劍放在瞄準方向的旁邊（遠程武器直接指向滑鼠）=====
        if (comboResetTimer > 0f)
        {
            comboResetTimer -= Time.deltaTime;

            if (comboResetTimer <= 0)
            {
                comboStep = 0;
                restOffset = DefaultRestOffset(); // 停手了，劍回到原本那一邊
                Debug.Log("combo reset!");
            }
        }

        currentOffset = Mathf.Lerp(currentOffset, restOffset, 1f - Mathf.Exp(-returnSharpness * Time.deltaTime));
        transform.rotation = Quaternion.Euler(0f, 0f, angle + currentOffset);
    }

    // ===== 按下 / 放開攻擊鍵 =====

    /// <summary>按下攻擊鍵（滑鼠左鍵）</summary>
    public void PressAttack()
    {
        if (skillController != null && skillController.IsGunMode) return;
        if (weaponData == null) return;

        switch (weaponData.AttackType)
        {
            case WeaponAttackType.Swing:
                TryAttack();
                break;

            case WeaponAttackType.ChargeSwing:
                if (!isAttacking && !charging) BeginCharge();
                break;

            case WeaponAttackType.ChargeShot:
                if (!charging && Time.time >= nextFireTime) BeginCharge();
                break;

            case WeaponAttackType.Shot:
                if (Time.time >= nextFireTime)
                {
                    FireProjectile(weaponData.ProjectileDamage, weaponData.ProjectileSpeed);
                    nextFireTime = Time.time + weaponData.FireCooldown;
                }
                break;

            case WeaponAttackType.Cast:
                if (Time.time >= nextFireTime)
                {
                    LastCast = MagicCircle.Spawn(GetCastTarget(), weaponData.CastRadius, weaponData.CastDelay,
                                                 weaponData.CastDamage, weaponData.CastColor);
                    nextFireTime = Time.time + weaponData.CastCooldown;
                }
                break;
        }
    }

    /// <summary>放開攻擊鍵：蓄力武器在這時候出手</summary>
    public void ReleaseAttack()
    {
        if (!charging || weaponData == null) return;

        float charge = Charge01;
        EndCharge();

        if (weaponData.AttackType == WeaponAttackType.ChargeSwing)
        {
            // 蓄越久越痛：沒蓄 = 1 倍，蓄滿 = Max Charge Multiplier 倍
            chargeDamageMultiplier = Mathf.Lerp(1f, weaponData.MaxChargeMultiplier, charge);
            comboStep = 1;
            StartAttack(true);
        }
        else if (weaponData.AttackType == WeaponAttackType.ChargeShot)
        {
            if (charge < weaponData.MinCharge) return;   // 弓沒拉開就射不出去

            float power = weaponData.MinCharge >= 1f ? 1f : (charge - weaponData.MinCharge) / (1f - weaponData.MinCharge);
            FireProjectile(weaponData.ProjectileDamage * Mathf.Lerp(1f, weaponData.MaxChargeMultiplier, power),
                           weaponData.ProjectileSpeed * Mathf.Lerp(0.6f, 1.2f, power));
            nextFireTime = Time.time + weaponData.FireCooldown;
        }
    }

    /// <summary>按下攻擊鍵：沒在攻擊就揮第一刀（或接下一段連擊），快結束時按就排進下一刀</summary>
    public void TryAttack()
    {
        if (skillController != null && skillController.IsGunMode) return;

        if (!isAttacking)
        {
            comboStep = comboStep == 0 ? 1 : comboStep + 1;
            StartAttack(false);
        }
        else if (comboStep < MaxComboStep &&
                 attackTimer >= currentAttackDuration - weaponData.ComboInputWindow)
        {
            comboQueued = true;

            Debug.Log("Next Attack Queued!");
        }
    }

    // ===== 蓄力 =====

    private void BeginCharge()
    {
        charging = true;
        chargeTimer = 0f;
        comboResetTimer = 0f;
        if (weaponSprite != null) weaponBaseColor = weaponSprite.color;
    }

    private void UpdateCharge()
    {
        chargeTimer += Time.deltaTime;
        float c = Charge01;

        // 蓄力刀：劍越拉越後面；弓：指向滑鼠。蓄滿之後會微微抖動
        float target = weaponData.IsMelee ? DefaultRestOffset() + Mathf.Sign(DefaultRestOffset()) * chargePullBack * c : 0f;
        if (c >= 1f) target += Mathf.Sin(Time.time * 60f) * 2f;
        currentOffset = Mathf.Lerp(currentOffset, target, 1f - Mathf.Exp(-returnSharpness * Time.deltaTime));
        transform.rotation = Quaternion.Euler(0f, 0f, angle + currentOffset);

        if (weaponSprite != null)
        {
            Color glow = c >= 1f ? Color.Lerp(chargeColor, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 25f)) : chargeColor;
            weaponSprite.color = Color.Lerp(weaponBaseColor, glow, c);
        }
    }

    private void EndCharge()
    {
        charging = false;
        if (weaponSprite != null) weaponSprite.color = weaponBaseColor;
    }

    // ===== 射擊 / 施放 =====

    private void FireProjectile(float damage, float speed)
    {
        if (projectilePrefab == null)
        {
            Debug.LogWarning("SwordController：沒有可以射的子彈 Prefab", this);
            return;
        }

        Vector2 dir = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
        float tip = weaponHitBox != null ? weaponHitBox.TipDistance : 1f;
        Vector3 spawn = transform.position + (Vector3)(dir * tip);

        GameObject shot = Instantiate(projectilePrefab, spawn, Quaternion.identity);
        ProjectileController pc = shot.GetComponent<ProjectileController>();
        if (pc != null) pc.Launch(dir, speed, damage, weaponData.ProjectileColor);

        LastProjectile = pc;
        ShotsFired++;
    }

    /// <summary>法陣會放在哪：滑鼠的位置，太遠的話放在最遠距離</summary>
    public Vector2 GetCastTarget()
    {
        Vector2 origin = transform.position;
        Vector2 toMouse = mouseWorld - origin;
        float range = weaponData != null ? weaponData.CastRange : 6f;
        if (toMouse.magnitude > range) toMouse = toMouse.normalized * range;
        return origin + toMouse;
    }

    // ===== 揮砍 =====

    void AttackRotation()
    {
        float prevT = Mathf.Clamp01(attackTimer / currentAttackDuration);
        attackTimer += Time.deltaTime;

        float t = Mathf.Clamp01(attackTimer / currentAttackDuration);
        float swingRatio = Mathf.Max(0.05f, 1f - activeWindupRatio - recoveryRatio);
        float windup = 1f - swingRatio - recoveryRatio;   // 實際的前搖比例（三段加起來 = 1）

        // 這一幀劍在「揮砍」那一段掃過的角度，交給 WeaponHitBox 檢查有沒有打到敵人
        float sweepFrom = Mathf.Max(prevT, windup);
        float sweepTo = Mathf.Min(t, windup + swingRatio);
        if (weaponHitBox != null && sweepTo >= sweepFrom && t >= windup)
        {
            weaponHitBox.SweepHit(transform.position, startAngle,
                Mathf.Lerp(windupTarget, swingEnd, EaseOut((sweepFrom - windup) / swingRatio)),
                Mathf.Lerp(windupTarget, swingEnd, EaseOut((sweepTo - windup) / swingRatio)));
        }

        if (t < windup)
        {
            // 前搖：從現在的位置拉到起始角度後面一點，慢慢加速
            Phase = SwingPhase.Windup;
            currentOffset = Mathf.Lerp(attackFromOffset, windupTarget, EaseInOut(t / windup));
        }
        else if (t < windup + swingRatio)
        {
            // 揮砍：一口氣甩到另一邊，一開始最快
            Phase = SwingPhase.Swing;
            currentOffset = Mathf.Lerp(windupTarget, swingEnd, EaseOut((t - windup) / swingRatio));
        }
        else
        {
            // 後搖：停在另一邊收招
            Phase = SwingPhase.Recovery;
            float p = recoveryRatio > 0f ? (t - windup - swingRatio) / recoveryRatio : 1f;
            currentOffset = Mathf.Lerp(swingEnd, recoveryEnd, EaseOut(Mathf.Clamp01(p)));
        }

        transform.rotation = Quaternion.Euler(0f, 0f, startAngle + currentOffset);

        if (attackTimer >= currentAttackDuration)
        {
            isAttacking = false;
            Phase = SwingPhase.Idle;
            currentOffset = recoveryEnd;
            restOffset = recoveryEnd;   // 劍先停在揮過去的那一邊

            if (comboStep >= MaxComboStep)
            {
                comboStep = 0;
                comboQueued = false;
                // 整套連擊打完，過一下子劍回到原本那一邊
                comboResetTimer = weaponData.ComboResetDuration;

                Debug.Log("Combo finished!");
            }
            else if (comboQueued)
            {
                comboStep++;

                comboQueued = false;

                Debug.Log("Combo Step: " + comboStep);

                StartAttack(false);
            }
            else
            {
                comboResetTimer = weaponData.ComboResetDuration;
            }
        }
    }

    void StartAttack(bool charged)
    {
        if (weaponData == null ||
        weaponData.ComboAttacks == null ||
        weaponData.ComboAttacks.Length == 0)
        {
            Debug.LogError("尚未設定有效的 WeaponData！");
            comboStep = 0;
            return;
        }

        if (comboStep < 1 || comboStep > MaxComboStep)
        {
            Debug.LogError("Combo Step 超出 AttackData 範圍！");
            comboStep = 0;
            return;
        }

        isAttacking = true;
        attackTimer = 0f;
        startAngle = angle;   // 這一刀的方向在開始時就決定

        comboResetTimer = 0f;

        if (weaponHitBox != null) weaponHitBox.ResetHitEnemies();

        currentAttack = weaponData.ComboAttacks[comboStep - 1];
        currentAttackDuration = Mathf.Max(0.01f, currentAttack.duration / attackSpeedMultiplier);
        CurrentDamage = currentAttack.damage * chargeDamageMultiplier;
        chargeDamageMultiplier = 1f;
        activeWindupRatio = charged ? 0f : windupRatio;   // 蓄力刀放開就直接揮

        // 算好這一刀三段動作的角度（AttackData 的角度太小時，至少從一邊的 restAngle 甩到另一邊）
        float s = currentAttack.startAngle;
        float e = currentAttack.endAngle;
        float back = s >= e ? 1f : -1f;                               // 這一刀從哪一邊開始
        float fromSide = back * Mathf.Max(Mathf.Abs(s), restAngle);   // 起始那一邊
        float toSide = -back * Mathf.Max(Mathf.Abs(e), restAngle);    // 甩到的那一邊

        attackFromOffset = currentOffset;
        // 前搖：再往後拉一點（蓄力刀已經拉好了，就從現在的位置揮）
        windupTarget = charged ? currentOffset : fromSide + back * windupPullBack;
        swingEnd = toSide - back * followThrough;          // 揮砍：甩過頭一點
        recoveryEnd = toSide;                              // 後搖：收回到另一邊的旁邊
        Phase = charged ? SwingPhase.Swing : SwingPhase.Windup;
    }

    public void SetWeaponData(WeaponData newWeaponData)
    {
        if (newWeaponData == null)
        {
            Debug.LogError("傳入的 WeaponData 為空！");
            return;
        }

        if (charging) EndCharge();
        weaponData = newWeaponData;

        isAttacking = false;
        Phase = SwingPhase.Idle;
        attackTimer = 0f;
        comboStep = 0;
        comboResetTimer = 0f;
        comboQueued = false;
        chargeDamageMultiplier = 1f;
        nextFireTime = 0f;
        restOffset = DefaultRestOffset();

        Debug.Log("目前裝備武器：" + weaponData.WeaponName);
    }

    // 平常劍放的那一邊：第一刀從哪一邊開始揮，就放在哪一邊；遠程武器直接指向滑鼠
    private float DefaultRestOffset()
    {
        if (weaponData != null && !weaponData.IsMelee) return 0f;

        float side = 1f;
        if (weaponData != null && weaponData.ComboAttacks != null && weaponData.ComboAttacks.Length > 0)
        {
            AttackData first = weaponData.ComboAttacks[0];
            side = first.startAngle >= first.endAngle ? 1f : -1f;
        }
        return side * restAngle;
    }

    private static float EaseInOut(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private static float EaseOut(float x)
    {
        x = Mathf.Clamp01(x);
        return 1f - (1f - x) * (1f - x) * (1f - x);
    }
}

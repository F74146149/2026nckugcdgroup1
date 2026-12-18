using UnityEngine;

/// <summary>
/// 拿在手上的武器（SwordPivot 上）。依照 WeaponData 的攻擊方式動作：
///   Swing        揮砍（刀、重型刀、快速刀）：點一下揮一刀，可以連擊
///   ChargeSwing  蓄力揮砍（蓄力刀）：按住蓄力、放開揮一刀，蓄越久越痛
///   ChargeShot   蓄力射擊（弓）：按住拉弓、放開射箭，蓄力不夠射不出去
///   Shot         直接射擊（弩）：點一下就射
///   Cast         指定施放（法器）：在滑鼠的位置放法陣，一下子後爆炸
///
/// 點一下滑鼠左鍵攻擊一次；按住超過 Hold Delay 秒會自動一直攻擊（HoldAttack）：揮砍一直連擊、弩和法器一直射、蓄力武器蓄滿自動放開再重新蓄力。
///
/// Combo（WeaponData 的 Finisher）：連續攻擊 Finisher After 下之後，下一次攻擊變成特殊攻擊，
/// 例如劍的劍氣、弓的貫穿強化箭。集滿時玩家頭上的小方塊和武器會發金光。
///
/// 大招（R）：UltimateController，放大招的時候不能普通攻擊。
///
/// 消耗：每次攻擊會用掉體力或魔力（WeaponData 的 Stamina Cost / Mana Cost），不夠就不能攻擊。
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

    // ===== 滑鼠左鍵：點一下、按住（組員 E）=====
    [Header("Click / hold")]
    [Tooltip("按住超過幾秒才算「長按」、開始自動連續攻擊。比這個短就是點一下，只攻擊一次")]
    [Min(0f)] [SerializeField] private float holdDelay = 0.25f;

    // 長按時自動開始的蓄力，蓄不到這麼多就放開 = 玩家想停手，取消、不揮
    private const float RepeatChargeMin = 0.4f;

    private System.Func<bool> mouseDown = () => Input.GetMouseButtonDown(0);
    private System.Func<bool> mouseHeld = () => Input.GetMouseButton(0);
    private bool pressed;             // 這次按住是在遊戲中按下去的（不是在商店、暫停選單按按鈕）
    private float pressedAt;
    private bool autoReleased;        // 這次按住已經自動放出過一次蓄力攻擊
    private bool queuedByHold;        // 排好的下一刀是長按排的（不是玩家多點一下）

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
    /// <summary>實際的攻擊速度倍率（含被動能力）</summary>
    public float AttackSpeed => Mathf.Max(0.1f, attackSpeedMultiplier * (PlayerStats.Instance != null ? PlayerStats.Instance.AttackSpeed : 1f));
    private static float ChargeSpeed => PlayerStats.Instance != null ? Mathf.Max(0.1f, PlayerStats.Instance.ChargeSpeed) : 1f;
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

    // ===== Combo =====
    /// <summary>已經連續攻擊幾下（集滿後下一次是特殊攻擊）</summary>
    public int ComboCount => comboCount;
    /// <summary>下一次攻擊是特殊攻擊</summary>
    public bool FinisherReady => weaponData != null && weaponData.Finisher != WeaponFinisher.None && comboCount >= FinisherNeeds;
    /// <summary>要先打幾下（被動能力可以減少，最少 1 下）</summary>
    public int FinisherNeeds => weaponData == null ? 1 :
        Mathf.Max(1, weaponData.FinisherAfter - (PlayerStats.Instance != null ? PlayerStats.Instance.ComboCut : 0));
    /// <summary>上一次放出的特殊攻擊</summary>
    public WeaponFinisher LastFinisher { get; private set; }
    /// <summary>特殊攻擊放了幾次</summary>
    public int FinishersUsed { get; private set; }
    public SlashWave LastWave { get; private set; }

    private static readonly Color ReadyGlow = new Color(1f, 0.82f, 0.3f);
    private static readonly Color WaveColor = new Color(0.6f, 0.92f, 1f);
    private static readonly Color SlamColor = new Color(1f, 0.6f, 0.2f);
    private static readonly Color KnifeColor = new Color(0.85f, 0.88f, 0.95f);

    private int comboCount;
    private float lastAttackTime;
    private WeaponFinisher attackFinisher = WeaponFinisher.None;   // 這一刀要放的特殊攻擊
    private bool attackFinisherFired;
    private bool spinning;                                         // 迴旋斬：這一刀轉一整圈
    private float spinBack;
    private ComboPips pips;
    private HitFlash playerFlash;
    private PlayerResources resources;   // 魔力、體力
    private bool chargeFromMouse;        // 這次蓄力是按滑鼠開始的
    private bool autoResting;            // 自動攻擊：體力用完，先喘口氣
    private const float AutoReleaseAfter = 0.06f;   // 自動攻擊：蓄滿後多久自動放開
    private bool wasReady;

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
        if (weaponSprite != null) weaponBaseColor = weaponSprite.color;
        Transform body = skillController != null ? skillController.transform : transform;
        pips = ComboPips.Create(body);
        resources = body.GetComponent<PlayerResources>();
        if (resources == null) resources = body.gameObject.AddComponent<PlayerResources>();
        if (body.GetComponent<UltimateController>() == null) body.gameObject.AddComponent<UltimateController>();
    }

    // 集滿時武器發金光；太久沒攻擊就重新算；更新頭上的小方塊
    private void UpdateCombo()
    {
        if (comboCount > 0 && !isAttacking && !charging && weaponData != null &&
            Time.time - lastAttackTime > weaponData.FinisherKeepTime)
        {
            comboCount = 0;
        }

        bool hasFinisher = weaponData != null && weaponData.Finisher != WeaponFinisher.None;
        if (pips != null) pips.Set(comboCount, hasFinisher ? FinisherNeeds : 0, FinisherReady);
        if (FinisherReady && !wasReady) Sfx.Play("ready", 0.7f);
        wasReady = FinisherReady;

        if (weaponSprite == null || charging) return;
        if (playerFlash == null && skillController != null) playerFlash = skillController.GetComponent<HitFlash>();
        if (playerFlash != null && playerFlash.IsFlashing) return;   // 玩家受傷閃紅時先不要動顏色
        weaponSprite.color = FinisherReady
            ? Color.Lerp(weaponBaseColor, ReadyGlow, 0.55f + 0.45f * Mathf.Sin(Time.time * 12f))
            : weaponBaseColor;
    }

    /// <summary>每次真的出手時呼叫：這一次是不是特殊攻擊？</summary>
    private WeaponFinisher RegisterAttack()
    {
        lastAttackTime = Time.time;
        if (FinisherReady)
        {
            comboCount = 0;
            FinishersUsed++;
            LastFinisher = weaponData.Finisher;
            GameFeel.Shake(0.14f, 0.2f);
            return LastFinisher;
        }
        if (weaponData != null && weaponData.Finisher != WeaponFinisher.None) comboCount++;
        return WeaponFinisher.None;
    }

    void OnDisable()
    {
        // 切成槍的時候劍會被關掉，順便取消蓄力
        if (charging) EndCharge();
    }

    void Update()
    {
        if (Time.timeScale <= 0f)
        {
            // 暫停、商店開著時不轉武器，點按鈕也不會變成攻擊
            if (!mouseHeld()) pressed = false;
            return;
        }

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

        ReadAttackButton();
        UpdateCombo();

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
            }
        }

        currentOffset = Mathf.Lerp(currentOffset, restOffset, 1f - Mathf.Exp(-returnSharpness * Time.deltaTime));
        transform.rotation = Quaternion.Euler(0f, 0f, angle + currentOffset);
    }

    // ===== 按下 / 放開攻擊鍵 =====

    private void ReadAttackButton()
    {
        if (mouseDown())
        {
            pressed = true;
            pressedAt = Time.time;
            autoResting = autoReleased = queuedByHold = false;
            PressAttack();
            chargeFromMouse = charging;
        }
        else if (pressed && mouseHeld() && Time.time - pressedAt >= holdDelay)
        {
            HoldAttack();
            if (charging) chargeFromMouse = true;
        }
        if (mouseHeld()) return;

        // 放開了（在暫停中放開，回來時也算）：長按排好的下一刀取消，才不會放開之後又多揮一下
        pressed = false;
        if (queuedByHold) comboQueued = queuedByHold = false;
        if (!charging || !chargeFromMouse) return;
        if (autoReleased && Charge01 < RepeatChargeMin) EndCharge();
        else ReleaseAttack();
    }

    /// <summary>按下攻擊鍵（滑鼠左鍵）</summary>
    public void PressAttack()
    {
        if (skillController != null && skillController.IsGunMode) return;
        if (weaponData == null || UltimateController.IsBusy) return;

        switch (weaponData.AttackType)
        {
            case WeaponAttackType.Swing:
                TryAttack();
                break;

            case WeaponAttackType.ChargeSwing:
                if (!isAttacking && !charging && HasEnough()) BeginCharge();
                break;

            case WeaponAttackType.ChargeShot:
                if (!charging && Time.time >= nextFireTime && HasEnough())
                {
                    BeginCharge();
                    Sfx.Play("bow_draw", 0.6f);
                }
                break;

            case WeaponAttackType.Shot:
                if (Time.time >= nextFireTime && HasEnough())
                {
                    SpendCost();
                    Sfx.Play("crossbow");
                    if (RegisterAttack() == WeaponFinisher.ScatterShot)
                    {
                        // 散射：扇形 5 支
                        FireFan(5, 40f, weaponData.ProjectileDamage * weaponData.FinisherDamageMultiplier,
                                weaponData.ProjectileSpeed, weaponData.ProjectileColor, 1f);
                    }
                    else
                    {
                        FireProjectile(weaponData.ProjectileDamage, weaponData.ProjectileSpeed);
                    }
                    nextFireTime = Time.time + weaponData.FireCooldown / AttackSpeed;
                }
                break;

            case WeaponAttackType.Cast:
                if (Time.time >= nextFireTime && HasEnough())
                {
                    SpendCost();
                    Sfx.Play("cast");
                    Vector2 target = GetCastTarget();
                    if (RegisterAttack() == WeaponFinisher.ChainCircles)
                        CastChainCircles(target);
                    else
                        LastCast = MagicCircle.Spawn(target, weaponData.CastRadius, weaponData.CastDelay,
                                                     weaponData.CastDamage, weaponData.CastColor);
                    nextFireTime = Time.time + weaponData.CastCooldown / AttackSpeed;
                }
                break;
        }
    }

    /// <summary>
    /// 按住攻擊鍵時每一幀呼叫：自動一直攻擊。
    /// 體力用完時會先休息到夠揮 3 下（或 30%）才繼續，不然會變成每次回一點點就揮一下，很慢。
    /// </summary>
    public void HoldAttack()
    {
        if (weaponData == null || UltimateController.IsBusy) return;
        if (skillController != null && skillController.IsGunMode) return;

        if (charging)
        {
            if (chargeTimer < weaponData.ChargeTime + AutoReleaseAfter) return;
            autoReleased = true;
            ReleaseAttack();
            return;
        }
        if (isAttacking)
        {
            // 連擊：時間到了就先排好下一刀
            if (weaponData.AttackType == WeaponAttackType.Swing && !comboQueued)
            {
                TryAttack();
                queuedByHold = comboQueued;
            }
            return;
        }
        if (Time.time < nextFireTime) return;

        if (autoResting)
        {
            if (resources.Stamina < Mathf.Min(resources.MaxStamina, Mathf.Max(resources.StaminaCostOf(weaponData) * 3f, resources.MaxStamina * 0.3f))) return;
            autoResting = false;
        }
        if (resources != null && !resources.CanUse(weaponData))
        {
            autoResting = weaponData.StaminaCost > 0f;
            return;
        }
        PressAttack();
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
            float damage = weaponData.ProjectileDamage * Mathf.Lerp(1f, weaponData.MaxChargeMultiplier, power);
            float speed = weaponData.ProjectileSpeed * Mathf.Lerp(0.6f, 1.2f, power);
            SpendCost();
            Sfx.Play("bow_shoot");
            if (RegisterAttack() == WeaponFinisher.PowerArrow)
                FireProjectile(damage * weaponData.FinisherDamageMultiplier, speed * 1.2f, 0f, 2.2f, true, ReadyGlow);   // 大箭、貫穿
            else
                FireProjectile(damage, speed);
            nextFireTime = Time.time + weaponData.FireCooldown / AttackSpeed;
        }
    }

    /// <summary>按下攻擊鍵：沒在攻擊就揮第一刀（或接下一段連擊），快結束時按就排進下一刀</summary>
    public void TryAttack()
    {
        if (skillController != null && skillController.IsGunMode) return;
        if (UltimateController.IsBusy) return;

        if (!isAttacking)
        {
            if (!HasEnough()) return;
            comboStep = comboStep == 0 ? 1 : comboStep + 1;
            StartAttack(false);
        }
        else if (comboStep < MaxComboStep &&
                 attackTimer >= currentAttackDuration - weaponData.ComboInputWindow)
        {
            comboQueued = true;
        }
    }

    // ===== 魔力、體力 =====

    // 夠不夠再攻擊一次（不夠時會提醒玩家）
    private bool HasEnough()
    {
        return resources == null || resources.CanUse(weaponData);
    }

    private void SpendCost()
    {
        if (resources != null) resources.Spend(weaponData);
    }

    // ===== 蓄力 =====

    private void BeginCharge()
    {
        charging = true;
        chargeTimer = 0f;
        comboResetTimer = 0f;
    }

    private void UpdateCharge()
    {
        chargeTimer += Time.deltaTime * ChargeSpeed;
        if (resources != null) resources.HoldStamina();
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
        FireProjectile(damage, speed, 0f, 1f, false, weaponData.ProjectileColor);
    }

    // count 支箭，平均分布在 spread 度的扇形裡
    private void FireFan(int count, float spread, float damage, float speed, Color color, float size)
    {
        for (int i = 0; i < count; i++)
        {
            float offset = count == 1 ? 0f : Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1));
            FireProjectile(damage, speed, offset, size, false, color);
        }
    }

    // 連環法陣：中間一個大的，周圍接連再炸 4 個
    private void CastChainCircles(Vector2 target)
    {
        float r = weaponData.CastRadius;
        float dmg = weaponData.CastDamage * weaponData.FinisherDamageMultiplier;
        LastCast = MagicCircle.Spawn(target, r * 1.3f, weaponData.CastDelay, dmg, weaponData.CastColor);
        for (int i = 0; i < 4; i++)
        {
            float a = (45f + 90f * i) * Mathf.Deg2Rad;
            Vector2 pos = target + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r * 1.7f);
            MagicCircle.Spawn(pos, r * 0.8f, weaponData.CastDelay + 0.15f * (i + 1), dmg * 0.7f, weaponData.CastColor);
        }
    }

    private void FireProjectile(float damage, float speed, float angleOffset, float size, bool pierce, Color color)
    {
        if (projectilePrefab == null)
        {
            Debug.LogWarning("SwordController：沒有可以射的子彈 Prefab", this);
            return;
        }

        Vector2 dir = Quaternion.Euler(0f, 0f, angle + angleOffset) * Vector2.right;
        float tip = weaponHitBox != null ? weaponHitBox.TipDistance : 1f;
        Vector3 spawn = transform.position + (Vector3)(dir * ClearDistance(dir, tip));

        GameObject shot = Instantiate(projectilePrefab, spawn, Quaternion.identity);
        ProjectileController pc = shot.GetComponent<ProjectileController>();
        if (pc != null) pc.Launch(dir, speed, damage, color, size, pierce);

        LastProjectile = pc;
        ShotsFired++;
    }

    // 箭平常從武器尖端射出。如果敵人貼在身上、或貼著牆，尖端會在它們的「後面」，
    // 箭就會打不到敵人、或穿牆，所以改從碰到的地方射出。
    private float ClearDistance(Vector2 dir, float tip)
    {
        float distance = tip;
        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(transform.position, 0.1f, dir, tip))
        {
            if (hit.collider.isTrigger || hit.distance >= distance) continue;
            if (hit.collider.CompareTag("Wall") || hit.collider.GetComponentInParent<EnemyController>() != null)
                distance = hit.distance;
        }
        return distance;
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

        // 開始揮的那一瞬間放出特殊攻擊（劍氣、震地、飛刀）
        if (!attackFinisherFired && t >= windup)
        {
            attackFinisherFired = true;
            FireMeleeFinisher();
            Sfx.Play(currentAttackDuration <= 0.16f ? "swing_light" : currentAttackDuration >= 0.32f ? "swing_heavy" : "swing");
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
            if (spinning)
            {
                // 轉了一整圈，角度扣回來，劍回到平常放的那一邊
                spinning = false;
                currentOffset += spinBack * 360f;
                restOffset = DefaultRestOffset();
            }

            if (comboStep >= MaxComboStep)
            {
                comboStep = 0;
                comboQueued = false;
                // 整套連擊打完，過一下子劍回到原本那一邊
                comboResetTimer = weaponData.ComboResetDuration;
            }
            else if (comboQueued && HasEnough())
            {
                comboStep++;

                comboQueued = false;

                StartAttack(false);
            }
            else
            {
                comboQueued = false;
                comboResetTimer = weaponData.ComboResetDuration;
            }
        }
    }

    // 揮砍類武器的特殊攻擊
    private void FireMeleeFinisher()
    {
        Vector2 aim = Quaternion.Euler(0f, 0f, startAngle) * Vector2.right;
        float damage = CurrentDamage * weaponData.FinisherDamageMultiplier;
        switch (attackFinisher)
        {
            case WeaponFinisher.SwordWave:
                LastWave = SlashWave.Spawn((Vector2)transform.position + aim * 1f, aim, damage, WaveColor);
                break;
            case WeaponFinisher.GroundSlam:
                LastCast = MagicCircle.Shockwave(transform.position, 3f, damage, SlamColor);
                break;
            case WeaponFinisher.KnifeFan:
                float aimed = angle;
                angle = startAngle;   // 朝這一刀的方向丟
                FireFan(5, 60f, damage, 16f, KnifeColor, 0.8f);
                angle = aimed;
                break;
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

        SpendCost();
        isAttacking = true;
        attackTimer = 0f;
        startAngle = angle;   // 這一刀的方向在開始時就決定

        comboResetTimer = 0f;

        if (weaponHitBox != null) weaponHitBox.ResetHitEnemies();

        currentAttack = weaponData.ComboAttacks[comboStep - 1];
        currentAttackDuration = Mathf.Max(0.01f, currentAttack.duration / AttackSpeed);
        CurrentDamage = currentAttack.damage * chargeDamageMultiplier;
        chargeDamageMultiplier = 1f;
        attackFinisher = RegisterAttack();
        attackFinisherFired = false;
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

        spinning = attackFinisher == WeaponFinisher.SpinSlash;
        if (spinning)
        {
            // 迴旋斬：從現在的位置轉一整圈，傷害也比較高
            CurrentDamage *= weaponData.FinisherDamageMultiplier;
            currentAttackDuration *= 1.3f;
            spinBack = back;
            swingEnd = windupTarget - back * 360f;
            recoveryEnd = swingEnd;
        }
        Phase = charged ? SwingPhase.Swing : SwingPhase.Windup;
    }

    /// <summary>滑鼠在世界裡的位置</summary>
    public Vector2 MouseWorld => mouseWorld;

    /// <summary>馬上停止攻擊、取消蓄力（放大招時用），不會重新算 combo</summary>
    public void CancelAttack()
    {
        if (charging) EndCharge();
        isAttacking = false;
        spinning = false;
        comboQueued = false;
        comboStep = 0;
        Phase = SwingPhase.Idle;
        restOffset = DefaultRestOffset();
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
        comboCount = 0;          // 換武器 combo 重新算
        spinning = false;
        restOffset = DefaultRestOffset();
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

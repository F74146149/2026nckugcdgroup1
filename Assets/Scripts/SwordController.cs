using UnityEngine;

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

    public enum SwingPhase { Idle, Windup, Swing, Recovery }

    /// <summary>現在是哪一段動作</summary>
    public SwingPhase Phase { get; private set; } = SwingPhase.Idle;

    /// <summary>只有「揮砍」那一段劍才打得到敵人</summary>
    public bool IsHitboxActive => isAttacking && Phase == SwingPhase.Swing;

    /// <summary>劍現在偏離瞄準方向幾度（正 = 逆時針那一邊）</summary>
    public float CurrentOffset => currentOffset;

    private float currentOffset;      // 劍現在偏離瞄準方向幾度
    private float restOffset;         // 沒在攻擊時，劍要停在偏幾度的地方
    private float attackFromOffset;   // 這一刀開始時劍在哪
    private float windupTarget;       // 前搖拉到哪
    private float swingEnd;           // 揮到哪
    private float recoveryEnd;        // 收招停在哪

    void Start()
    {
        mainCamera = Camera.main;
        skillController = GetComponentInParent<SkillController>();
        weaponHitBox = GetComponentInChildren<WeaponHitBox>();

        restOffset = DefaultRestOffset();
        currentOffset = restOffset;
    }

    void Update()
    {
        if (mainCamera != null)
        {
            Vector3 mousePosition = Input.mousePosition;
            mousePosition.z = -mainCamera.transform.position.z;
            Vector3 worldMousePosition = mainCamera.ScreenToWorldPoint(mousePosition);

            Vector2 direction = (Vector2)(worldMousePosition - transform.position);
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            if (angle < 0)
            {
                angle += 360f;
            }
        }

        if (Input.GetMouseButtonDown(0))
        {
            TryAttack();
        }

        if (isAttacking)
        {
            AttackRotation();
            return;
        }

        // ===== 沒在攻擊：劍放在瞄準方向的旁邊 =====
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

    /// <summary>按下攻擊鍵：沒在攻擊就揮第一刀（或接下一段連擊），快結束時按就排進下一刀</summary>
    public void TryAttack()
    {
        if (skillController != null && skillController.IsGunMode) return;

        if (!isAttacking)
        {
            comboStep = comboStep == 0 ? 1 : comboStep + 1;
            StartAttack();
        }
        else if (comboStep < MaxComboStep &&
                 attackTimer >= currentAttackDuration - weaponData.ComboInputWindow)
        {
            comboQueued = true;

            Debug.Log("Next Attack Queued!");
        }
    }

    void AttackRotation()
    {
        float prevT = Mathf.Clamp01(attackTimer / currentAttackDuration);
        attackTimer += Time.deltaTime;

        float t = Mathf.Clamp01(attackTimer / currentAttackDuration);
        float swingRatio = Mathf.Max(0.05f, 1f - windupRatio - recoveryRatio);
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

                StartAttack();
            }
            else
            {
                comboResetTimer = weaponData.ComboResetDuration;
            }
        }
    }

    void StartAttack()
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
        CurrentDamage = currentAttack.damage;

        // 算好這一刀三段動作的角度（AttackData 的角度太小時，至少從一邊的 restAngle 甩到另一邊）
        float s = currentAttack.startAngle;
        float e = currentAttack.endAngle;
        float back = s >= e ? 1f : -1f;                               // 這一刀從哪一邊開始
        float fromSide = back * Mathf.Max(Mathf.Abs(s), restAngle);   // 起始那一邊
        float toSide = -back * Mathf.Max(Mathf.Abs(e), restAngle);    // 甩到的那一邊

        attackFromOffset = currentOffset;
        windupTarget = fromSide + back * windupPullBack;   // 前搖：再往後拉一點
        swingEnd = toSide - back * followThrough;          // 揮砍：甩過頭一點
        recoveryEnd = toSide;                              // 後搖：收回到另一邊的旁邊
        Phase = SwingPhase.Windup;
    }

    public void SetWeaponData(WeaponData newWeaponData)
    {
        if (newWeaponData == null)
        {
            Debug.LogError("傳入的 WeaponData 為空！");
            return;
        }

        weaponData = newWeaponData;

        isAttacking = false;
        Phase = SwingPhase.Idle;
        attackTimer = 0f;
        comboStep = 0;
        comboResetTimer = 0f;
        comboQueued = false;
        restOffset = DefaultRestOffset();

        Debug.Log("目前裝備武器：" + weaponData.WeaponName);
    }

    // 平常劍放的那一邊：第一刀從哪一邊開始揮，就放在哪一邊
    private float DefaultRestOffset()
    {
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

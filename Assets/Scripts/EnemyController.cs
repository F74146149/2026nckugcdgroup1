using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyController : MonoBehaviour
{
    [Header("追蹤")]
    [SerializeField] private Transform player;
    public float EnemySpeed = 2f;
    public float detectionRange = 5f;

    [Header("遊走")]
    public float wanderRadius = 2f;
    public float wanderSpeed = 1f;
    public float waitTime = 2f;

    [Header("近戰")]
    public int goldDrop = 5;
    public int contactDamage = 1;
    public float attackRange = 1f;
    public float windupTime = 0.4f;
    public float attackCooldown = 1f;
    [SerializeField] private LayerMask wallLayers;

    [Header("提示")]
    public GameObject alert;
    public float alertDuration = 0.5f;

    [Header("生命與擊退")]
    public float currentHealth = 3f;
    public float knockback = 5f;
    [SerializeField] private float knockbackDuration = 0.5f;
    [SerializeField] private EnemyProjectile projectilePrefab;
    [SerializeField] private float projectileSpeed = 7f;
    [SerializeField] private bool useContactAttack;

    // 有自己攻擊方式的 Boss（組員 E 的 BossBase）會打開：移動和攻擊交給它，這裡只管血量、受傷、死亡
    [System.NonSerialized] public bool externalControl;

    [Header("站不穩（被近戰打中）")]
    [Tooltip("被連續打中時，最多連續站不穩幾秒（不會被一直打到不能動）")]
    [SerializeField] private float maxStagger = 0.75f;
    [Tooltip("站不穩太久之後，幾秒內打不斷、推不動")]
    [SerializeField] private float staggerImmunity = 1.1f;

    private const float ShotHalfSize = 0.25f;   // 子彈一半寬

    private Rigidbody2D rb;
    private SpriteRenderer sprite;
    private EnemyCountManager gameManager;
    private Vector2 spawnPosition;
    private Vector2 wanderTarget;
    private Vector2 lastMoveDirection;
    private Vector2 knockbackDirection;
    private float waitTimer;
    private float knockbackUntil;
    private float staggerUntil;   // 被近戰打中後站不穩，到這個時間前不會動、不會攻擊
    private float pushSpeed;
    private float nextAttackTime;
    private float alertUntil;
    private bool wasDetected;
    private bool isDead;
    private Coroutine attackRoutine;
    private Color originalColor;
    private float halfSize = 0.4f;   // 身體一半寬，繞路時用來判斷過不過得去
    private EnemyBehaviour brain;    // 有的話，發現玩家之後怎麼移動、怎麼攻擊都交給它（組員 E）
    private bool provoked;           // 被打過了：玩家再遠也會追
    private float staggerSince;      // 這一串站不穩是從什麼時候開始的
    private float immuneUntil;
    private Color tint;
    private float maxHealth;
    private bool ignoringPlayer;

    // ===== 給 EnemyBehaviour 用的（組員 E）=====

    public Transform Player => player;
    public Vector2 Position => rb.position;
    public float HalfSize => halfSize;
    /// <summary>滿血是多少（已經套用難度）</summary>
    public float MaxHealth => Mathf.Max(maxHealth, currentHealth);
    /// <summary>上一次受傷是不是被盾牌擋住了</summary>
    public bool LastHitBlocked { get; private set; }

    public float ShotSpeed => Mathf.Max(1f, projectileSpeed);

    /// <summary>跟玩家之間有沒有石頭擋住（size = 要通過的東西一半寬）</summary>
    public bool CanReach(float size)
    {
        return EnemyPath.IsClear(rb.position, player.position, size);
    }

    /// <summary>直直衝過去碰得到玩家嗎（身體不會撞到石頭的角）</summary>
    public bool CanTouchPlayer()
    {
        return EnemyPath.CanTouch(rb.position, player.position, halfSize);
    }

    /// <summary>朝某個地方走，被石頭擋住就繞過去。speed = 每秒幾格</summary>
    public void WalkTo(Vector2 target, float speed)
    {
        MoveTowards(EnemyPath.Next(rb.position, target, halfSize), speed * Time.fixedDeltaTime);
    }

    /// <summary>直直往某個方向走一步，前面是牆壁或石頭就不走，回傳 false</summary>
    public bool Step(Vector2 direction, float speed)
    {
        if (direction.sqrMagnitude < 0.0001f) return true;
        direction.Normalize();
        float step = speed * Time.fixedDeltaTime;
        if (!EnemyPath.IsClear(rb.position, rb.position + direction * (step + 0.1f), halfSize)) return false;
        MoveTowards(rb.position + direction, step);
        return true;
    }

    /// <summary>移動到剛好這個位置（跳躍、衝刺）。teleport = 直接出現在那裡</summary>
    public void MoveExactly(Vector2 position, bool teleport = false)
    {
        if (teleport)
        {
            rb.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
        }
        else rb.MovePosition(position);
    }

    /// <summary>可以穿過玩家的身體（衝刺斬過去時）</summary>
    public void IgnorePlayerBody(bool ignore)
    {
        if (ignore == ignoringPlayer || player == null) return;
        ignoringPlayer = ignore;
        foreach (Collider2D mine in GetComponents<Collider2D>())
            foreach (Collider2D other in player.GetComponents<Collider2D>())
                Physics2D.IgnoreCollision(mine, other, ignore);
    }

    /// <summary>身體染色（要攻擊時變紅…）</summary>
    public void SetTint(Color color)
    {
        tint = color;
        if (sprite != null) sprite.color = color;
    }

    public void ResetTint()
    {
        SetTint(originalColor);
    }

    /// <summary>往某個方向射一發子彈</summary>
    public void Shoot(Vector2 direction)
    {
        if (projectilePrefab == null) return;
        EnemyProjectile shot = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
        shot.Launch(direction, projectileSpeed, contactDamage);
        Sfx.Play("enemy_shoot", 0.6f);
    }

    /// <summary>補血（祭司）</summary>
    public void Heal(float amount)
    {
        if (isDead || currentHealth >= MaxHealth) return;
        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
        FloatingText.Spawn(transform.position + Vector3.up * 0.7f, "+" + Mathf.RoundToInt(amount), new Color(0.45f, 1f, 0.5f));
        UltFx.Sparks(transform.position, new Color(0.4f, 1f, 0.5f), 6, 2.5f, 0.25f);
    }

    /// <summary>自爆：直接消失，不給金幣、不掉武器</summary>
    public void SelfDestruct()
    {
        if (isDead) return;
        isDead = true;
        if (gameManager != null) gameManager.EnemyDefeated();
        if (brain != null) brain.OnDied();
        DeathBurst.Spawn(transform.position, new Color(1f, 0.5f, 0.3f), 10, 1f);
        Destroy(gameObject);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        brain = GetComponent<EnemyBehaviour>();
        if (sprite != null)
            originalColor = tint = sprite.color;

        if (alert != null)
            alert.SetActive(false);
    }

    private void Start()
    {
        if (player == null)
        {
            GameObject target = GameObject.FindGameObjectWithTag("Player");
            if (target != null)
                player = target.transform;
        }

        maxHealth = currentHealth;
        halfSize = EnemyPath.HalfSize(this);
        gameManager = FindFirstObjectByType<EnemyCountManager>();
        spawnPosition = rb.position;
        ChooseWanderTarget();
    }

    private void FixedUpdate()
    {
        if (isDead)
            return;

        if (alert != null && alert.activeSelf && Time.time >= alertUntil)
            alert.SetActive(false);

        if (externalControl)
            return;

        // 受傷變白結束時會把顏色改回「變白之前」的顏色，這裡再確定一次
        if (brain != null && sprite != null && sprite.color != tint)
            sprite.color = tint;

        if (Time.time < knockbackUntil)
        {
            rb.linearVelocity = knockbackDirection * pushSpeed;
            return;
        }

        rb.linearVelocity = Vector2.zero;

        if (Time.time < staggerUntil)
            return;

        bool hasPlayer = player != null && player.gameObject.activeInHierarchy;
        float distance = hasPlayer
            ? Vector2.Distance(rb.position, player.position)
            : float.PositiveInfinity;
        // 發現之後要離很遠才會跟丟；被打過的話再遠都會追
        bool detected = hasPlayer && (provoked || distance <= detectionRange * (wasDetected ? 1.6f : 1f));

        if (detected && !wasDetected && alert != null)
        {
            alertUntil = Time.time + alertDuration;
            alert.SetActive(true);
        }
        wasDetected = detected;

        if (attackRoutine != null)
            return;

        if (brain != null && hasPlayer && (detected || brain.Busy))
        {
            brain.Tick(distance);
            return;
        }

        if (!detected)
        {
            Wander();
            return;
        }

        if (useContactAttack)
        {
            Chase(EnemySpeed * Time.fixedDeltaTime);
            return;
        }

        // 遠程敵人跟玩家中間有石頭時射不到，要繞到看得到玩家的地方才停下來射
        bool canHit = projectilePrefab == null ||
            EnemyPath.IsClear(rb.position, player.position, ShotHalfSize);

        if (distance <= attackRange + 0.01f && canHit)
        {
            if (Time.time >= nextAttackTime)
                attackRoutine = StartCoroutine(MeleeAttack());
            return;
        }

        float step = EnemySpeed * Time.fixedDeltaTime;
        if (canHit)
            step = Mathf.Min(step, distance - attackRange);
        Chase(step);
    }

    // 朝玩家走，被石頭擋住就繞過去（組員 E 的 EnemyPath）
    private void Chase(float step)
    {
        MoveTowards(EnemyPath.Next(rb.position, player.position, halfSize), step);
    }

    private void Wander()
    {
        if (waitTimer > 0f)
        {
            waitTimer -= Time.fixedDeltaTime;
            return;
        }

        if (Vector2.Distance(rb.position, wanderTarget) <= 0.01f)
        {
            waitTimer = waitTime;
            ChooseWanderTarget();
            return;
        }

        MoveTowards(wanderTarget, wanderSpeed * Time.fixedDeltaTime);
    }

    private void ChooseWanderTarget()
    {
        // 挑一個直直走得到的地方，才不會一直頂著石頭
        for (int i = 0; i < 8; i++)
        {
            wanderTarget = spawnPosition + Random.insideUnitCircle * wanderRadius;
            if (EnemyPath.IsClear(rb.position, wanderTarget, halfSize))
                return;
        }

        // 追玩家追到別的地方、回不去了：改在現在的位置附近走
        spawnPosition = rb.position;
        wanderTarget = rb.position;
    }

    private void MoveTowards(Vector2 target, float step)
    {
        Vector2 nextPosition = Vector2.MoveTowards(rb.position, target, step * SlowZone.MultiplierFor(rb));
        Vector2 movement = nextPosition - rb.position;
        if (movement.sqrMagnitude > 0f)
            lastMoveDirection = movement.normalized;

        rb.MovePosition(nextPosition);
    }

    private IEnumerator MeleeAttack()
    {
        if (sprite != null)
            sprite.color = Color.red;

        yield return new WaitForSeconds(windupTime);

        if (player != null && player.gameObject.activeInHierarchy &&
            Vector2.Distance(rb.position, player.position) <= attackRange + 0.01f &&
            Physics2D.Linecast(rb.position, player.position, wallLayers).collider == null &&
            player.TryGetComponent<PlayerController>(out var controller))
        {
            if (projectilePrefab != null)
            {
                Vector2 direction = (Vector2)player.position - rb.position;
                EnemyProjectile shot = Instantiate(
                    projectilePrefab, transform.position, Quaternion.identity
                );
                shot.Launch(direction, projectileSpeed, contactDamage);
                Sfx.Play("enemy_shoot", 0.6f);
            }
            else
            {
                controller.TakeDamage_P(contactDamage);
            }
        }

        if (sprite != null)
            sprite.color = originalColor;
        nextAttackTime = Time.time + attackCooldown;
        attackRoutine = null;
    }

    public void Knockback()
    {
        if (isDead || externalControl)   // 有自己攻擊方式的 Boss 不會被打退、打斷
            return;
        if (CannotBePushed)
            return;

        if (brain != null) brain.Interrupt();

        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
            nextAttackTime = Time.time + attackCooldown;
            if (sprite != null)
                sprite.color = originalColor;
        }

        knockbackDirection = player != null
            ? (rb.position - (Vector2)player.position).normalized
            : -lastMoveDirection;
        pushSpeed = knockback;
        knockbackUntil = Time.time + knockbackDuration;
        Stagger(knockbackUntil);
    }

    // 正在衝刺、用盾牌擋住、剛被連續打暈過：推不動
    private bool CannotBePushed => Time.time < immuneUntil || (brain != null && (brain.Unstoppable || brain.BlocksKnockback()));

    // 站不穩到 until；一直連續被打時最多 maxStagger 秒，之後有一小段時間打不斷
    private void Stagger(float until)
    {
        if (Time.time > staggerUntil + 0.25f) staggerSince = Time.time;
        staggerUntil = until;
        if (brain == null || until < staggerSince + maxStagger) return;
        staggerUntil = Mathf.Max(staggerSince + maxStagger, knockbackUntil);
        immuneUntil = staggerUntil + staggerImmunity;
    }

    /// <summary>原地定住幾秒（大招打中、盾牌被打破）</summary>
    public void Hold(float seconds)
    {
        if (isDead || externalControl || (brain != null && brain.Unstoppable) || GetComponent<BossHealthBar>() != null)
            return;
        if (brain != null) brain.Interrupt();
        staggerUntil = Mathf.Max(staggerUntil, Time.time + seconds);
    }

    /// <summary>正在被打退或站不穩：不會動、不會攻擊，碰到玩家也不會扣血</summary>
    public bool IsStaggered => Time.time < staggerUntil;

    /// <summary>
    /// 近戰武器打中（組員 E）：只推開一點點（連擊的下一刀才打得到），但是會站不穩 staggerTime 秒。
    /// Boss 不會站不穩，跟原本一樣只會被打退。
    /// </summary>
    public void Knockback(float distance, float staggerTime)
    {
        bool cannot = CannotBePushed;   // 先記下來：Knockback() 可能會改變狀態
        float before = staggerUntil;
        Knockback();
        if (cannot || isDead || externalControl || GetComponent<BossHealthBar>() != null)
            return;
        staggerUntil = before;          // 用自己的時間重新算
        immuneUntil = 0f;

        const float pushTime = 0.12f;
        pushSpeed = distance / pushTime;
        knockbackUntil = Time.time + pushTime;
        Stagger(Time.time + Mathf.Max(pushTime, staggerTime));
    }

    /// <param name="ignoreShield">不會被盾牌擋住（大招、爆炸）</param>
    public void TakeDamage_E(float damage, bool ignoreShield = false)
    {
        if (isDead)
            return;

        provoked = true;
        LastHitBlocked = false;
        if (brain != null && !ignoreShield)
        {
            float real = brain.FilterDamage(damage);
            LastHitBlocked = real < damage;
            damage = real;
        }

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (currentHealth > 0f)
            return;

        isDead = true;
        HitEffects.EnemyDied(gameObject);   // 碎片、音效
        if (brain != null)
            brain.OnDied();
        if (gameManager != null)
            gameManager.EnemyDefeated();

        if (CurrencyManager.Instance != null)
            CurrencyManager.Instance.AddGold(goldDrop);

        // 有機率掉武器（組員 E 的 WeaponDropper）
        if (WeaponDropper.Instance != null)
            WeaponDropper.Instance.OnEnemyKilled(this);

        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}
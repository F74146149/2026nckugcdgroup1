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

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        if (sprite != null)
            originalColor = sprite.color;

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
        bool detected = distance <= detectionRange;

        if (detected && !wasDetected && alert != null)
        {
            alertUntil = Time.time + alertDuration;
            alert.SetActive(true);
        }
        wasDetected = detected;

        if (attackRoutine != null)
            return;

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
        staggerUntil = Mathf.Max(staggerUntil, knockbackUntil);
    }

    /// <summary>正在被打退或站不穩：不會動、不會攻擊，碰到玩家也不會扣血</summary>
    public bool IsStaggered => Time.time < staggerUntil;

    /// <summary>
    /// 近戰武器打中（組員 E）：只推開一點點（連擊的下一刀才打得到），但是會站不穩 staggerTime 秒。
    /// Boss 不會站不穩，跟原本一樣只會被打退。
    /// </summary>
    public void Knockback(float distance, float staggerTime)
    {
        Knockback();
        if (isDead || externalControl || GetComponent<BossHealthBar>() != null)
            return;

        const float pushTime = 0.12f;
        pushSpeed = distance / pushTime;
        knockbackUntil = Time.time + pushTime;
        staggerUntil = Time.time + Mathf.Max(pushTime, staggerTime);
    }

    public void TakeDamage_E(float damage)
    {
        if (isDead)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - damage);
        if (currentHealth > 0f)
            return;

        isDead = true;
        HitEffects.EnemyDied(gameObject);   // 碎片、音效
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
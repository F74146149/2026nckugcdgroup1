using System.Collections;
using UnityEngine;

/// <summary>
/// 有自己攻擊方式的 Boss 的共用部分（組員 E）。血量、受傷、掉金幣還是用組員 C 的 EnemyController，
/// 這裡只接管「怎麼移動、怎麼攻擊」（EnemyController 的 External Control 會打開）。
///
/// 做新的 Boss：
///   1. 新增一個 class 繼承 BossBase，在 Act() 裡寫「一輪攻擊」，做完會自動再來一輪
///   2. 複製 Assets/GameObject/Bosses 裡的 Prefab，把程式換成新的
///   3. 拖進 GameManager 的 Extra Bosses
/// </summary>
[RequireComponent(typeof(EnemyController))]
public abstract class BossBase : MonoBehaviour
{
    [Header("名字（目前字型只支援英文）")]
    [SerializeField] private string displayName = "BOSS";
    [SerializeField] private string subtitle = "";

    [Header("基本")]
    [SerializeField] protected float moveSpeed = 2.2f;
    [Tooltip("出現後幾秒才開始攻擊，讓玩家有時間準備")]
    [Min(0f)] [SerializeField] private float introTime = 1.4f;
    [Tooltip("會射子彈的 Boss 要填")]
    [SerializeField] protected EnemyProjectile projectilePrefab;

    public string DisplayName => displayName;
    public string Subtitle => subtitle;

    protected EnemyController enemy;
    protected Rigidbody2D rb;
    protected SpriteRenderer sprite;
    protected Transform player;
    protected Color baseColor = Color.white;
    private float maxHealth;

    /// <summary>想往哪裡走、多快（每個物理步套用；水裡會變慢）</summary>
    protected Vector2 velocity;

    /// <summary>血量剩一半以下：攻擊變兇</summary>
    public bool Enraged => enemy != null && enemy.currentHealth <= maxHealth * 0.5f;

    /// <summary>每次攻擊扣幾格血（難度提高時會變多）</summary>
    protected int Damage => enemy.contactDamage;

    protected Vector2 ToPlayer => player != null ? (Vector2)player.position - rb.position : Vector2.right;

    /// <summary>走向玩家的方向：中間有石頭就繞過去</summary>
    protected Vector2 PathToPlayer
    {
        get
        {
            if (player == null) return Vector2.right;
            Vector2 to = EnemyPath.Next(rb.position, player.position, EnemyPath.HalfSize(this)) - rb.position;
            return to.sqrMagnitude > 0.0001f ? to.normalized : ToPlayer.normalized;
        }
    }

    /// <summary>中間沒有石頭，打得到玩家</summary>
    protected bool CanSeePlayer => player == null || EnemyPath.IsClear(rb.position, player.position, 0.25f);

    /// <summary>做了幾輪攻擊（測試用）</summary>
    public int RoundsDone { get; private set; }

    protected virtual void Awake()
    {
        enemy = GetComponent<EnemyController>();
        enemy.externalControl = true;
        rb = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        if (sprite != null) baseColor = sprite.color;
    }

    protected virtual void Start()
    {
        maxHealth = enemy.currentHealth;   // GameManager 已經套用難度了
        GameObject found = GameObject.FindWithTag("Player");
        if (found != null) player = found.transform;
        StartCoroutine(Fight());
    }

    private IEnumerator Fight()
    {
        yield return new WaitForSeconds(introTime);
        while (true)
        {
            yield return Act();
            RoundsDone++;
            yield return null;
        }
    }

    /// <summary>一輪攻擊</summary>
    protected abstract IEnumerator Act();

    protected virtual void FixedUpdate()
    {
        rb.linearVelocity = velocity * SlowZone.MultiplierFor(rb);
    }

    // ===== 給子類別用的小工具 =====

    /// <summary>朝玩家走幾秒，靠近到 stopDistance 就停</summary>
    protected IEnumerator Chase(float seconds, float stopDistance)
    {
        float t = 0f;
        while (t < seconds)
        {
            Vector2 to = ToPlayer;
            velocity = to.magnitude > stopDistance || !CanSeePlayer ? PathToPlayer * moveSpeed : Vector2.zero;
            t += Time.deltaTime;
            yield return null;
        }
        velocity = Vector2.zero;
    }

    /// <summary>跟玩家保持 keepDistance，同時繞著走幾秒</summary>
    protected IEnumerator Strafe(float seconds, float keepDistance)
    {
        float side = Random.value < 0.5f ? 1f : -1f;
        float t = 0f;
        while (t < seconds)
        {
            velocity = StrafeVelocity(keepDistance, side);
            t += Time.deltaTime;
            yield return null;
        }
        velocity = Vector2.zero;
    }

    protected Vector2 StrafeVelocity(float keepDistance, float side)
    {
        if (!CanSeePlayer) return PathToPlayer * moveSpeed;   // 躲在石頭後面：先繞出來

        Vector2 to = ToPlayer;
        Vector2 dir = to.sqrMagnitude > 0.01f ? to.normalized : Vector2.right;
        float gap = Mathf.Clamp(to.magnitude - keepDistance, -1f, 1f);          // 太遠就靠近，太近就後退
        Vector2 around = new Vector2(-dir.y, dir.x) * side;
        return (dir * gap + around * 0.8f).normalized * moveSpeed;
    }

    /// <summary>射一顆子彈</summary>
    protected void Shoot(Vector2 direction, float speed, float size = 1f)
    {
        if (projectilePrefab == null) return;
        Vector2 dir = direction.normalized;
        EnemyProjectile shot = Instantiate(projectilePrefab, rb.position + dir * 0.6f, Quaternion.identity);
        shot.transform.localScale *= size;
        shot.Launch(dir, speed, Damage);
    }

    /// <summary>一圈子彈</summary>
    protected void ShootRing(int count, float speed, float startAngle = 0f)
    {
        for (int i = 0; i < count; i++) Shoot(Direction(startAngle + 360f * i / count), speed);
        Sfx.Play("enemy_shoot");
    }

    /// <summary>扇形子彈，中間那顆瞄準 direction</summary>
    protected void ShootFan(Vector2 direction, int count, float spread, float speed)
    {
        float middle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float offset = count == 1 ? 0f : Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1));
            Shoot(Direction(middle + offset), speed);
        }
        Sfx.Play("enemy_shoot");
    }

    protected static Vector2 Direction(float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    protected void Tint(Color color)
    {
        // 正在閃白（剛被打中）時不要動顏色
        HitFlash flash = GetComponent<HitFlash>();
        if (sprite != null && (flash == null || !flash.IsFlashing)) sprite.color = color;
    }
}

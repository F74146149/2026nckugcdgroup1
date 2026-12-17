using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 有自己攻擊方式的 Boss 的共用部分（組員 E）。血量、受傷、掉金幣還是用組員 C 的 EnemyController，
/// 這裡只接管「怎麼移動、怎麼攻擊」（EnemyController 的 External Control 會打開）。
///
/// 三個階段（血量 66%、33% 時換階段）：換階段會大吼、放一圈震波，之後走得更快、休息更短、招式更多。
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

    /// <summary>第幾階段：1（血多）、2（剩 66%）、3（剩 33%）</summary>
    public int Phase
    {
        get
        {
            if (enemy == null || maxHealth <= 0f) return 1;
            float left = enemy.currentHealth / maxHealth;
            return left > 0.66f ? 1 : left > 0.33f ? 2 : 3;
        }
    }

    /// <summary>剩幾成血（0～1，Boss 血條用）</summary>
    public float Health01 => enemy != null && maxHealth > 0f ? Mathf.Clamp01(enemy.currentHealth / maxHealth) : 0f;

    /// <summary>兩招之間休息幾倍久：階段越後面休息越短</summary>
    protected float Rest => Phase == 1 ? 1f : Phase == 2 ? 0.75f : 0.5f;

    /// <summary>上一招的名字、用過哪些招（測試用）</summary>
    public string LastAttack { get; private set; } = "";
    public readonly HashSet<string> AttacksUsed = new HashSet<string>();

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
        int phase = 1;
        while (true)
        {
            yield return Act();
            RoundsDone++;
            if (Phase > phase)
            {
                phase = Phase;
                yield return PhaseUp();
            }
            yield return null;
        }
    }

    // 換階段：大吼、放一圈有兩個缺口的震波
    private IEnumerator PhaseUp()
    {
        velocity = Vector2.zero;
        moveSpeed *= 1.12f;
        Sfx.Play("boss_roar");
        GameFeel.Shake(0.35f, 0.7f);
        FloatingText.Spawn(transform.position + Vector3.up * 1.6f, Phase == 2 ? "ENRAGED" : "FURIOUS", new Color(1f, 0.35f, 0.2f));
        UltFx.Glow("rays", rb.position, 9f, new Color(1f, 0.3f, 0.15f), 1f).Size(3f, 11f).Turn(0f, 60f).Fade(0.1f, 0.6f);
        UltFx.Gather(rb.position, 5f, new Color(1f, 0.4f, 0.2f), 40, 0.7f);
        float toPlayer = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg;
        EnemyShockRing.Spawn(rb.position, 14f, 8f, 0.9f, Damage, toPlayer + Random.Range(-70f, 70f), 60f, 2, new Color(1f, 0.35f, 0.2f));
        yield return new WaitForSeconds(1.3f);
    }

    // ===== 選招：全部用過一輪才會重複，也不會連續兩次同一招 =====

    private readonly List<int> bag = new List<int>();
    private int bagSize;
    private int lastPick = -1;

    /// <summary>下一招是第幾招（0 ～ count-1）。count 變大時（換階段），新的招式會馬上加進來</summary>
    protected int NextAttack(int count)
    {
        for (int i = bagSize; i < count; i++) bag.Add(i);
        bagSize = count;
        if (bag.Count == 0) for (int i = 0; i < count; i++) bag.Add(i);

        int index = Random.Range(0, bag.Count);
        if (bag[index] == lastPick && bag.Count > 1) index = (index + 1) % bag.Count;
        lastPick = bag[index];
        bag.RemoveAt(index);
        return lastPick;
    }

    /// <summary>記下現在用的是哪一招</summary>
    protected void Using(string attack)
    {
        LastAttack = attack;
        AttacksUsed.Add(attack);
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

    /// <summary>追著玩家轉彎的子彈，往四周射出去再轉回來追</summary>
    protected IEnumerator HomingShots(int count, float speed, float turnSpeed, Color color)
    {
        if (projectilePrefab == null) yield break;
        float middle = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 dir = Direction(middle + side * Random.Range(50f, 130f));
            EnemyProjectile shot = Instantiate(projectilePrefab, rb.position + dir * 0.8f, Quaternion.identity);
            shot.transform.localScale *= 1.25f;
            shot.Launch(dir, speed, Damage);
            HomingShot.Attach(shot.gameObject, turnSpeed, 2.2f, color);
            Sfx.Play("enemy_shoot", 0.7f);
            yield return new WaitForSeconds(0.14f);
        }
    }

    /// <summary>一圈有缺口的震波，連續幾次。缺口在玩家附近的方向</summary>
    protected IEnumerator ShockRings(int count, float interval, float speed, float gapWidth, int gaps, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            float toPlayer = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg;
            EnemyShockRing.Spawn(rb.position, 13f, speed, 0.6f, Damage, toPlayer + Random.Range(-65f, 65f), gapWidth, gaps, color);
            yield return new WaitForSeconds(interval);
        }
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

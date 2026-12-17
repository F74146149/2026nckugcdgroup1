using UnityEngine;

/// <summary>
/// 盾牌衛兵（組員 E）：盾牌永遠慢慢轉向玩家，從正面打只有一點點傷害、也推不動。
///   打法：繞到旁邊或後面打，或是一直打盾牌把它打破（破了會暈一下，之後就沒有盾牌了）。
///   大招、爆炸不會被盾牌擋住。
///   攻擊：舉盾 → 往前撞。
/// </summary>
public class EnemyShieldGuard : EnemyBehaviour
{
    [Tooltip("盾牌的圖片（子物件）")]
    [SerializeField] private SpriteRenderer shield;
    [Tooltip("正面幾度以內擋得住（左右加起來）")]
    [SerializeField] private float blockAngle = 150f;
    [Tooltip("盾牌每秒可以轉幾度（越小越容易繞到後面）")]
    [SerializeField] private float turnSpeed = 110f;
    [Tooltip("盾牌血量 = 自己最大血量 x 這個數字")]
    [SerializeField] private float shieldHealthShare = 0.8f;
    [Tooltip("擋住時還是會受到幾成傷害")]
    [Range(0f, 1f)] [SerializeField] private float leakDamage = 0.1f;
    [SerializeField] private float bashRange = 2.6f;
    [SerializeField] private float bashDistance = 3.2f;

    private const float BashTime = 0.22f;

    private enum State { Walk, Windup, Bash, Recover }
    private State state;
    private float until;
    private float facing;          // 盾牌朝幾度
    private float shieldHealth = -1f;
    private bool hit;
    private float shieldFlash;

    public bool ShieldUp => shield != null && shield.gameObject.activeSelf;
    public override bool Busy => state != State.Walk;
    public override bool Unstoppable => state == State.Bash;
    private Vector2 Facing => new Vector2(Mathf.Cos(facing * Mathf.Deg2Rad), Mathf.Sin(facing * Mathf.Deg2Rad));

    /// <summary>盾牌馬上轉向某個方向（測試用）</summary>
    public void FaceNow(Vector2 direction)
    {
        facing = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        PlaceShield();
    }

    private void Start()
    {
        if (enemy.Player != null) FaceNow(ToPlayer);
    }

    private void LateUpdate()
    {
        PlaceShield();
    }

    private void PlaceShield()
    {
        if (!ShieldUp) return;
        Vector2 f = Facing;
        float push = state == State.Windup ? 0.35f : state == State.Bash ? 0.75f : 0.55f;
        // 除以大小：子物件的位置會跟著身體一起縮放
        float scale = Mathf.Max(0.01f, transform.lossyScale.x);
        shield.transform.localPosition = new Vector3(f.x * push, f.y * push * 0.7f - 0.08f, 0f) / scale;
        shield.flipX = f.x < 0f;
        shield.sortingOrder = f.y > 0.45f ? 0 : 2;   // 朝上時盾牌在身體後面
        shieldFlash = Mathf.MoveTowards(shieldFlash, 0f, Time.deltaTime * 6f);
        float worn = shieldHealth < 0f ? 1f : Mathf.Clamp01(shieldHealth / Mathf.Max(1f, enemy.MaxHealth * shieldHealthShare));
        shield.color = Color.Lerp(Color.Lerp(new Color(1f, 0.5f, 0.45f), Color.white, worn), new Color(0.55f, 0.9f, 1f), shieldFlash);
    }

    public override void Tick(float distance)
    {
        Vector2 to = ToPlayer;
        if (state == State.Walk || state == State.Recover)
            facing = Mathf.MoveTowardsAngle(facing, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg, (ShieldUp ? turnSpeed : 400f) * Time.fixedDeltaTime);

        switch (state)
        {
            case State.Walk:
                if (distance <= bashRange && Time.time >= nextAttack && Vector2.Angle(Facing, to) < 35f && enemy.CanTouchPlayer() && TakeTurn()) Begin(State.Windup, Windup);
                else if (distance > 1.5f) enemy.WalkTo(Target, ShieldUp ? Speed : Speed * 1.5f);
                break;

            case State.Windup:
                enemy.SetTint(WindupTint);
                float left = until - Time.time;
                ShowLine(Me, Me + Facing * bashDistance, 0.9f, 1f - left / Mathf.Max(0.01f, Windup));
                if (left > 0f) break;
                HideLine();
                hit = false;
                Sfx.Play("swing_heavy", 0.6f, 0.1f);
                Begin(State.Bash, BashTime);
                break;

            case State.Bash:
                bool moved = enemy.Step(Facing, bashDistance / BashTime);
                if (!hit) hit = HitPlayerWithin(Me + Facing * 0.5f, 0.75f);
                if (moved && !hit && Time.time < until) break;
                enemy.ResetTint();
                Begin(State.Recover, 0.6f);
                break;

            case State.Recover:
                if (Time.time < until) break;
                state = State.Walk;
                AttackAgainIn(enemy.attackCooldown);
                break;
        }
    }

    private void Begin(State next, float seconds)
    {
        state = next;
        until = Time.time + seconds;
    }

    // 玩家在盾牌的正面嗎
    private bool InFront()
    {
        return ShieldUp && enemy.Player != null && Vector2.Angle(Facing, Target - Me) <= blockAngle * 0.5f;
    }

    public override bool BlocksKnockback()
    {
        return InFront();
    }

    public override float FilterDamage(float damage)
    {
        if (!InFront()) return damage;

        if (shieldHealth < 0f) shieldHealth = enemy.MaxHealth * shieldHealthShare;
        shieldHealth -= damage;
        shieldFlash = 1f;
        UltFx.SparksTowards(Me + Facing * 0.7f, Facing, 60f, new Color(0.7f, 0.9f, 1f), 5, 6f, 0.25f, 0.3f);
        if (shieldHealth <= 0f) BreakShield();
        return damage * leakDamage;
    }

    private void BreakShield()
    {
        shield.gameObject.SetActive(false);
        DeathBurst.Spawn(shield.transform.position, new Color(0.9f, 0.7f, 0.3f), 14, 1f);
        FloatingText.Spawn(transform.position + Vector3.up * 1.1f, "Shield broken", new Color(1f, 0.85f, 0.4f));
        Sfx.Play("slam", 0.7f);
        Interrupt();
        enemy.Hold(1.3f);
    }

    public override void Interrupt()
    {
        base.Interrupt();
        if (state != State.Walk) AttackAgainIn(enemy.attackCooldown * 0.5f);
        state = State.Walk;
    }
}

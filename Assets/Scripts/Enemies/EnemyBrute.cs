using UnityEngine;

/// <summary>
/// 巨大木乃伊（組員 E）：血很多、走得慢、打不斷。
///   靠近時：砸地（紅圈）。距離遠一點時：跳過來砸。
///   死掉會裂成幾隻小木乃伊。
/// </summary>
public class EnemyBrute : EnemyBehaviour
{
    [Tooltip("死掉時裂成什麼")]
    [SerializeField] private GameObject smallPrefab;
    [Min(0)] [SerializeField] private int smallCount = 3;
    [Tooltip("小隻的大小")]
    [SerializeField] private float smallScale = 0.55f;
    [Tooltip("小隻的血量 = 自己最大血量 x 這個數字")]
    [SerializeField] private float smallHealthShare = 0.12f;
    [SerializeField] private float slamRange = 2.4f;
    [SerializeField] private float slamRadius = 2.6f;
    [SerializeField] private float leapRange = 7.5f;

    private static readonly Color DustColor = new Color(1f, 0.75f, 0.4f);
    private const float LeapWindup = 0.35f;
    private const float LeapTime = 0.5f;

    private enum State { Walk, Slam, LeapWindup, Leap, Recover }
    private State state;
    private float until;
    private Vector2 landing;
    private Vector2 takeoff;
    private EnemyBlast blast;
    private Vector3 normalScale;

    public override bool Busy => state != State.Walk;
    public override bool Unstoppable => true;

    /// <summary>砸地、跳砸過幾次（測試用）</summary>
    public int Slams { get; private set; }
    public int Leaps { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        normalScale = transform.localScale;
    }

    public override void Tick(float distance)
    {
        switch (state)
        {
            case State.Walk:
                if (Time.time >= nextAttack && distance <= slamRange && TakeTurn())
                {
                    Slams++;
                    blast = EnemyBlast.Spawn(Me, slamRadius, Windup, Damage).Tint(DustColor);
                    Begin(State.Slam, Windup);
                }
                else if (Time.time >= nextAttack && distance <= leapRange && distance > slamRange + 0.8f && enemy.CanTouchPlayer() && TakeTurn())
                {
                    Leaps++;
                    // 跳到玩家前面一點（預判一半）；那邊放不下就跳到玩家現在的位置
                    landing = Predict((LeapWindup + LeapTime) * 0.5f) - ToPlayer * 0.4f;
                    if (!EnemyPath.IsClear(Me, landing, enemy.HalfSize)) landing = Target - ToPlayer * 0.4f;
                    blast = EnemyBlast.Spawn(landing, slamRadius, LeapWindup + LeapTime, Damage).Tint(DustColor);
                    Begin(State.LeapWindup, LeapWindup);
                }
                else if (distance > 1.2f) enemy.WalkTo(Target, Speed);
                break;

            case State.Slam:
                enemy.SetTint(WindupTint);
                // 蹲下 → 砸
                float p = 1f - Mathf.Clamp01((until - Time.time) / Mathf.Max(0.01f, Windup));
                Squash(1f + 0.18f * p, 1f - 0.2f * p);
                if (Time.time >= until) Land();
                break;

            case State.LeapWindup:
                enemy.SetTint(WindupTint);
                Squash(1.15f, 0.8f);
                if (Time.time < until) break;
                takeoff = Me;
                Sfx.Play("dash", 0.7f);
                Begin(State.Leap, LeapTime);
                break;

            case State.Leap:
                float t = 1f - Mathf.Clamp01((until - Time.time) / LeapTime);
                float up = 0.35f * Mathf.Sin(t * Mathf.PI);
                Squash(1f + up, 1f + up);   // 跳起來看起來比較大
                enemy.MoveExactly(Vector2.Lerp(takeoff, landing, t));
                if (Time.time >= until) Land();
                break;

            case State.Recover:
                if (Time.time < until) break;
                state = State.Walk;
                AttackAgainIn(enemy.attackCooldown);
                break;
        }
    }

    private void Land()
    {
        blast = null;   // 讓它自己爆
        enemy.ResetTint();
        transform.localScale = normalScale;
        GameFeel.Shake(0.18f, 0.2f);
        UltFx.Glow("cracks", Me, slamRadius * 2f, DustColor, 0.8f).Turn(Random.Range(0f, 360f)).Fade(0f, 0.6f).Order(37);
        Sfx.Play("slam", 0.7f, 0.1f);
        Begin(State.Recover, 0.8f);
    }

    private void Squash(float x, float y)
    {
        transform.localScale = new Vector3(normalScale.x * x, normalScale.y * y, normalScale.z);
    }

    private void Begin(State next, float seconds)
    {
        state = next;
        until = Time.time + seconds;
    }

    public override void Interrupt()
    {
        base.Interrupt();
        transform.localScale = normalScale;
        state = State.Walk;
    }

    protected override void CancelWarnings()
    {
        base.CancelWarnings();
        if (blast != null && !blast.HasExploded) Destroy(blast.gameObject);
        blast = null;
    }

    public override void OnDied()
    {
        if (smallPrefab == null) return;
        float first = Random.Range(0f, 360f);
        for (int i = 0; i < smallCount; i++)
        {
            float a = (first + i * 360f / smallCount) * Mathf.Deg2Rad;
            Vector2 at = Me + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f;
            if (!EnemyPath.IsClear(Me, at, 0.35f)) at = Me;
            // 放在同一個父物件底下，WaveManager 才會算進這一波
            GameObject small = Instantiate(smallPrefab, at, Quaternion.identity, transform.parent);
            small.transform.localScale = small.transform.localScale * smallScale;
            EnemyController c = small.GetComponent<EnemyController>();
            if (c == null) continue;
            c.currentHealth = Mathf.Max(1f, enemy.MaxHealth * smallHealthShare);
            c.contactDamage = enemy.contactDamage;
            c.EnemySpeed = enemy.EnemySpeed * 2.1f;
            c.goldDrop = Mathf.Max(1, enemy.goldDrop / 10);
            c.detectionRange = 30f;
            EnemyBehaviour brain = small.GetComponent<EnemyBehaviour>();
            if (brain != null) brain.Room = Room;
        }
    }
}

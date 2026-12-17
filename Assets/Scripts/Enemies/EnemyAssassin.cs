using UnityEngine;

/// <summary>
/// 貓刺客（組員 E）：在旁邊遊走 → 化成一陣煙消失 → 出現在玩家附近（紅線提示）→ 高速斬過去。
/// 斬完會停一下，那時候最好反擊。
/// </summary>
public class EnemyAssassin : EnemyBehaviour
{
    [SerializeField] private float stalkDistance = 5.5f;
    [Tooltip("離玩家幾格以內才會開始暗殺")]
    [SerializeField] private float startRange = 9f;
    [Tooltip("出現在離玩家幾格的地方")]
    [SerializeField] private float appearDistance = 3f;
    [Tooltip("斬擊多長（格）")]
    [SerializeField] private float dashLength = 6.5f;
    [SerializeField] private Color smoke = new Color(0.62f, 0.35f, 1f);

    private static readonly Color PuffColor = new Color(0.25f, 0.12f, 0.4f, 0.8f);
    private const float FadeTime = 0.3f;
    private const float DashTime = 0.16f;

    private enum State { Stalk, Vanish, Ambush, Dash, Recover }
    private State state;
    private float until;
    private Vector2 from;
    private Vector2 to;
    private bool hit;

    public override bool Busy => state != State.Stalk;
    public override bool Unstoppable => state == State.Dash;

    /// <summary>斬過幾次（測試用）</summary>
    public int Strikes { get; private set; }

    public override void Tick(float distance)
    {
        switch (state)
        {
            case State.Stalk:
                if (distance <= startRange && Time.time >= nextAttack && TakeTurn())
                {
                    Puff(Me);
                    Sfx.Play("blink", 0.5f, 0.1f);
                    Begin(State.Vanish, FadeTime);
                }
                else CircleAround(stalkDistance, Speed);
                break;

            case State.Vanish:
                enemy.SetTint(new Color(0.7f, 0.5f, 1f, Mathf.Clamp01((until - Time.time) / FadeTime)));
                if (Time.time < until) break;
                Appear();
                Begin(State.Ambush, Windup);
                break;

            case State.Ambush:
                enemy.SetTint(WindupTint);
                if (until - Time.time > 0.2f) Aim();   // 最後 0.2 秒方向固定
                ShowLine(from, to, 0.55f, 1f - (until - Time.time) / Mathf.Max(0.01f, Windup));
                if (Time.time < until) break;
                HideLine();
                hit = false;
                Strikes++;
                enemy.IgnorePlayerBody(true);
                Sfx.Play("ult_slash", 0.45f, 0.15f);
                UltFx.Glow("streak", (from + to) * 0.5f, 1f, smoke, 0.35f)
                    .Stretch(new Vector2(3f, 2f), new Vector2(Vector2.Distance(from, to) * 1.3f, 0.7f)).Face(to - from).Fade(0f, 0.28f).Order(62);
                Begin(State.Dash, DashTime);
                break;

            case State.Dash:
                Vector2 before = Me;
                Vector2 now = Vector2.Lerp(from, to, 1f - Mathf.Clamp01((until - Time.time) / DashTime));
                enemy.MoveExactly(now);
                PlayerController player = EnemyHazard.Player;
                if (!hit && player != null && EnemyHazard.DistanceToLine(player.transform.position, before, now) <= 0.45f + EnemyHazard.PlayerRadius)
                {
                    hit = true;
                    player.TakeDamage_P(Damage);
                }
                if (Time.time < until) break;
                enemy.IgnorePlayerBody(false);
                enemy.ResetTint();
                Begin(State.Recover, 0.8f);
                break;

            case State.Recover:
                if (Time.time < until) break;
                state = State.Stalk;
                AttackAgainIn(enemy.attackCooldown);
                break;
        }
    }

    // 出現在玩家另一邊；那邊是石頭就換個角度
    private void Appear()
    {
        Vector2 player = Target;
        float back = Mathf.Atan2(player.y - Me.y, player.x - Me.x) * Mathf.Rad2Deg;
        Vector2 spot = Me;
        for (int i = 0; i < 12; i++)
        {
            float a = (back + (i % 2 == 0 ? 1f : -1f) * (i * 15f + Random.Range(0f, 12f))) * Mathf.Deg2Rad;
            Vector2 p = player + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * appearDistance;
            if (!EnemyPath.IsFree(p, enemy.HalfSize) || !EnemyPath.IsClear(p, player, 0.3f)) continue;
            spot = p;
            break;
        }
        enemy.MoveExactly(spot, true);
        from = spot;
        Aim();
        Puff(spot);
        UltFx.Sparks(spot, smoke, 8, 4f, 0.3f);
        Sfx.Play("ready", 0.45f);
    }

    // 對準玩家等一下會走到的地方，斬到石頭前面就停
    private void Aim()
    {
        Vector2 d = Predict(0.25f) - from;
        d = d.sqrMagnitude > 0.01f ? d.normalized : Vector2.right;
        float length = 0.5f;
        while (length < dashLength && EnemyPath.IsClear(from, from + d * (length + 0.5f), enemy.HalfSize)) length += 0.5f;
        to = from + d * length;
    }

    private static void Puff(Vector2 at)
    {
        UltFx.Solid("puff", at, 2f, PuffColor, 0.4f).Size(0.6f, 2.4f).Fade(0f, 0.35f).Order(37);
    }

    private void Begin(State next, float seconds)
    {
        state = next;
        until = Time.time + seconds;
    }

    public override void Interrupt()
    {
        base.Interrupt();
        enemy.IgnorePlayerBody(false);
        if (state != State.Stalk) AttackAgainIn(enemy.attackCooldown * 0.6f);
        state = State.Stalk;
    }
}

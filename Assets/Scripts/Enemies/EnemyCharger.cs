using UnityEngine;

/// <summary>
/// 聖甲蟲（組員 E）：左右搖擺地追過來（碰到就受傷），撞到之後會先退開，
/// 距離夠的時候抖一下再高速衝撞。
/// 衝完會暈一下，撞到牆壁或石頭暈更久，這時候最好打。
/// </summary>
public class EnemyCharger : EnemyBehaviour
{
    [SerializeField] private float minRange = 2.2f;
    [SerializeField] private float maxRange = 7f;
    [Tooltip("衝多遠（格）")]
    [SerializeField] private float dashDistance = 8f;
    [Tooltip("衝的時候每秒幾格")]
    [SerializeField] private float dashSpeed = 15f;

    private static readonly Color DizzyTint = new Color(0.62f, 0.62f, 0.72f);

    private enum State { Chase, Windup, Dash, Dizzy, BackOff }
    private State state;
    private float until;
    private Vector2 aim;
    private float phase;

    public override bool Busy => state != State.Chase;
    public override bool Unstoppable => state == State.Dash;

    /// <summary>衝過幾次（測試用）</summary>
    public int Dashes { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        phase = Random.value * 10f;
    }

    public override void Tick(float distance)
    {
        switch (state)
        {
            case State.Chase:
                bool straight = enemy.CanTouchPlayer();
                if (straight && distance >= minRange && distance <= maxRange && Time.time >= nextAttack && TakeTurn())
                {
                    Begin(State.Windup, Windup);
                    break;
                }
                if (distance < 0.65f)
                {
                    Begin(State.BackOff, Random.Range(0.6f, 1f));   // 咬到了，先退開
                    break;
                }
                // 還沒輪到：在旁邊繞，不會整群黏在玩家身上
                if (straight && distance < 5f && Time.time < nextAttack)
                {
                    CircleAround(3.8f, Speed);
                    break;
                }
                // 走 S 形靠近，比較難瞄準
                Vector2 to = ToPlayer;
                Vector2 sway = new Vector2(-to.y, to.x) * Mathf.Sin((Time.time + phase) * 4f) * 0.8f;
                if (distance < 1.2f || !straight || !enemy.Step(to + sway, Speed)) enemy.WalkTo(Target, Speed);
                break;

            case State.Windup:
                enemy.SetTint(WindupTint);
                float left = until - Time.time;
                if (left > 0.14f) aim = (Predict(0.14f + distance / dashSpeed) - Me).normalized;
                enemy.Step(new Vector2(-aim.y, aim.x) * Mathf.Sin(Time.time * 70f), 2.5f);   // 抖
                ShowLine(Me, Me + aim * dashDistance, 0.6f, 1f - left / Mathf.Max(0.01f, Windup));
                if (left > 0f) break;
                HideLine();
                Dashes++;
                Sfx.Play("dash", 0.7f, 0.1f);
                Begin(State.Dash, dashDistance / dashSpeed);
                break;

            case State.Dash:
                if (!enemy.Step(aim, dashSpeed))
                {
                    // 撞到牆
                    UltFx.Sparks(Me + aim * 0.5f, new Color(1f, 0.8f, 0.5f), 8, 5f, 0.3f);
                    Sfx.Play("slam", 0.4f);
                    Begin(State.Dizzy, 1.1f);
                }
                else if (Time.time >= until || distance < 0.5f) Begin(State.Dizzy, 0.45f);   // 要真的撞到身上才停
                break;

            case State.Dizzy:
                enemy.SetTint(DizzyTint);
                if (Time.time < until) break;
                enemy.ResetTint();
                AttackAgainIn(enemy.attackCooldown);
                Begin(distance < 1.5f ? State.BackOff : State.Chase, 0.7f);
                break;

            case State.BackOff:
                Vector2 away = -ToPlayer;
                Vector2 turn = new Vector2(-away.y, away.x) * Mathf.Sin(phase);
                if (!enemy.Step(away + turn, Speed * 1.1f)) enemy.Step(turn, Speed);
                if (Time.time >= until) state = State.Chase;
                break;
        }
    }

    private void Begin(State next, float seconds)
    {
        state = next;
        until = Time.time + seconds;
    }

    public override void Interrupt()
    {
        base.Interrupt();
        if (state != State.Chase) AttackAgainIn(enemy.attackCooldown * 0.5f);
        state = State.Chase;
    }
}

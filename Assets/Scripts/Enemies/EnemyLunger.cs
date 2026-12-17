using UnityEngine;

/// <summary>
/// 近戰木乃伊（組員 E）：
///   靠近 → 往後縮一下（紅線提示方向）→ 撲過來 → 沒撲到、玩家還在旁邊就再補一下揮擊
///   攻擊還沒好的時候會繞著玩家走，不會站著等。
/// </summary>
public class EnemyLunger : EnemyBehaviour
{
    [Tooltip("離玩家幾格以內開始撲")]
    [SerializeField] private float lungeRange = 4.2f;
    [Tooltip("撲多遠（格）")]
    [SerializeField] private float lungeDistance = 4.8f;
    [Tooltip("撲過去花幾秒")]
    [SerializeField] private float lungeTime = 0.28f;
    [Tooltip("補刀揮擊的範圍（格）")]
    [SerializeField] private float slashRadius = 1.7f;
    [SerializeField] private Color slashColor = new Color(1f, 0.78f, 0.4f);

    private enum State { Chase, Windup, Lunge, Slash, Recover }
    private State state;
    private float until;
    private Vector2 aim;
    private bool hit;
    private EnemyCone slash;

    public override bool Busy => state != State.Chase;
    public override bool Unstoppable => state == State.Lunge;

    /// <summary>撲過幾次（測試用）</summary>
    public int Lunges { get; private set; }

    public override void Tick(float distance)
    {
        switch (state)
        {
            case State.Chase:
                if (distance <= lungeRange && Time.time >= nextAttack && enemy.CanTouchPlayer() && TakeTurn()) Begin(State.Windup, Windup);
                else if (distance <= lungeRange && Time.time < nextAttack) CircleAround(2.9f, Speed);
                else enemy.WalkTo(Target, Speed);
                break;

            case State.Windup:
                enemy.SetTint(WindupTint);
                float left = until - Time.time;
                // 朝玩家「等一下會走到的地方」撲；最後一下子方向固定，玩家換方向就閃得掉
                if (left > 0.12f) aim = (Predict(0.12f + distance / lungeDistance * lungeTime) - Me).normalized;
                enemy.Step(-aim, 0.9f);
                ShowLine(Me, Me + aim * lungeDistance, 0.5f, 1f - left / Mathf.Max(0.01f, Windup));
                if (left > 0f) break;
                HideLine();
                hit = false;
                Lunges++;
                Sfx.Play("swing_light", 0.7f, 0.15f);
                Begin(State.Lunge, lungeTime);
                break;

            case State.Lunge:
                bool moved = enemy.Step(aim, lungeDistance / lungeTime);
                if (!hit) hit = HitPlayerWithin(Me + aim * 0.2f, 0.65f);
                if (moved && !hit && Time.time < until) break;
                enemy.ResetTint();
                if (!hit && distance <= slashRadius + 0.9f)
                {
                    slash = EnemyCone.Spawn(Me, ToPlayer, slashRadius, 120f, 0.34f, Damage, slashColor, Random.value < 0.5f);
                    Begin(State.Slash, 0.4f);
                }
                else Begin(State.Recover, 0.35f);
                break;

            case State.Slash:
            case State.Recover:
                if (Time.time < until) break;
                state = State.Chase;
                AttackAgainIn(enemy.attackCooldown);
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

    protected override void CancelWarnings()
    {
        base.CancelWarnings();
        if (slash != null) Destroy(slash.gameObject);
    }
}

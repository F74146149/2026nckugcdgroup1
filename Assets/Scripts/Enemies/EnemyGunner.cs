using UnityEngine;

/// <summary>
/// 胡狼弓箭手（組員 E）：一直繞著玩家走、保持距離，邊走邊射；玩家靠近就後退。
/// 越後面的房間一次射越多發（第 4 間起 2 發、第 8 間起 3 發）。
/// 只有在畫面裡才會射，不會從看不到的地方打玩家。
/// </summary>
public class EnemyGunner : EnemyBehaviour
{
    [Tooltip("喜歡離玩家幾格")]
    [SerializeField] private float keepDistance = 7.5f;
    [Tooltip("一次射好幾發時，每發隔幾秒")]
    [SerializeField] private float burstGap = 0.16f;
    [Tooltip("瞄準時走多快（1 = 一樣快）")]
    [Range(0f, 1f)] [SerializeField] private float aimMoveSpeed = 0.6f;

    private enum State { Move, Aim, Burst }
    private State state;
    private float until;
    private int shotsLeft;

    /// <summary>射了幾發（測試用）</summary>
    public int ShotsFired { get; private set; }

    public override bool Busy => state != State.Move;

    public override void Tick(float distance)
    {
        // 在鏡頭裡面嗎（鏡頭跟著玩家，大約左右 12 格、上下 7 格）
        Vector2 offset = Target - Me;
        bool onScreen = Mathf.Abs(offset.x) <= enemy.attackRange && Mathf.Abs(offset.y) <= 6.4f;
        bool canHit = onScreen && enemy.CanReach(0.25f);

        switch (state)
        {
            case State.Move:
                if (distance > keepDistance + 2.5f || !onScreen) enemy.WalkTo(Target, Speed);
                else CircleAround(keepDistance, distance < 4f ? Speed * 1.3f : Speed);
                if (canHit && Time.time >= nextAttack && TakeTurn(true))
                {
                    state = State.Aim;
                    until = Time.time + Windup;
                }
                break;

            case State.Aim:
                enemy.SetTint(WindupTint);
                CircleAround(keepDistance, Speed * aimMoveSpeed);
                float left = until - Time.time;
                ShowLine(Me, Me + ToPlayer * Mathf.Min(distance, 4f), 0.1f, 1.6f * (1f - left / Mathf.Max(0.01f, Windup)));
                if (left > 0f) break;
                HideLine();
                shotsLeft = Mathf.Min(3, 1 + Room / 4);
                state = State.Burst;
                until = 0f;
                break;

            case State.Burst:
                CircleAround(keepDistance, Speed * aimMoveSpeed);
                if (Time.time < until) break;
                if (canHit)
                {
                    // 有時候直接射，有時候射玩家等一下會走到的地方
                    enemy.Shoot(Predict(distance / enemy.ShotSpeed * Random.Range(0f, 1f)) - Me);
                    ShotsFired++;
                }
                shotsLeft--;
                until = Time.time + burstGap;
                if (shotsLeft > 0) break;
                enemy.ResetTint();
                state = State.Move;
                AttackAgainIn(enemy.attackCooldown);
                break;
        }
    }

    public override void Interrupt()
    {
        base.Interrupt();
        if (state != State.Move) AttackAgainIn(enemy.attackCooldown * 0.6f);
        state = State.Move;
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 朱鷺祭司（組員 E）：躲在後面，
///   附近有受傷的同伴 → 唸咒幫大家補血（綠色法陣，打斷牠就不會補）
///   不然 → 在玩家腳下連續詛咒地面（紅圈，要一直移動）
/// 先打牠！
/// </summary>
public class EnemyShaman : EnemyBehaviour
{
    [SerializeField] private float keepDistance = 7f;
    [Tooltip("幾格以內的同伴會被補血")]
    [SerializeField] private float healRadius = 9f;
    [Tooltip("補最大血量的幾成")]
    [Range(0f, 1f)] [SerializeField] private float healShare = 0.2f;
    [Tooltip("補一次血之後要等幾秒")]
    [SerializeField] private float healCooldown = 6f;
    [SerializeField] private float curseRadius = 1.5f;

    private static readonly Color HealColor = new Color(0.4f, 1f, 0.5f);
    private static readonly Color CurseColor = new Color(0.72f, 0.4f, 1f);
    private const float HealCast = 1.1f;

    private enum State { Move, Heal, Curse }
    private State state;
    private float until;
    private float nextHeal;
    private float nextLook;
    private bool wantsHeal;
    private int cursesLeft;
    private FxSprite circle;

    /// <summary>補過幾次血、放過幾次詛咒（測試用）</summary>
    public int Heals { get; private set; }
    public int Curses { get; private set; }

    public override bool Busy => state != State.Move;

    protected override void Awake()
    {
        base.Awake();
        nextHeal = Time.time + Random.Range(2f, 4f);
    }

    public override void Tick(float distance)
    {
        switch (state)
        {
            case State.Move:
                if (distance > keepDistance + 2.5f) enemy.WalkTo(Target, Speed);
                else CircleAround(keepDistance, distance < 4.5f ? Speed * 1.4f : Speed);
                // 每 0.25 秒看一次附近有沒有人受傷，不用每一幀都找
                if (Time.time >= nextHeal && Time.time >= nextLook)
                {
                    nextLook = Time.time + 0.25f;
                    wantsHeal = SomeoneHurt();
                }
                if (wantsHeal && Time.time >= nextHeal)
                {
                    circle = UltFx.Glow("sigil_outer", Me, healRadius, HealColor, HealCast + 0.3f).Size(1f, healRadius * 2f).Turn(0f, 70f).Fade(0.15f, 0.3f).Order(37);
                    Sfx.Play("cast", 0.5f);
                    wantsHeal = false;
                    Begin(State.Heal, HealCast);
                }
                else if (Time.time >= nextAttack && distance <= 11f && TakeTurn(true))
                {
                    cursesLeft = Mathf.Min(5, 3 + Room / 8);
                    Sfx.Play("cast", 0.5f);
                    Begin(State.Curse, 0.3f);
                }
                break;

            case State.Heal:
                enemy.SetTint(new Color(0.6f, 1f, 0.65f));
                if (Time.time < until) break;
                Heals++;
                foreach (EnemyController ally in Allies()) ally.Heal(ally.MaxHealth * healShare);
                UltFx.Ring(Me, healRadius, HealColor, 0.5f);
                Sfx.Play("pickup", 0.5f);
                nextHeal = Time.time + healCooldown;
                Finish();
                break;

            case State.Curse:
                enemy.SetTint(new Color(0.85f, 0.6f, 1f));
                CircleAround(keepDistance, Speed * 0.5f);
                if (Time.time < until) break;
                Curses++;
                // 輪流：玩家腳下、玩家等一下會走到的地方
                EnemyBlast.Spawn(Curses % 2 == 1 ? Target : Predict(0.6f), curseRadius, 0.85f, Damage).Tint(CurseColor).Pillar();
                cursesLeft--;
                until = Time.time + 0.4f;
                if (cursesLeft <= 0) Finish();
                break;
        }
    }

    private List<EnemyController> Allies()
    {
        List<EnemyController> list = UltHit.EnemiesNear(Me, healRadius);
        list.RemoveAll(e => e.GetComponent<BossHealthBar>() != null);   // Boss 不補，不然打不完
        return list;
    }

    private bool SomeoneHurt()
    {
        foreach (EnemyController ally in Allies())
            if (ally.currentHealth < ally.MaxHealth * 0.85f) return true;
        return false;
    }

    private void Finish()
    {
        enemy.ResetTint();
        circle = null;
        state = State.Move;
        AttackAgainIn(enemy.attackCooldown);
    }

    private void Begin(State next, float seconds)
    {
        state = next;
        until = Time.time + seconds;
    }

    public override void Interrupt()
    {
        base.Interrupt();
        if (state == State.Heal) nextHeal = Time.time + healCooldown * 0.5f;
        if (state != State.Move) AttackAgainIn(enemy.attackCooldown * 0.6f);
        state = State.Move;
    }

    protected override void CancelWarnings()
    {
        base.CancelWarnings();
        if (circle != null) circle.End(0.1f);
        circle = null;
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 小怪的「個性」（組員 E）：怎麼移動、怎麼攻擊。跟 EnemyController 掛在同一個物件上。
///
/// EnemyController 還是負責血量、受傷、死亡、被打退、發現玩家；
/// 發現玩家之後，每個物理幀呼叫這裡的 Tick()，由這裡決定要做什麼。
/// 沒有掛任何 EnemyBehaviour 的敵人，就用 EnemyController 原本的追蹤和攻擊。
///
/// 想做新的敵人：寫一個繼承 EnemyBehaviour 的腳本，實作 Tick()，掛到 Prefab 上就好。
/// 攻擊都要先有預警（變色、紅線、紅圈），玩家才躲得掉。
/// </summary>
[RequireComponent(typeof(EnemyController))]
public abstract class EnemyBehaviour : MonoBehaviour
{
    protected static readonly Color WindupTint = new Color(1f, 0.35f, 0.3f);

    protected EnemyController enemy;
    /// <summary>可以開始下一次攻擊的時間</summary>
    protected float nextAttack;

    private Rigidbody2D playerBody;
    private LineRenderer line;
    private float side = 1f;        // 繞著玩家走的方向（1 = 逆時針）
    private float nextSideChange;

    /// <summary>這間是第幾間房間（RoomDifficulty 會設定），越後面招式可以越難</summary>
    public int Room { get; set; } = 1;

    /// <summary>
    /// 牠們多厲害，0～1：第 1 間 0.2，每間 +0.16，第 6 間起是 1。
    /// 影響預判玩家走位的準度、預警多久、兩次攻擊之間等多久，讓玩家在前幾間有時間學會躲。
    /// </summary>
    protected float Skill => Mathf.Clamp01(0.2f + 0.16f * (Room - 1));

    /// <summary>攻擊前的預警有幾秒（前幾間比較久）</summary>
    protected float Windup => enemy.windupTime * Mathf.Lerp(1.35f, 1f, Skill);

    /// <summary>正在做動作（就算玩家跑遠了也要做完）</summary>
    public virtual bool Busy => false;
    /// <summary>現在打不斷、推不動</summary>
    public virtual bool Unstoppable => false;

    protected Vector2 Me => enemy.Position;
    protected Vector2 Target => enemy.Player.position;
    protected float Speed => enemy.EnemySpeed;
    protected int Damage => enemy.contactDamage;

    /// <summary>朝玩家的方向（長度 1）</summary>
    protected Vector2 ToPlayer
    {
        get
        {
            Vector2 d = Target - Me;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
        }
    }

    /// <summary>玩家照現在的方向走，seconds 秒後會在哪裡（預判用；玩家臨時換方向就躲得掉）。越後面的房間越準</summary>
    protected Vector2 Predict(float seconds)
    {
        if (playerBody == null) playerBody = enemy.Player.GetComponent<Rigidbody2D>();
        return playerBody != null ? Target + Vector2.ClampMagnitude(playerBody.linearVelocity, 7f) * (seconds * Skill) : Target;
    }

    protected virtual void Awake()
    {
        enemy = GetComponent<EnemyController>();
        side = Random.value < 0.5f ? 1f : -1f;
        nextAttack = Time.time + Random.Range(0.5f, 1.4f);   // 不要一出生就攻擊，也不要全部同時攻擊
    }

    protected virtual void OnDestroy()
    {
        CancelWarnings();
    }

    /// <summary>每個物理幀呼叫一次。distance = 離玩家幾格</summary>
    public abstract void Tick(float distance);

    /// <summary>被打斷（打退、站不穩、大招）</summary>
    public virtual void Interrupt()
    {
        CancelWarnings();
        enemy.ResetTint();
    }

    /// <summary>受傷前呼叫，可以減少傷害（盾牌）。回傳真正要扣多少</summary>
    public virtual float FilterDamage(float damage)
    {
        return damage;
    }

    /// <summary>會不會擋住這次的打退（盾牌）</summary>
    public virtual bool BlocksKnockback()
    {
        return false;
    }

    /// <summary>血量歸零，物件消失之前</summary>
    public virtual void OnDied()
    {
    }

    /// <summary>收掉還沒發動的預警（被打斷或死掉時）</summary>
    protected virtual void CancelWarnings()
    {
        HideLine();
    }

    // ===== 輪流攻擊 =====
    // 同一時間最多幾隻一起出手（第 1 間 2 隻，每 2 間多 1 隻），其他的先在旁邊繞。
    // 不然一大群同時撲過來，玩家怎麼躲都躲不掉。近戰和遠程分開算。
    private static readonly List<EnemyBehaviour> closeAttackers = new List<EnemyBehaviour>();
    private static readonly List<EnemyBehaviour> farAttackers = new List<EnemyBehaviour>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetAttackers()
    {
        closeAttackers.Clear();
        farAttackers.Clear();
    }

    /// <summary>輪到我攻擊了嗎。可以的話會先佔一個位子，動作做完（Busy 變成 false）自動讓出來</summary>
    protected bool TakeTurn(bool ranged = false)
    {
        List<EnemyBehaviour> list = ranged ? farAttackers : closeAttackers;
        list.RemoveAll(e => e == null || e == this || !e.Busy);
        if (list.Count >= 2 + Room / 2)
        {
            nextAttack = Time.time + Random.Range(0.15f, 0.45f);   // 等一下再問
            return false;
        }
        list.Add(this);
        return true;
    }

    protected void AttackAgainIn(float seconds)
    {
        nextAttack = Time.time + seconds * Random.Range(0.8f, 1.25f) * Mathf.Lerp(1.8f, 1f, Skill);
    }

    /// <summary>
    /// 繞著玩家走，保持 distance 格左右的距離。被石頭擋住就換邊，中間隔著石頭就繞過去找玩家。
    /// </summary>
    protected void CircleAround(float distance, float speed)
    {
        Vector2 to = Target - Me;
        float now = to.magnitude;
        if (now < 0.01f || !enemy.CanReach(0.25f))
        {
            enemy.WalkTo(Target, speed);
            return;
        }
        if (Time.time >= nextSideChange)
        {
            nextSideChange = Time.time + Random.Range(1.2f, 3f);
            if (Random.value < 0.5f) side = -side;
        }
        to /= now;
        Vector2 around = new Vector2(-to.y, to.x) * side;
        // 太遠就靠近、太近就後退，剛好就純粹繞圈
        float pull = Mathf.Clamp((now - distance) / 1.2f, -1f, 1f);
        if (enemy.Step(to * pull + around * (1.05f - 0.75f * Mathf.Abs(pull)), speed)) return;
        side = -side;
        nextSideChange = Time.time + 1f;
        if (enemy.Step(to * pull - around, speed)) return;
        if (pull > 0f) enemy.WalkTo(Target, speed);
    }

    // ===== 預警的紅線 =====

    /// <summary>畫一條紅線提示要往哪裡衝、往哪裡射。strength 0～1 越來越明顯</summary>
    protected void ShowLine(Vector2 from, Vector2 to, float width, float strength)
    {
        if (line == null) line = EnemyHazard.Line(transform, "WarnLine", 2, width, 38);
        line.enabled = true;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        line.startWidth = line.endWidth = width;
        Color c = EnemyHazard.WarnColor;
        c.a = 0.5f * strength;
        line.startColor = c;
        c.a = 0.12f * strength;
        line.endColor = c;
    }

    protected void HideLine()
    {
        if (line != null) line.enabled = false;
    }

    /// <summary>玩家在 reach 格以內就扣血，回傳有沒有打到</summary>
    protected bool HitPlayerWithin(Vector2 point, float reach)
    {
        PlayerController player = EnemyHazard.Player;
        if (player == null || Vector2.Distance(player.transform.position, point) > reach + EnemyHazard.PlayerRadius) return false;
        player.TakeDamage_P(Damage);
        return true;
    }
}

using System;
using UnityEngine;

/// <summary>
/// 玩家的魔力和體力（組員 E）。攻擊會消耗，不夠就不能攻擊：
///   法杖消耗「魔力」：回復很慢，要省著用
///   其他武器消耗「體力」：攻擊時慢慢回，停手一下下就開始快速回復
///
/// 每把武器消耗多少 → WeaponData 的 Mana Cost / Stamina Cost
/// 上限、回復速度   → PlayerStats 的「魔力 / 體力」（被動能力也可以加成）
///
/// SwordController 會自動加到玩家身上，不用自己掛。
/// </summary>
public class PlayerResources : MonoBehaviour
{
    public static PlayerResources Instance { get; private set; }

    [Tooltip("攻擊後要停手幾秒，體力才開始快速回復")]
    [Min(0f)] [SerializeField] private float staminaRegenDelay = 0.5f;
    [Tooltip("一直攻擊時，體力用幾成的速度回復（0.2 = 五分之一，0 = 完全不回）。蓄力中不回")]
    [Range(0f, 1f)] [SerializeField] private float regenWhileAttacking = 0.2f;

    public float Mana { get; private set; }
    public float Stamina { get; private set; }

    public float MaxMana => Stat(StatType.MaxMana, 100f);
    public float ManaRegen => Stat(StatType.ManaRegen, 8f);
    public float MaxStamina => Stat(StatType.MaxStamina, 100f);
    public float StaminaRegen => Stat(StatType.StaminaRegen, 40f);

    /// <summary>想攻擊但不夠時觸發（true = 魔力不夠，false = 體力不夠）</summary>
    public event Action<bool> OnNotEnough;

    private bool holding;
    private float staminaRegenAt;
    private float nextWarnTime;
    private GameManager game;

    private static float Stat(StatType stat, float fallback)
    {
        return PlayerStats.Instance != null ? PlayerStats.Instance.Get(stat) : fallback;
    }

    private void Awake()
    {
        Instance = this;
        Refill();
    }

    private void Start()
    {
        Refill();
        game = FindFirstObjectByType<GameManager>();
        if (game != null) game.OnRoomStarted += HandleRoomStarted;
    }

    private void OnDestroy()
    {
        if (game != null) game.OnRoomStarted -= HandleRoomStarted;
        if (Instance == this) Instance = null;
    }

    // 進新房間：全部補滿
    private void HandleRoomStarted(int room, int total)
    {
        Refill();
    }

    /// <summary>魔力、體力補滿</summary>
    public void Refill()
    {
        Mana = MaxMana;
        Stamina = MaxStamina;
    }

    private void Update()
    {
        Mana = Mathf.Min(MaxMana, Mana + ManaRegen * Time.deltaTime);
        float share = holding ? 0f : Time.time >= staminaRegenAt ? 1f : regenWhileAttacking;
        holding = false;   // 還在蓄力的話，下一幀 HoldStamina() 會再設一次
        Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRegen * share * Time.deltaTime);
    }

    /// <summary>
    /// 用這把武器攻擊一次真正要扣多少體力。
    /// 攻擊速度被動讓揮得更快，每一下就扣得更少，所以買了攻擊速度不會更快沒體力。
    /// </summary>
    public float StaminaCostOf(WeaponData weapon)
    {
        return weapon.StaminaCost / Mathf.Max(1f, Stat(StatType.AttackSpeed, 1f));
    }

    /// <summary>用這把武器攻擊一次真正要扣多少魔力（攻擊速度的算法跟體力一樣）</summary>
    public float ManaCostOf(WeaponData weapon)
    {
        return weapon.ManaCost / Mathf.Max(1f, Stat(StatType.AttackSpeed, 1f));
    }

    /// <summary>夠不夠用這把武器攻擊一次。warn = 不夠時提醒玩家（音效、閃紅、文字）</summary>
    public bool CanUse(WeaponData weapon, bool warn = true)
    {
        if (weapon == null) return true;
        bool manaOk = Mana >= ManaCostOf(weapon);
        bool staminaOk = Stamina >= StaminaCostOf(weapon);
        if (manaOk && staminaOk) return true;

        if (warn && Time.time >= nextWarnTime)
        {
            nextWarnTime = Time.time + 0.4f;
            Sfx.Play("empty");
            FloatingText.Spawn(transform.position + Vector3.up * 1.2f, manaOk ? "Out of stamina" : "Out of mana",
                               manaOk ? ResourceBarsUI.StaminaColor : ResourceBarsUI.ManaColor);
            OnNotEnough?.Invoke(!manaOk);
        }
        return false;
    }

    /// <summary>攻擊一次：扣掉這把武器要用的量</summary>
    public void Spend(WeaponData weapon)
    {
        if (weapon == null) return;
        Mana = Mathf.Max(0f, Mana - ManaCostOf(weapon));
        if (weapon.StaminaCost > 0f)
        {
            Stamina = Mathf.Max(0f, Stamina - StaminaCostOf(weapon));
            staminaRegenAt = Time.time + staminaRegenDelay;
        }
    }

    /// <summary>正在蓄力（拉弓、舉刀）：體力先不回復</summary>
    public void HoldStamina()
    {
        holding = true;
        staminaRegenAt = Mathf.Max(staminaRegenAt, Time.time + staminaRegenDelay);
    }
}

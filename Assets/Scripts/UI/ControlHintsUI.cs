using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 操作提示（組員 E）：
///   第 1 間房間左下角列出按鍵，做過的那一項會消失，進第 2 間就全部收起來
///   換武器時在畫面下方顯示這把武器怎麼用
/// </summary>
public class ControlHintsUI : MonoBehaviour
{
    private const float TipTime = 5f;

    private class Hint
    {
        public CanvasGroup group;
        public Func<bool> done;
        public bool isDone;
    }

    private readonly List<Hint> hints = new List<Hint>();
    private TMP_Text tipText;
    private CanvasGroup tipGroup;
    private float tipLeft;
    private GameManager game;
    private WeaponManager weapons;
    private PlayerWeaponPickup pickup;
    private SkillController skill;
    private bool pickedUp;
    private WeaponData shownWeapon;

    /// <summary>還有幾項操作沒做過（測試用）</summary>
    public int HintsLeft
    {
        get
        {
            int n = 0;
            foreach (Hint h in hints) if (!h.isDone) n++;
            return n;
        }
    }

    /// <summary>武器說明寫什麼（測試用）</summary>
    public string Tip => tipText != null ? tipText.text : "";

    private void Awake()
    {
        RectTransform tip = UIBuilder.Rect(transform, "Weapon Tip", new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(980f, 88f));
        UIBuilder.Box(tip, new Color(0f, 0f, 0f, 0.55f));
        tipGroup = tip.gameObject.AddComponent<CanvasGroup>();
        tipGroup.alpha = 0f;
        tipGroup.blocksRaycasts = false;
        tipText = UIBuilder.Text(tip, "Text", "", 28f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 84f));
    }

    private void Start()
    {
        game = FindFirstObjectByType<GameManager>();
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            weapons = player.GetComponent<WeaponManager>();
            pickup = player.GetComponent<PlayerWeaponPickup>();
            skill = player.GetComponent<SkillController>();
            if (pickup != null) pickup.OnPickedUp += HandlePickedUp;
        }

        // 從下往上排
        Add("Esc", "Pause", () => Input.GetKeyDown(KeyCode.Escape));
        Add("F", "Pick up a weapon", () => pickedUp);
        Add("R", "Ultimate (evolve in the shop)", () => UltimateController.IsBusy);
        Add("E", "Magic gun (one shot)", () => skill != null && skill.IsGunMode);
        Add("Left Click", "Attack (hold to repeat)", () => Input.GetMouseButtonUp(0) && Time.timeScale > 0f);
        Add("W A S D", "Move", () => Input.GetAxisRaw("Horizontal") != 0f || Input.GetAxisRaw("Vertical") != 0f);
    }

    private void OnDestroy()
    {
        if (pickup != null) pickup.OnPickedUp -= HandlePickedUp;
    }

    private void HandlePickedUp(WeaponData weapon)
    {
        pickedUp = true;
    }

    private void Add(string key, string action, Func<bool> done)
    {
        RectTransform row = UIBuilder.Rect(transform, "Hint " + key, Vector2.zero, new Vector2(40f, 100f + hints.Count * 46f), new Vector2(460f, 40f));
        RectTransform box = UIBuilder.Rect(row, "Key", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(130f, 38f));
        UIBuilder.Box(box, new Color(0f, 0f, 0f, 0.6f));
        TMP_Text keyText = UIBuilder.Text(box, "Text", key, 22f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 38f));
        keyText.color = UIBuilder.Gold;
        UIBuilder.Text(row, "Action", action, 24f, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(144f, 0f), new Vector2(316f, 38f));
        CanvasGroup group = row.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        hints.Add(new Hint { group = group, done = done });
    }

    private void Update()
    {
        bool hideAll = game != null && game.CurrentRoom > 1;
        foreach (Hint h in hints)
        {
            if (!h.isDone && (hideAll || h.done())) h.isDone = true;
            float target = h.isDone ? 0f : 1f;
            if (h.group.alpha != target) h.group.alpha = Mathf.MoveTowards(h.group.alpha, target, Time.unscaledDeltaTime * 1.5f);
        }

        WeaponData current = weapons != null ? weapons.CurrentWeaponData : null;
        if (current != null && current != shownWeapon)
        {
            shownWeapon = current;
            ShowTip(Describe(current));
        }

        if (tipLeft > 0f)
        {
            tipLeft -= Time.unscaledDeltaTime;
            tipGroup.alpha = Mathf.Clamp01(Mathf.Min((TipTime - tipLeft) / 0.25f, tipLeft / 0.6f));
        }
    }

    public void ShowTip(string text)
    {
        tipText.text = text;
        tipLeft = TipTime;
    }

    /// <summary>一把武器的說明：怎麼用、消耗什麼、特殊攻擊</summary>
    public static string Describe(WeaponData weapon)
    {
        string how;
        switch (weapon.AttackType)
        {
            case WeaponAttackType.ChargeSwing: how = "Hold to charge, release early or keep holding"; break;
            case WeaponAttackType.ChargeShot: how = "Hold to draw, release early or keep holding"; break;
            case WeaponAttackType.Shot: how = "Click or hold to shoot"; break;
            case WeaponAttackType.Cast: how = "Click or hold to cast at the cursor"; break;
            default: how = "Click or hold to slash"; break;
        }
        string cost = weapon.ManaCost > 0f ? weapon.ManaCost.ToString("0") + " mana" : weapon.StaminaCost.ToString("0.#") + " stamina";
        string finisher = FinisherName(weapon.Finisher);
        return "<color=#EDC259><b>" + weapon.WeaponName + "</b></color>   " + how + "   <color=#B8B0A0>(" + cost + ")</color>" +
               (finisher != "" ? "\n<size=24>After " + weapon.FinisherAfter + " attacks: " + finisher + "</size>" : "") +
               (WeaponEvolution.IsEvolved(weapon) ? "<size=24>    <color=#FFD45A>[R] " + WeaponEvolution.NameOf(weapon.Ultimate) + "</color></size>" : "");
    }

    private static string FinisherName(WeaponFinisher finisher)
    {
        switch (finisher)
        {
            case WeaponFinisher.SwordWave: return "Sword Wave";
            case WeaponFinisher.GroundSlam: return "Ground Slam";
            case WeaponFinisher.KnifeFan: return "Knife Fan";
            case WeaponFinisher.SpinSlash: return "Spin Slash";
            case WeaponFinisher.PowerArrow: return "Piercing Arrow";
            case WeaponFinisher.ScatterShot: return "Scatter Shot";
            case WeaponFinisher.ChainCircles: return "Chain Circles";
            default: return "";
        }
    }
}

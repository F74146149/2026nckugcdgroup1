using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 大招（組員 E）：拿著進化過的武器按 R。
///
/// 流程：畫面稍微變暗、出現招式名稱（大約 0.4 秒）→ 放招 → 恢復，開始冷卻。
/// 遊戲不會變慢、鏡頭也不會縮放，動畫直接播。
/// 放招期間玩家無敵、不能普通攻擊，但可以走路（斧頭、匕首、蓄力刀除外）。每把武器的招式寫在 UltimateMoves.cs。
///
/// 冷卻幾秒、傷害多少 → Assets/Data 裡每把武器的 Ultimate 欄位。
/// SwordController 會自動加到玩家身上，不用自己掛。
/// </summary>
public partial class UltimateController : MonoBehaviour
{
    public static UltimateController Instance { get; private set; }

    /// <summary>大招正在演（GameManager 會等它演完才開商店）</summary>
    public static bool IsBusy => Instance != null && Instance.casting;

    /// <summary>開始放大招時觸發（UI 顯示招式名稱用）</summary>
    public event Action<WeaponData> OnCast;

    private const float IntroTime = 0.42f;

    private WeaponManager weapons;
    private SwordController sword;
    private SkillController skill;
    private PlayerController player;
    private Rigidbody2D rb;
    private SpriteRenderer body;

    private bool casting;
    private float cooldownLeft;
    private float cooldownTotal = 1f;
    private float nextWarnTime;

    private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    private readonly List<int> orders = new List<int>();
    private readonly List<GameObject> temporary = new List<GameObject>();

    public bool IsCasting => casting;
    public float CooldownLeft => Mathf.Max(0f, cooldownLeft);
    /// <summary>冷卻了幾成（1 = 可以用了）</summary>
    public float Ready01 => cooldownTotal > 0f ? 1f - Mathf.Clamp01(cooldownLeft / cooldownTotal) : 1f;
    public WeaponData Weapon => weapons != null ? weapons.CurrentWeaponData : null;
    public bool IsEvolved => WeaponEvolution.IsEvolved(Weapon);
    public bool IsReady => IsEvolved && !casting && cooldownLeft <= 0f;
    /// <summary>放了幾次（測試用）</summary>
    public int CastCount { get; private set; }

    private Vector2 Center => transform.position;

    private void Awake()
    {
        Instance = this;
        weapons = GetComponent<WeaponManager>();
        sword = GetComponentInChildren<SwordController>(true);
        skill = GetComponent<SkillController>();
        player = GetComponent<PlayerController>();
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<SpriteRenderer>();
    }

    private void OnDisable()
    {
        // 換場景、重新開始：放到一半也要全部恢復
        if (casting) Finish(0f);
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (casting)
        {
            if (player != null) player.GrantInvincibility(0.35f);
            return;
        }
        if (cooldownLeft > 0f)
        {
            cooldownLeft -= Time.deltaTime;
            if (cooldownLeft <= 0f && IsEvolved)
            {
                Sfx.Play("ult_ready");
                UltFx.Ring(Center, 1.6f, WeaponEvolution.ColorOf(Weapon.Ultimate), 0.5f);
            }
        }
        if (Input.GetKeyDown(KeyCode.R)) TryCast();
    }

    /// <summary>放大招，成功回傳 true</summary>
    public bool TryCast()
    {
        WeaponData weapon = Weapon;
        if (casting || weapon == null || Time.timeScale <= 0f) return false;
        if (player != null && player.PlayercurrentHealth <= 0) return false;
        if (skill != null && skill.IsGunMode) return false;
        if (!IsEvolved)
        {
            Warn("Evolve this weapon in the shop first", UIBuilder.Sand);
            return false;
        }
        if (cooldownLeft > 0f)
        {
            Warn("Ultimate ready in " + Mathf.CeilToInt(cooldownLeft) + "s", UIBuilder.Sand);
            return false;
        }
        if (weapon.Ultimate == WeaponUltimate.AnubisExecution && FindPrey() == null)
        {
            Warn("No target nearby", UIBuilder.Sand);
            return false;
        }

        StartCoroutine(Cast(weapon));
        return true;
    }

    private void Warn(string text, Color color)
    {
        if (Time.time < nextWarnTime) return;
        nextWarnTime = Time.time + 0.5f;
        Sfx.Play("empty");
        FloatingText.Spawn(transform.position + Vector3.up * 1.2f, text, color);
    }

    private IEnumerator Cast(WeaponData weapon)
    {
        casting = true;
        CastCount++;
        cooldownTotal = Mathf.Max(1f, weapon.UltimateCooldown);
        cooldownLeft = cooldownTotal;
        if (sword != null) sword.CancelAttack();
        // 這幾招的動作要站在原地，其他的可以邊走邊放
        LockPlayer(weapon.Ultimate == WeaponUltimate.TombBreaker || weapon.Ultimate == WeaponUltimate.AnubisExecution || weapon.Ultimate == WeaponUltimate.WingsOfHorus);
        HitFlash.Stop(gameObject);   // 剛好在閃紅光的話先停掉
        Highlight();
        OnCast?.Invoke(weapon);

        Color color = WeaponEvolution.ColorOf(weapon.Ultimate);
        yield return Intro(color);

        float damage = weapon.UltimateDamage;
        switch (weapon.Ultimate)
        {
            case WeaponUltimate.BladesOfRa: yield return BladesOfRa(damage, color); break;
            case WeaponUltimate.TombBreaker: yield return TombBreaker(damage, color); break;
            case WeaponUltimate.AnubisExecution: yield return AnubisExecution(damage, color); break;
            case WeaponUltimate.WingsOfHorus: yield return WingsOfHorus(damage, color); break;
            case WeaponUltimate.RainOfNeith: yield return RainOfNeith(damage, color); break;
            case WeaponUltimate.WadjetsFang: yield return WadjetsFang(damage, color); break;
            case WeaponUltimate.FallingSun: yield return FallingSun(damage, color); break;
        }
        Finish(0.45f);
    }

    // 開場：變暗、腳下出現法陣、光點聚集
    private IEnumerator Intro(Color color)
    {
        UltScreen.Dark(0.5f, 0.16f, Color.Lerp(Color.black, color, 0.07f));
        UltScreen.Flash(color, 0.35f, 0.25f);
        Sfx.Play("ult_start", 1f, 0f);

        UltFx.Glow("sigil_outer", Center, 8f, color, IntroTime + 0.45f).Size(1f, 8f).Turn(0f, 55f).Fade(0.12f, 0.4f).Order(48).Follow(transform);
        UltFx.Glow("sigil_inner", Center, 8f, color, IntroTime + 0.45f).Size(11f, 7.4f).Turn(20f, -75f).Fade(0.25f, 0.4f).Order(48).Follow(transform);
        UltFx.Glow("rays", Center, 9f, color, IntroTime + 0.15f).Size(2f, 10f).Turn(0f, 40f).Fade(0.2f, 0.25f).Order(49).Follow(transform);
        UltFx.Glow("pillar", Center + Vector2.up * 4.2f, 1f, color, IntroTime + 0.1f).Stretch(new Vector2(0.3f, 1.6f), new Vector2(3.4f, 2.3f)).Fade(0.2f, 0.3f).Order(49).Follow(transform);
        UltFx.Gather(Center, 6f, color, 60, IntroTime * 0.95f);
        yield return Pause(IntroTime * 0.5f);
        UltFx.Gather(Center, 4.5f, color, 40, IntroTime * 0.45f);
        yield return Pause(IntroTime * 0.5f);

        UltFx.Ring(Center, 7f, color, 0.45f);
        UltFx.Glow("glow", Center, 6f, color, 0.35f).Size(2f, 9f).Fade(0f, 0.3f);
        UltScreen.Flash(Color.Lerp(color, Color.white, 0.3f), 0.55f, 0.22f);
        GameFeel.Shake(0.25f, 0.25f);
    }

    /// <summary>等幾秒：不受打擊停頓影響，遊戲暫停時會停住</summary>
    private static IEnumerator Pause(float seconds)
    {
        for (float t = 0f; t < seconds; t += UltFx.Delta) yield return null;
    }

    // ===== 玩家 =====

    private void LockPlayer(bool locked)
    {
        if (player != null) player.MovementLocked = locked;
        if (locked && rb != null) rb.linearVelocity = Vector2.zero;
    }

    // 玩家和武器畫在變暗的畫面上面
    private void Highlight()
    {
        renderers.Clear();
        orders.Clear();
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(false))
        {
            if (!sr.enabled || sr.sortingOrder > 10) continue;
            renderers.Add(sr);
            orders.Add(sr.sortingOrder);
            sr.sortingOrder += 50;
        }
    }

    private void ShowPlayer(bool show)
    {
        foreach (SpriteRenderer sr in renderers) if (sr != null) sr.enabled = show;
    }

    // 大招用到、最後要清掉的東西
    private T Temporary<T>(T thing) where T : Component
    {
        temporary.Add(thing.gameObject);
        return thing;
    }

    private void Finish(float seconds)
    {
        casting = false;
        ShowPlayer(true);
        for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null) renderers[i].sortingOrder = orders[i];
        renderers.Clear();
        orders.Clear();
        foreach (GameObject go in temporary) if (go != null) Destroy(go);
        temporary.Clear();
        LockPlayer(false);
        if (player != null) player.GrantInvincibility(0.6f);   // 演完留一點時間反應
        UltScreen.Restore(seconds);
    }

    // ===== 武器的圖 =====

    // 手上這把武器的大圖，長度 length 格（不發光）
    private FxSprite WeaponImage(Vector2 position, float length, float life, bool glow, Color color)
    {
        Sprite sprite = Weapon != null ? Weapon.WeaponSprite : null;
        float scale = sprite != null ? length / Mathf.Max(0.01f, sprite.bounds.size.x) : 1f;
        return FxSprite.Get(sprite, glow ? UltFx.GlowMaterial : UltFx.SolidMaterial, position, scale, color, life);
    }
}

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店右邊的「武器終極進化」卡片（組員 E）：花 1000 金幣進化手上的武器，之後按 R 放大招。
/// ShopUI 會自動建立，不用放進場景。規則在 WeaponEvolution。
/// </summary>
public class EvolutionCardUI : MonoBehaviour
{
    private Image frame;
    private Image glow;
    private Image sigilOuter;
    private Image sigilInner;
    private Image icon;
    private Image flash;
    private TMP_Text title;
    private TMP_Text weaponName;
    private TMP_Text ultimateName;
    private TMP_Text kind;
    private TMP_Text description;
    private TMP_Text price;
    private Button button;
    private TMP_Text buttonText;
    private Action<string> showMessage;
    private WeaponManager weapons;
    private Color color = Color.white;
    private float flashLeft;

    /// <summary>購買按鈕（測試用）</summary>
    public Button BuyButton => button;
    public string UltimateName => ultimateName != null ? ultimateName.text : "";

    public static EvolutionCardUI Create(Transform panel, Vector2 position, Action<string> message)
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        RectTransform root = UIBuilder.Rect(panel, "Evolution Card", middle, position, new Vector2(390f, 500f));
        EvolutionCardUI card = root.gameObject.AddComponent<EvolutionCardUI>();
        card.showMessage = message;
        card.Build(root);
        return card;
    }

    private void Build(RectTransform root)
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Vector2 top = new Vector2(0.5f, 1f);
        glow = Picture(root, "Glow", "glow", middle, Vector2.zero, new Vector2(760f, 900f));
        frame = UIBuilder.Box(UIBuilder.Fill(root, "Frame"), UIBuilder.Gold);
        RectTransform inner = UIBuilder.Fill(root, "Inner");
        inner.offsetMin = Vector2.one * 5f;
        inner.offsetMax = Vector2.one * -5f;
        UIBuilder.Box(inner, new Color(0.075f, 0.05f, 0.08f, 1f), true);

        title = UIBuilder.Text(inner, "Title", "ULTIMATE EVOLUTION", 28f, TextAlignmentOptions.Center, top, new Vector2(0f, -12f), new Vector2(370f, 36f));
        title.color = UIBuilder.Gold;
        title.fontStyle = FontStyles.Bold;

        sigilOuter = Picture(inner, "Sigil Outer", "sigil_outer", top, new Vector2(0f, -54f), new Vector2(186f, 186f));
        sigilInner = Picture(inner, "Sigil Inner", "sigil_inner", top, new Vector2(0f, -54f), new Vector2(186f, 186f));
        RectTransform iconRect = UIBuilder.Rect(inner, "Icon", top, new Vector2(0f, -72f), new Vector2(150f, 150f));
        icon = UIBuilder.Box(iconRect, Color.white);
        icon.preserveAspect = true;
        iconRect.pivot = middle;
        iconRect.anchoredPosition = new Vector2(0f, -147f);   // 法陣的正中間
        iconRect.localRotation = Quaternion.Euler(0f, 0f, 35f);

        weaponName = UIBuilder.Text(inner, "Weapon", "", 24f, TextAlignmentOptions.Center, top, new Vector2(0f, -246f), new Vector2(370f, 30f));
        ultimateName = UIBuilder.Text(inner, "Ultimate", "", 32f, TextAlignmentOptions.Center, top, new Vector2(0f, -274f), new Vector2(370f, 40f));
        ultimateName.fontStyle = FontStyles.Bold;
        kind = UIBuilder.Text(inner, "Kind", "", 20f, TextAlignmentOptions.Center, top, new Vector2(0f, -313f), new Vector2(370f, 26f));
        description = UIBuilder.Text(inner, "Description", "", 21f, TextAlignmentOptions.Center, top, new Vector2(0f, -340f), new Vector2(350f, 54f));
        description.textWrappingMode = TextWrappingModes.Normal;
        price = UIBuilder.Text(inner, "Price", "", 30f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(370f, 36f));
        price.fontStyle = FontStyles.Bold;

        button = UIBuilder.Button(inner, "EVOLVE", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(240f, 46f), Buy);
        buttonText = button.GetComponentInChildren<TMP_Text>();
        ColorBlock colors = button.colors;
        colors.normalColor = colors.selectedColor = new Color(0.94f, 0.94f, 0.94f);
        colors.disabledColor = Color.white;   // 不能按的顏色在 Refresh 裡設定
        button.colors = colors;

        flash = UIBuilder.Box(UIBuilder.Fill(root, "Flash"), Color.clear);
    }

    private static Image Picture(Transform parent, string objectName, string sprite, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rt = UIBuilder.Rect(parent, objectName, anchor, position, size);
        // 用中心當軸，轉的時候才不會跑掉
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position + new Vector2((0.5f - anchor.x) * size.x, (0.5f - anchor.y) * size.y);
        Image image = UIBuilder.Box(rt, Color.white);
        image.sprite = UltFx.Sprite(sprite);
        return image;
    }

    private WeaponData Weapon
    {
        get
        {
            if (weapons == null) weapons = FindFirstObjectByType<WeaponManager>();
            return weapons != null ? weapons.CurrentWeaponData : null;
        }
    }

    /// <summary>依照手上的武器和金幣更新卡片</summary>
    public void Refresh()
    {
        WeaponData weapon = Weapon;
        bool exists = weapon != null && weapon.Ultimate != WeaponUltimate.None;
        gameObject.SetActive(exists);
        if (!exists) return;

        bool evolved = WeaponEvolution.IsEvolved(weapon);
        int gold = CurrencyManager.Instance != null ? CurrencyManager.Instance.Gold : 0;
        color = WeaponEvolution.ColorOf(weapon.Ultimate);

        icon.sprite = weapon.WeaponSprite;
        weaponName.text = weapon.WeaponName;
        ultimateName.text = WeaponEvolution.NameOf(weapon.Ultimate);
        ultimateName.color = Color.Lerp(color, Color.white, 0.25f);
        kind.text = WeaponEvolution.KindOf(weapon.Ultimate) + "   -   " + weapon.UltimateCooldown.ToString("0") + "s COOLDOWN";
        kind.color = color;
        description.text = WeaponEvolution.DescriptionOf(weapon.Ultimate);
        price.text = evolved ? "EVOLVED" : WeaponEvolution.Price + " G";
        price.color = evolved ? UIBuilder.Gold : gold >= WeaponEvolution.Price ? Color.white : new Color(1f, 0.4f, 0.4f);
        button.interactable = !evolved && gold >= WeaponEvolution.Price;
        buttonText.text = evolved ? "PRESS [R]" : "EVOLVE";
        // 買得起 = 跟其他商品一樣的金色按鈕
        button.image.color = button.interactable ? new Color(0.76f, 0.61f, 0.29f) : new Color(0.26f, 0.21f, 0.17f);
        buttonText.color = button.interactable ? new Color(0.1f, 0.07f, 0.04f) : UIBuilder.Sand;
        buttonText.fontStyle = FontStyles.Bold;
        sigilOuter.color = sigilInner.color = new Color(color.r, color.g, color.b, 0.75f);
    }

    private void Buy()
    {
        WeaponData weapon = Weapon;
        if (!WeaponEvolution.TryBuy(weapon))
        {
            Sfx.Play("empty");
            showMessage?.Invoke(WeaponEvolution.IsEvolved(weapon) ? "Already evolved" : "Not enough gold");
            return;
        }
        Sfx.Play("evolve", 1f, 0f);
        flashLeft = 0.6f;
        showMessage?.Invoke(weapon.WeaponName + " evolved! Press R to unleash " + WeaponEvolution.NameOf(weapon.Ultimate));
        Refresh();
    }

    private void Update()
    {
        // 商店開著時遊戲是暫停的，所以用 unscaled 的時間
        float now = Time.unscaledTime;
        bool evolved = WeaponEvolution.IsEvolved(Weapon);
        sigilOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, now * (evolved ? 45f : 18f));
        sigilInner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * (evolved ? 60f : 24f));
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 2.6f);
        frame.color = Color.Lerp(color, Color.Lerp(UIBuilder.Gold, Color.white, 0.4f), pulse);
        glow.color = new Color(color.r, color.g, color.b, Mathf.Lerp(0.16f, 0.34f, pulse));
        icon.rectTransform.localScale = Vector3.one * (1f + 0.04f * pulse + Mathf.Max(0f, flashLeft) * 0.8f);

        if (flashLeft > 0f) flashLeft -= Time.unscaledDeltaTime;
        flash.color = new Color(1f, 0.95f, 0.8f, Mathf.Clamp01(flashLeft / 0.6f));
    }
}

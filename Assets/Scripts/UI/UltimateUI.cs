using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 大招的 UI（組員 E）：
///   右下角的圖示：還沒進化 = 暗的；冷卻中 = 倒數秒數、慢慢填滿；可以用 = 發光、後面的法陣會轉
///   放大招時從左邊滑進來的招式名稱
/// </summary>
public class UltimateUI : MonoBehaviour
{
    private const float CutInTime = 1.15f;

    private Image sigil;
    private Image glow;
    private Image back;
    private Image icon;
    private Image shade;      // 冷卻時蓋在圖示上，越來越矮
    private RectTransform shadeRect;
    private TMP_Text keyText;
    private TMP_Text numberText;
    private TMP_Text label;
    private UltimateController ultimate;
    private WeaponData shownWeapon;
    private bool shownEvolved;
    private int shownNumber = -1;

    private RectTransform cutIn;
    private CanvasGroup cutInGroup;
    private Image cutInBand;
    private Image cutInLineTop;
    private Image cutInLineBottom;
    private Image cutInStreak;
    private Image cutInSigil;
    private Image cutInIcon;
    private TMP_Text cutInName;
    private TMP_Text cutInKind;
    private float cutInAge = CutInTime;

    /// <summary>圖示下面寫什麼、招式名稱（測試用）</summary>
    public string Label => label != null ? label.text : "";
    public string CutInName => cutInName != null ? cutInName.text : "";
    public bool CutInShowing => cutInAge < CutInTime;

    private void Awake()
    {
        BuildCutIn();

        Vector2 corner = new Vector2(1f, 0f);
        Vector2 middle = new Vector2(0.5f, 0.5f);
        RectTransform root = UIBuilder.Rect(transform, "Slot", corner, new Vector2(-64f, 84f), new Vector2(124f, 124f));
        glow = Picture(root, "Glow", "glow", new Vector2(300f, 300f));
        sigil = Picture(root, "Sigil", "sigil_outer", new Vector2(218f, 218f));
        back = UIBuilder.Box(UIBuilder.Fill(root, "Back"), UIBuilder.Gold);
        RectTransform inner = UIBuilder.Fill(root, "Inner");
        inner.offsetMin = Vector2.one * 4f;
        inner.offsetMax = Vector2.one * -4f;
        UIBuilder.Box(inner, new Color(0.08f, 0.06f, 0.08f, 1f));
        inner.gameObject.AddComponent<RectMask2D>();
        RectTransform iconRect = UIBuilder.Rect(inner, "Icon", middle, Vector2.zero, new Vector2(118f, 118f));
        iconRect.localRotation = Quaternion.Euler(0f, 0f, 35f);
        icon = UIBuilder.Box(iconRect, Color.white);
        icon.preserveAspect = true;
        shadeRect = UIBuilder.Fill(inner, "Shade");
        shade = UIBuilder.Box(shadeRect, new Color(0f, 0f, 0f, 0.72f));
        numberText = UIBuilder.Text(inner, "Number", "", 52f, TextAlignmentOptions.Center, middle, Vector2.zero, new Vector2(120f, 60f));
        numberText.color = Color.white;
        numberText.fontStyle = FontStyles.Bold;

        RectTransform key = UIBuilder.Rect(root, "Key", new Vector2(0f, 1f), new Vector2(-12f, 12f), new Vector2(38f, 38f));
        UIBuilder.Box(key, new Color(0.08f, 0.06f, 0.06f, 1f));
        keyText = UIBuilder.Text(key, "Text", "R", 28f, TextAlignmentOptions.Center, middle, Vector2.zero, new Vector2(38f, 38f));
        keyText.color = UIBuilder.Gold;
        keyText.fontStyle = FontStyles.Bold;
        label = UIBuilder.Text(root, "Label", "", 20f, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -34f), new Vector2(300f, 26f));
    }

    private static Image Picture(Transform parent, string objectName, string sprite, Vector2 size)
    {
        Image image = UIBuilder.Box(UIBuilder.Rect(parent, objectName, new Vector2(0.5f, 0.5f), Vector2.zero, size), Color.white);
        image.sprite = UltFx.Sprite(sprite);
        return image;
    }

    // ===== 招式名稱 =====

    private void BuildCutIn()
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        cutIn = UIBuilder.Rect(transform, "Cut In", middle, new Vector2(0f, -300f), new Vector2(2600f, 190f));
        cutIn.localRotation = Quaternion.Euler(0f, 0f, 3f);   // 斜一點比較有速度感
        cutInGroup = cutIn.gameObject.AddComponent<CanvasGroup>();
        cutInGroup.alpha = 0f;
        cutInGroup.blocksRaycasts = false;
        cutInBand = UIBuilder.Box(UIBuilder.Fill(cutIn, "Band"), Color.black);
        cutInStreak = UIBuilder.Box(UIBuilder.Rect(cutIn, "Streak", middle, Vector2.zero, new Vector2(2600f, 420f)), Color.white);
        cutInStreak.sprite = UltFx.Sprite("streak");
        cutInLineTop = UIBuilder.Box(UIBuilder.Rect(cutIn, "Top", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(2600f, 6f)), Color.white);
        cutInLineBottom = UIBuilder.Box(UIBuilder.Rect(cutIn, "Bottom", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(2600f, 6f)), Color.white);
        cutInSigil = UIBuilder.Box(UIBuilder.Rect(cutIn, "Sigil", middle, new Vector2(-560f, 0f), new Vector2(360f, 360f)), Color.white);
        cutInSigil.sprite = UltFx.Sprite("sigil_outer");
        RectTransform iconRect = UIBuilder.Rect(cutIn, "Weapon", middle, new Vector2(-560f, 0f), new Vector2(300f, 300f));
        iconRect.localRotation = Quaternion.Euler(0f, 0f, 28f);
        cutInIcon = UIBuilder.Box(iconRect, Color.white);
        cutInIcon.preserveAspect = true;
        cutInName = UIBuilder.Text(cutIn, "Name", "", 112f, TextAlignmentOptions.Left, middle, new Vector2(190f, 14f), new Vector2(1160f, 130f));
        cutInName.fontStyle = FontStyles.Bold | FontStyles.Italic;
        cutInName.textWrappingMode = TextWrappingModes.NoWrap;
        cutInName.enableAutoSizing = true;   // 名字太長就自動縮小
        cutInName.fontSizeMin = 60f;
        cutInName.fontSizeMax = 112f;
        cutInName.color = Color.white;
        cutInKind = UIBuilder.Text(cutIn, "Kind", "", 30f, TextAlignmentOptions.Left, middle, new Vector2(196f, -60f), new Vector2(1160f, 40f));
        cutInKind.characterSpacing = 18f;
    }

    private void HandleCast(WeaponData weapon)
    {
        Color color = WeaponEvolution.ColorOf(weapon.Ultimate);
        cutInAge = 0f;
        cutInBand.color = new Color(color.r * 0.1f, color.g * 0.1f, color.b * 0.1f, 0.88f);
        cutInStreak.color = new Color(color.r, color.g, color.b, 0.45f);
        cutInLineTop.color = cutInLineBottom.color = color;
        cutInSigil.color = new Color(color.r, color.g, color.b, 0.9f);
        cutInIcon.sprite = weapon.WeaponSprite;
        cutInName.text = WeaponEvolution.NameOf(weapon.Ultimate);
        cutInName.characterSpacing = 12f;
        cutInKind.text = weapon.WeaponName.ToUpper() + "  ULTIMATE";
        cutInKind.color = Color.Lerp(color, Color.white, 0.3f);
        cutIn.SetAsLastSibling();
    }

    private void UpdateCutIn()
    {
        if (cutInAge >= CutInTime) return;
        cutInAge += UltFx.Delta;
        float t = cutInAge;
        float open = Mathf.Clamp01(t / 0.16f);
        float close = Mathf.Clamp01((t - (CutInTime - 0.22f)) / 0.22f);
        open = 1f - (1f - open) * (1f - open) * (1f - open);

        // 帶子從一條線打開；字從左邊衝進來、慢慢往右飄；最後往右飛走
        cutIn.localScale = new Vector3(1f, open * (1f - close * close), 1f);
        cutInGroup.alpha = open * (1f - close);
        float drift = t * 46f + close * close * 900f;
        cutInName.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-1100f, 190f, open) + drift, 14f);
        cutInKind.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(900f, 196f, open) + drift * 0.6f, -60f);
        cutInIcon.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-1600f, -560f, open) + drift * 0.5f, 0f);
        cutInIcon.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.9f, 1f, open);
        cutInSigil.rectTransform.anchoredPosition = cutInIcon.rectTransform.anchoredPosition;
        cutInSigil.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 140f);
        cutInStreak.rectTransform.localScale = new Vector3(1f, 1f + 0.25f * Mathf.Sin(t * 40f), 1f);
        if (cutInAge >= CutInTime) cutInGroup.alpha = 0f;
    }

    // ===== 右下角的圖示 =====

    private void Update()
    {
        if (ultimate == null)
        {
            ultimate = UltimateController.Instance;
            if (ultimate == null) return;
            ultimate.OnCast += HandleCast;
        }
        UpdateCutIn();

        WeaponData weapon = ultimate.Weapon;
        bool evolved = ultimate.IsEvolved;
        if (weapon != shownWeapon || evolved != shownEvolved)
        {
            shownWeapon = weapon;
            shownEvolved = evolved;
            shownNumber = -1;
            icon.enabled = weapon != null;
            if (weapon != null) icon.sprite = weapon.WeaponSprite;
            label.text = weapon == null ? "" : evolved ? WeaponEvolution.NameOf(weapon.Ultimate) : "EVOLVE IN SHOP";
        }

        Color color = weapon != null ? WeaponEvolution.ColorOf(weapon.Ultimate) : Color.white;
        bool ready = ultimate.IsReady;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
        icon.color = !evolved ? new Color(0.5f, 0.5f, 0.5f, 1f) : Color.white;
        back.color = !evolved ? new Color(0.3f, 0.27f, 0.22f) : ready ? Color.Lerp(color, Color.white, pulse * 0.6f) : Color.Lerp(color, Color.black, 0.45f);
        label.color = !evolved ? new Color(0.75f, 0.7f, 0.62f, 0.75f) : ready ? Color.Lerp(color, Color.white, 0.35f) : new Color(0.7f, 0.68f, 0.65f);
        keyText.color = ready ? Color.Lerp(UIBuilder.Gold, Color.white, pulse) : evolved ? UIBuilder.Gold : new Color(0.5f, 0.46f, 0.4f);
        glow.color = new Color(color.r, color.g, color.b, ready ? 0.35f + 0.3f * pulse : 0f);
        sigil.enabled = ready;
        if (ready)
        {
            sigil.color = new Color(color.r, color.g, color.b, 0.85f);
            sigil.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 35f);
        }

        float left = evolved ? ultimate.CooldownLeft : 0f;
        shade.enabled = evolved && left > 0f;
        shadeRect.anchorMin = new Vector2(0f, ultimate.Ready01);   // 從下往上亮起來
        int number = Mathf.CeilToInt(left);
        if (number == shownNumber) return;
        shownNumber = number;
        numberText.text = number > 0 ? number.ToString() : "";
    }

    private void OnDestroy()
    {
        if (ultimate != null) ultimate.OnCast -= HandleCast;
    }
}

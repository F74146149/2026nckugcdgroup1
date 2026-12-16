using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 魔力、體力條（組員 E）：
///   左上角愛心下面：藍色 = 魔力（MP）、綠色 = 體力（SP）
///   玩家腳下：目前武器會用到的那一種，沒滿的時候才出現，打鬥時不用一直看左上角
/// 不夠用的時候會閃紅色。
/// </summary>
public class ResourceBarsUI : MonoBehaviour
{
    public static readonly Color ManaColor = new Color(0.36f, 0.62f, 1f);
    public static readonly Color StaminaColor = new Color(0.45f, 0.85f, 0.4f);
    private static readonly Color WarnColor = new Color(1f, 0.3f, 0.25f);

    private class Bar
    {
        public RectTransform fill;
        public Image fillImage;
        public Image back;
        public TMP_Text text;
        public Color color;
        public float warnUntil;
        public int shown = -1;
    }

    private Bar mana;
    private Bar stamina;
    private PlayerResources resources;
    private WeaponManager weapons;

    private Transform miniRoot;
    private Transform miniFill;
    private SpriteRenderer miniFillSprite;
    private SpriteRenderer miniBack;

    private void Awake()
    {
        mana = CreateBar("Mana", "MP", ManaColor, -98f);
        stamina = CreateBar("Stamina", "SP", StaminaColor, -128f);
    }

    private Bar CreateBar(string barName, string label, Color color, float y)
    {
        Vector2 topLeft = new Vector2(0f, 1f);
        TMP_Text tag = UIBuilder.Text(transform, barName + " Label", label, 22f, TextAlignmentOptions.Left, topLeft, new Vector2(40f, y), new Vector2(40f, 24f));
        tag.color = color;
        RectTransform back = UIBuilder.Rect(transform, barName + " Bar", topLeft, new Vector2(84f, y), new Vector2(300f, 24f));
        Image backImage = UIBuilder.Box(back, new Color(0f, 0f, 0f, 0.6f));
        RectTransform inner = UIBuilder.Fill(back, "Inner");
        inner.offsetMin = new Vector2(3f, 3f);
        inner.offsetMax = new Vector2(-3f, -3f);
        RectTransform fill = UIBuilder.Fill(inner, "Fill");
        Image fillImage = UIBuilder.Box(fill, color);
        TMP_Text text = UIBuilder.Text(back, "Number", "", 18f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 24f));
        text.color = Color.white;
        return new Bar { fill = fill, fillImage = fillImage, back = backImage, text = text, color = color };
    }

    private void Update()
    {
        if (resources == null)
        {
            resources = PlayerResources.Instance;
            if (resources == null) return;
            resources.OnNotEnough += HandleNotEnough;
            weapons = resources.GetComponent<WeaponManager>();
            BuildMiniBar(resources.transform);
        }

        Refresh(mana, resources.Mana, resources.MaxMana);
        Refresh(stamina, resources.Stamina, resources.MaxStamina);
        RefreshMiniBar();
    }

    private void OnDestroy()
    {
        if (resources != null) resources.OnNotEnough -= HandleNotEnough;
    }

    private void HandleNotEnough(bool isMana)
    {
        (isMana ? mana : stamina).warnUntil = Time.unscaledTime + 0.35f;
    }

    private static void Refresh(Bar bar, float value, float max)
    {
        float t = max > 0f ? Mathf.Clamp01(value / max) : 0f;
        bar.fill.anchorMax = new Vector2(t, 1f);
        bool warn = Time.unscaledTime < bar.warnUntil;
        bar.fillImage.color = warn ? WarnColor : bar.color;
        bar.back.color = warn ? new Color(0.5f, 0.05f, 0.05f, 0.8f) : new Color(0f, 0f, 0f, 0.6f);

        // 整數有變才重新組文字
        int rounded = Mathf.FloorToInt(value) * 10000 + Mathf.RoundToInt(max);
        if (rounded == bar.shown) return;
        bar.shown = rounded;
        bar.text.text = Mathf.FloorToInt(value) + " / " + Mathf.RoundToInt(max);
    }

    // ===== 玩家腳下的小條 =====

    private void BuildMiniBar(Transform player)
    {
        GameObject root = new GameObject("ResourceMiniBar");
        miniRoot = root.transform;
        miniRoot.SetParent(player, false);
        miniRoot.localPosition = new Vector3(0f, -0.85f, 0f);
        Sprite square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);   // 從左邊開始伸長
        miniBack = MiniSprite("Back", square, new Color(0f, 0f, 0f, 0.6f), 448, new Vector3(1.08f, 0.16f, 1f), -0.54f);
        miniFillSprite = MiniSprite("Fill", square, StaminaColor, 449, new Vector3(1f, 0.09f, 1f), -0.5f);
        miniFill = miniFillSprite.transform;
        root.SetActive(false);
    }

    private SpriteRenderer MiniSprite(string spriteName, Sprite sprite, Color color, int order, Vector3 scale, float x)
    {
        GameObject go = new GameObject(spriteName);
        go.transform.SetParent(miniRoot, false);
        go.transform.localPosition = new Vector3(x, 0f, 0f);
        go.transform.localScale = scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    private void RefreshMiniBar()
    {
        if (miniRoot == null) return;
        WeaponData weapon = weapons != null ? weapons.CurrentWeaponData : null;
        bool usesMana = weapon != null && weapon.ManaCost > 0f;
        float value = usesMana ? resources.Mana : resources.Stamina;
        float max = usesMana ? resources.MaxMana : resources.MaxStamina;
        bool show = max > 0f && value < max - 0.5f;
        if (miniRoot.gameObject.activeSelf != show) miniRoot.gameObject.SetActive(show);
        if (!show) return;

        miniFill.localScale = new Vector3(Mathf.Clamp01(value / max), 0.09f, 1f);
        bool warn = Time.unscaledTime < (usesMana ? mana : stamina).warnUntil;
        miniFillSprite.color = warn ? WarnColor : usesMana ? ManaColor : StaminaColor;
        miniBack.color = warn ? new Color(0.6f, 0.05f, 0.05f, 0.9f) : new Color(0f, 0f, 0f, 0.6f);
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// 用程式建立 UI 的小工具（組員 E）：畫布、色塊、文字、按鈕、拉桿。
/// 暫停選單、魔力體力條、操作提示都是用這個做的。
/// 座標用 1920 x 1080 的大小算，會自動縮放到玩家的螢幕。
/// </summary>
public static class UIBuilder
{
    public static readonly Color Gold = new Color(0.93f, 0.76f, 0.35f);
    public static readonly Color Sand = new Color(0.9f, 0.86f, 0.78f);
    public static readonly Color Dark = new Color(0.09f, 0.07f, 0.06f, 0.94f);

    public static Canvas Canvas(string name, int order)
    {
        GameObject go = new GameObject(name);
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    /// <summary>anchor = 貼在畫面的哪裡（0,0 左下；1,1 右上；0.5,0.5 中間），position 是離那裡多遠</summary>
    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    /// <summary>填滿整個 parent</summary>
    public static RectTransform Fill(Transform parent, string name)
    {
        RectTransform rt = Rect(parent, name, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static Image Box(RectTransform rt, Color color, bool blocksClicks = false)
    {
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = blocksClicks;
        return image;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string content, float fontSize, TextAlignmentOptions align,
                                       Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform rt = Rect(parent, name, anchor, position, size);
        TextMeshProUGUI text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = align;
        text.color = Sand;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    public static Button Button(Transform parent, string label, Vector2 anchor, Vector2 position, Vector2 size, UnityAction onClick)
    {
        RectTransform rt = Rect(parent, label + " Button", anchor, position, size);
        Image image = Box(rt, new Color(0.55f, 0.4f, 0.22f), true);   // 滑鼠移上去時的顏色；平常會被下面的 normalColor 調暗
        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = colors.selectedColor = new Color(0.66f, 0.66f, 0.66f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.45f, 0.45f, 0.45f);
        colors.fadeDuration = 0.05f;
        button.colors = colors;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;   // 不然按空白鍵會再按一次剛剛的按鈕
        button.navigation = nav;
        button.onClick.AddListener(() => Sfx.Play("click"));
        button.onClick.AddListener(onClick);

        TextMeshProUGUI text = Text(rt, "Label", label, size.y * 0.45f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        text.color = Color.white;
        return button;
    }

    /// <summary>0～1 的拉桿</summary>
    public static Slider Slider(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float value, UnityAction<float> onChanged)
    {
        RectTransform root = Rect(parent, name, anchor, position, size);

        RectTransform back = Fill(root, "Background");
        back.offsetMin = new Vector2(0f, size.y * 0.3f);
        back.offsetMax = new Vector2(0f, -size.y * 0.3f);
        Box(back, new Color(0.22f, 0.18f, 0.14f), true);

        RectTransform fillArea = Fill(root, "Fill Area");
        fillArea.offsetMin = new Vector2(0f, size.y * 0.3f);
        fillArea.offsetMax = new Vector2(0f, -size.y * 0.3f);
        RectTransform fill = Fill(fillArea, "Fill");
        Box(fill, Gold);

        RectTransform handleArea = Fill(root, "Handle Slide Area");
        RectTransform handle = Rect(handleArea, "Handle", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.y * 0.55f, 0f));
        Image handleImage = Box(handle, Color.white, true);

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        Navigation nav = slider.navigation;
        nav.mode = Navigation.Mode.None;
        slider.navigation = nav;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }
}

using UnityEngine;

/// <summary>
/// 大招時的整個畫面效果（組員 E）：變暗、閃光、鏡頭拉近拉遠。用完會自己恢復。
/// </summary>
public class UltScreen : MonoBehaviour
{
    private const int DarkOrder = 46;    // 蓋住地圖和敵人，大招的特效在它上面
    private const int FlashOrder = 420;

    private static UltScreen instance;

    private Camera cam;
    private float baseSize;
    private SpriteRenderer dark;
    private SpriteRenderer flash;
    private float darkNow;
    private float darkTarget;
    private float darkSpeed = 4f;
    private Color darkColor = Color.black;
    private float flashLeft;
    private float flashTime = 1f;
    private float flashAlpha;
    private Color flashColor;
    private float zoomTarget = 1f;
    private float zoomNow = 1f;
    private float zoomSpeed = 6f;

    private static UltScreen Get()
    {
        if (instance != null) return instance;
        Camera main = Camera.main;
        if (main == null) return null;
        GameObject go = new GameObject("UltScreen (auto)");
        instance = go.AddComponent<UltScreen>();
        instance.cam = main;
        instance.baseSize = main.orthographicSize;
        Sprite square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        instance.dark = instance.Cover("Dark", square, DarkOrder);
        instance.flash = instance.Cover("Flash", square, FlashOrder);
        instance.flash.sharedMaterial = UltFx.FlashMaterial;
        return instance;
    }

    private SpriteRenderer Cover(string coverName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(coverName);
        go.transform.SetParent(transform, false);
        go.transform.localScale = new Vector3(80f, 50f, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = UltFx.SolidMaterial;
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    /// <summary>畫面變暗到多少（0 = 正常，1 = 全黑），大約幾秒變過去</summary>
    public static void Dark(float amount, float seconds, Color? tint = null)
    {
        UltScreen s = Get();
        if (s == null) return;
        s.darkTarget = amount;
        s.darkSpeed = 1f / Mathf.Max(0.02f, seconds);
        if (tint.HasValue) s.darkColor = tint.Value;
    }

    /// <summary>整個畫面閃一下</summary>
    public static void Flash(Color color, float alpha, float seconds)
    {
        UltScreen s = Get();
        if (s == null) return;
        s.flashColor = color;
        s.flashAlpha = alpha;
        s.flashTime = s.flashLeft = Mathf.Max(0.02f, seconds);
    }

    /// <summary>鏡頭拉近（小於 1）或拉遠（大於 1），speed 越大變越快</summary>
    public static void Zoom(float scale, float speed)
    {
        UltScreen s = Get();
        if (s == null) return;
        s.zoomTarget = scale;
        s.zoomSpeed = speed;
    }

    /// <summary>全部恢復正常</summary>
    public static void Restore(float seconds)
    {
        if (instance == null) return;
        Dark(0f, seconds);
        Zoom(1f, 4f);
    }

    /// <summary>現在畫面多暗（測試用）</summary>
    public static float DarkNow => instance != null ? instance.darkNow : 0f;

    private void LateUpdate()
    {
        if (cam == null)
        {
            Destroy(gameObject);
            return;
        }
        float dt = UltFx.Delta;
        Vector3 p = cam.transform.position;
        transform.position = new Vector3(p.x, p.y, 0f);

        darkNow = Mathf.MoveTowards(darkNow, darkTarget, darkSpeed * dt);
        dark.enabled = darkNow > 0.001f;
        Color d = darkColor;
        d.a = darkNow;
        dark.color = d;

        if (flashLeft > 0f) flashLeft -= dt;
        flash.enabled = flashLeft > 0f;
        Color f = flashColor;
        float left01 = Mathf.Clamp01(flashLeft / flashTime);
        f.a = flashAlpha * left01 * left01;   // 一下子很亮，馬上退掉
        flash.color = f;

        zoomNow = Mathf.Lerp(zoomNow, zoomTarget, 1f - Mathf.Exp(-zoomSpeed * dt));
        if (Mathf.Abs(zoomNow - zoomTarget) < 0.002f) zoomNow = zoomTarget;
        cam.orthographicSize = baseSize * zoomNow;
    }

    private void OnDestroy()
    {
        if (cam != null) cam.orthographicSize = baseSize;
        if (instance == this) instance = null;
    }
}

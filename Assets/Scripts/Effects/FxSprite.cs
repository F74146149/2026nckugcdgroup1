using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一張會動的特效圖（組員 E）：放大縮小、旋轉、移動、淡入淡出，時間到自動收起來重複使用。
/// 用 UltFx.Glow / UltFx.Solid 產生，再接著設定，例如：
///   UltFx.Glow("ring", pos, 4f, Color.yellow, 0.5f).Size(0.5f, 4f).Fade(0f, 0.3f);
/// </summary>
public class FxSprite : MonoBehaviour
{
    public const int DefaultOrder = 100;
    private const int MaxPooled = 200;
    private static readonly Stack<FxSprite> pool = new Stack<FxSprite>();

    private SpriteRenderer sr;
    private Color color;
    private float life;
    private float age;
    private float wait;
    private float growTime;       // 幾秒內從開始的大小、位置變到最後（0 = 整段時間）
    private float fadeIn;
    private float fadeOut;
    private Vector2 sizeFrom;
    private Vector2 sizeTo;
    private bool keepScale;
    private bool accelerate;      // 大小、位置的變化：true = 越來越快，false = 一開始快、後來慢
    private float angle;
    private float spin;
    private Vector2 from;
    private Vector2 to;
    private Transform follow;
    private Vector2 followOffset;
    private float flicker;
    private bool playing;

    public bool IsPlaying => playing;

    public static FxSprite Get(Sprite sprite, Material material, Vector2 position, float size, Color color, float life)
    {
        FxSprite fx = null;
        while (pool.Count > 0 && fx == null) fx = pool.Pop();   // 換場景後舊的可能已經被刪掉
        if (fx == null)
        {
            GameObject go = new GameObject("Fx");
            fx = go.AddComponent<FxSprite>();
            fx.sr = go.AddComponent<SpriteRenderer>();
        }
        fx.Begin(sprite, material, position, size, color, life);
        return fx;
    }

    private void Begin(Sprite sprite, Material material, Vector2 position, float size, Color tint, float seconds)
    {
        playing = true;
        sr.sprite = sprite;
        sr.sharedMaterial = material;
        sr.sortingOrder = DefaultOrder;
        sr.flipX = sr.flipY = false;
        color = tint;
        life = Mathf.Max(0.02f, seconds);
        age = 0f;
        wait = 0f;
        growTime = 0f;
        fadeIn = 0f;
        fadeOut = life * 0.5f;
        sizeFrom = sizeTo = Vector2.one * size;
        keepScale = false;
        accelerate = false;
        angle = 0f;
        spin = 0f;
        from = to = position;
        follow = null;
        flicker = 0f;
        gameObject.SetActive(true);
        Apply();
    }

    // ===== 設定（可以一直接下去）=====

    /// <summary>大小從多少變到多少（格）</summary>
    public FxSprite Size(float start, float end) { return Stretch(Vector2.one * start, Vector2.one * end); }

    /// <summary>寬、高分開設定</summary>
    public FxSprite Stretch(Vector2 start, Vector2 end)
    {
        sizeFrom = start;
        sizeTo = end;
        Apply();
        return this;
    }

    /// <summary>轉到幾度，之後每秒轉幾度</summary>
    public FxSprite Turn(float degrees, float degreesPerSecond = 0f)
    {
        angle = degrees;
        spin = degreesPerSecond;
        Apply();
        return this;
    }

    /// <summary>朝向某個方向</summary>
    public FxSprite Face(Vector2 direction) { return Turn(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg); }

    /// <summary>前幾秒淡入、最後幾秒淡出</summary>
    public FxSprite Fade(float inSeconds, float outSeconds)
    {
        fadeIn = inSeconds;
        fadeOut = outSeconds;
        Apply();
        return this;
    }

    /// <summary>幾秒後才出現</summary>
    public FxSprite Wait(float seconds) { wait = seconds; Apply(); return this; }

    /// <summary>大小、位置在前幾秒就變完，之後停住（沒設定 = 整段時間慢慢變）</summary>
    public FxSprite Grow(float seconds) { growTime = seconds; return this; }

    /// <summary>移動到哪裡</summary>
    public FxSprite MoveTo(Vector2 target) { to = target; return this; }

    /// <summary>大小、位置的變化改成越來越快（掉下來、衝過去用）</summary>
    public FxSprite Accelerate() { accelerate = true; return this; }

    public FxSprite Order(int order) { sr.sortingOrder = order; return this; }

    public FxSprite FlipY(bool flip) { sr.flipY = flip; return this; }

    /// <summary>跟著某個東西走</summary>
    public FxSprite Follow(Transform target)
    {
        follow = target;
        if (target != null) followOffset = from - (Vector2)target.position;
        return this;
    }

    /// <summary>亮度閃爍（0～1）</summary>
    public FxSprite Flicker(float amount) { flicker = amount; return this; }

    /// <summary>自己決定這一幀的位置、角度（每一幀呼叫，例如繞圈的光劍）</summary>
    public void Place(Vector2 position, float degrees)
    {
        from = to = position;
        follow = null;
        angle = degrees;
        spin = 0f;
        if (playing) Apply();
    }

    /// <summary>不要改大小（殘影用）</summary>
    public void KeepScale() { keepScale = true; }

    /// <summary>馬上開始淡出</summary>
    public void End(float seconds)
    {
        if (!playing) return;
        wait = 0f;
        // 目前的亮度不要突然跳，從現在開始淡出
        life = age + Mathf.Max(0.01f, seconds);
        fadeOut = Mathf.Max(0.01f, seconds);
    }

    // ===== 播放 =====

    private void Update()
    {
        if (!playing) return;
        float dt = UltFx.Delta;
        if (wait > 0f)
        {
            wait -= dt;
            if (wait > 0f) return;
        }
        age += dt;
        angle += spin * dt;
        if (age >= life)
        {
            Release();
            return;
        }
        Apply();
    }

    private void Apply()
    {
        float t = Mathf.Clamp01(age / (growTime > 0f ? growTime : life));
        float e = accelerate ? t * t * t : 1f - (1f - t) * (1f - t) * (1f - t);
        if (!keepScale)
        {
            Vector2 size = Vector2.Lerp(sizeFrom, sizeTo, e);
            transform.localScale = new Vector3(size.x, size.y, 1f);
        }
        Vector2 position = Vector2.Lerp(from, to, e);
        if (follow != null) position += (Vector2)follow.position + followOffset - from;
        transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, angle));

        float alpha = wait > 0f ? 0f : 1f;
        if (fadeIn > 0f) alpha *= Mathf.Clamp01(age / fadeIn);
        if (fadeOut > 0f) alpha *= Mathf.Clamp01((life - age) / fadeOut);
        if (flicker > 0f) alpha *= 1f - flicker * Mathf.PerlinNoise(Time.unscaledTime * 22f, angle);
        Color c = color;
        c.a *= alpha;
        sr.color = c;
    }

    private void Release()
    {
        playing = false;
        follow = null;
        gameObject.SetActive(false);
        if (pool.Count < MaxPooled) pool.Push(this);
        else Destroy(gameObject);
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 大招、Boss 招式共用的特效工具（組員 E）。圖片在 Assets/Resources/Ult。
///
///   UltFx.Glow("ring", 位置, 大小, 顏色, 幾秒)   → 一張發光的圖，會自動消失（可以再接 .Size().Spin()… 設定動畫）
///   UltFx.Solid("puff", …)                     → 一樣，但不發光（煙、灰塵用）
///   UltFx.Sparks(位置, 顏色, 幾顆, 速度, 大小)   → 噴火花
///   UltFx.Gather(位置, 半徑, 顏色, 幾顆, 幾秒)   → 光點往中間聚集（蓄力用）
///
/// 時間用 UltFx.Delta：遊戲變慢（大招的慢動作）時特效還是正常速度，暫停時才會停。
/// </summary>
public static class UltFx
{
    private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    private static Material glowMaterial;
    private static Material solidMaterial;
    private static Material beamMaterial;
    private static Material flashMaterial;
    private static ParticleSystem sparks;

    /// <summary>這一幀過了多久：不受慢動作影響，暫停時是 0</summary>
    public static float Delta => Time.timeScale <= 0f ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);

    public static Sprite Sprite(string name)
    {
        if (sprites.TryGetValue(name, out Sprite sprite) && sprite != null) return sprite;
        sprite = Resources.Load<Sprite>("Ult/" + name);
        if (sprite == null) Debug.LogWarning("找不到特效圖片 Assets/Resources/Ult/" + name);
        sprites[name] = sprite;
        return sprite;
    }

    public static Material GlowMaterial
    {
        get
        {
            if (glowMaterial == null) glowMaterial = Resources.Load<Material>("Ult/UltGlow");
            if (glowMaterial == null) glowMaterial = SolidMaterial;
            return glowMaterial;
        }
    }

    public static Material SolidMaterial
    {
        get
        {
            if (solidMaterial == null) solidMaterial = new Material(Shader.Find("Sprites/Default"));
            return solidMaterial;
        }
    }

    /// <summary>光束用的材質（圖片會沿著線重複）</summary>
    public static Material BeamMaterial
    {
        get
        {
            if (beamMaterial == null)
            {
                beamMaterial = new Material(GlowMaterial);
                Sprite beam = Sprite("beam");
                if (beam != null) beamMaterial.mainTexture = beam.texture;
            }
            return beamMaterial;
        }
    }

    /// <summary>整個畫面閃光用的：加亮，但不會變成純白</summary>
    public static Material FlashMaterial
    {
        get
        {
            if (flashMaterial == null)
            {
                flashMaterial = new Material(GlowMaterial);
                flashMaterial.SetFloat("_Core", 0f);
            }
            return flashMaterial;
        }
    }

    /// <summary>發光的圖</summary>
    public static FxSprite Glow(string sprite, Vector2 position, float size, Color color, float life)
    {
        return FxSprite.Get(Sprite(sprite), GlowMaterial, position, size, color, life);
    }

    /// <summary>不發光的圖（煙、黑影）</summary>
    public static FxSprite Solid(string sprite, Vector2 position, float size, Color color, float life)
    {
        return FxSprite.Get(Sprite(sprite), SolidMaterial, position, size, color, life);
    }

    /// <summary>角色的殘影</summary>
    public static FxSprite Ghost(SpriteRenderer source, Vector2 position, Color color, float life)
    {
        FxSprite fx = FxSprite.Get(source.sprite, SolidMaterial, position, 1f, color, life);
        fx.transform.localScale = source.transform.lossyScale;
        fx.KeepScale();
        return fx;
    }

    /// <summary>往外擴散的光圈</summary>
    public static void Ring(Vector2 position, float radius, Color color, float life, float delay = 0f)
    {
        Glow("ring", position, radius * 2f, color, life).Size(0.3f, radius * 2f).Fade(0f, life * 0.8f).Wait(delay);
    }

    /// <summary>爆炸：閃光 + 光圈 + 火花</summary>
    public static void Blast(Vector2 position, float radius, Color color)
    {
        Glow("glow", position, radius * 3f, color, 0.28f).Size(radius * 1.2f, radius * 3.2f).Fade(0f, 0.25f);
        Ring(position, radius, color, 0.4f);
        Sparks(position, color, Mathf.RoundToInt(6f + radius * 5f), 3f + radius * 2.5f, 0.28f + radius * 0.05f);
    }

    // ===== 火花 =====

    public static void Sparks(Vector2 position, Color color, int count, float speed, float size, float life = 0.6f)
    {
        if (!Application.isPlaying) return;
        if (sparks == null) sparks = CreateSparks();
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            emit.position = position + dir * 0.15f;
            emit.velocity = dir * Random.Range(0.25f, 1f) * speed;
            emit.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.5f));
            emit.startSize = Random.Range(0.4f, 1f) * size;
            emit.startLifetime = Random.Range(0.45f, 1f) * life;
            emit.rotation = Random.Range(0f, 360f);
            sparks.Emit(emit, 1);
        }
    }

    /// <summary>往某個方向噴（角度是左右各幾度）</summary>
    public static void SparksTowards(Vector2 position, Vector2 direction, float angle, Color color, int count, float speed, float size, float life = 0.5f)
    {
        if (!Application.isPlaying) return;
        if (sparks == null) sparks = CreateSparks();
        float middle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float a = (middle + Random.Range(-angle, angle)) * Mathf.Deg2Rad;
            emit.position = position;
            emit.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.3f, 1f) * speed;
            emit.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.5f));
            emit.startSize = Random.Range(0.4f, 1f) * size;
            emit.startLifetime = Random.Range(0.45f, 1f) * life;
            emit.rotation = Random.Range(0f, 360f);
            sparks.Emit(emit, 1);
        }
    }

    /// <summary>光點從周圍往中間聚集</summary>
    public static void Gather(Vector2 center, float radius, Color color, int count, float seconds)
    {
        if (!Application.isPlaying) return;
        if (sparks == null) sparks = CreateSparks();
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 from = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * Random.Range(0.55f, 1f);
            float life = seconds * Random.Range(0.5f, 1f);
            emit.position = center + from;
            emit.velocity = -from / life;
            emit.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.6f));
            emit.startSize = Random.Range(0.2f, 0.5f);
            emit.startLifetime = life;
            emit.rotation = Random.Range(0f, 360f);
            sparks.Emit(emit, 1);
        }
    }

    private static ParticleSystem CreateSparks()
    {
        GameObject go = new GameObject("UltSparks (auto)");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop();
        var main = ps.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1200;
        main.gravityModifier = 0f;
        main.useUnscaledTime = true;   // 慢動作時火花照樣飛
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var fade = ps.sizeOverLifetime;
        fade.enabled = true;
        fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        Material mat = new Material(GlowMaterial);
        Sprite spark = Sprite("spark");
        if (spark != null) mat.mainTexture = spark.texture;
        r.material = mat;
        r.sortingOrder = FxSprite.DefaultOrder + 20;
        ps.Play();
        return ps;
    }
}

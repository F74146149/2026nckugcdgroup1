using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 特效預熱（組員 E）：遊戲一開始就把「變白」、「傷害數字」、「法陣線條」、大招的圖片和材質偷偷畫一次。
/// 不然第一次打到敵人時，Unity 才開始準備這些材質，畫面會卡一下。
/// 畫的時候縮到幾乎看不見，畫完馬上刪掉。不用放進場景，遊戲開始時會自動執行。
/// </summary>
public class EffectPrewarm : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        GameObject go = new GameObject("EffectPrewarm");
        DontDestroyOnLoad(go);
        go.AddComponent<EffectPrewarm>();
    }

    private IEnumerator Start()
    {
        // 等攝影機出現（最多等 2 秒）
        float waited = 0f;
        while (Camera.main == null && waited < 2f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        if (Camera.main != null)
        {
            Vector3 p = Camera.main.transform.position + Camera.main.transform.forward * 5f;
            GameObject holder = new GameObject("Prewarm");
            holder.transform.position = p;

            // 1. 敵人變白的材質
            GameObject spriteGo = new GameObject("White");
            spriteGo.transform.SetParent(holder.transform, false);
            spriteGo.transform.localScale = Vector3.one * 0.001f;
            SpriteRenderer sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            Material white = Resources.Load<Material>("HitFlashWhite");
            if (white != null) sr.sharedMaterial = white;

            // 2. 傷害數字的字型材質（有黑色外框的那個）
            GameObject textGo = new GameObject("Number");
            textGo.transform.SetParent(holder.transform, false);
            textGo.transform.localScale = Vector3.one * 0.001f;
            TextMeshPro tmp = textGo.AddComponent<TextMeshPro>();
            tmp.text = "0123456789";
            Material outline = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
            if (outline != null) tmp.fontSharedMaterial = outline;

            // 3. 法陣、劍氣的線條
            GameObject lineGo = new GameObject("Line");
            lineGo.transform.SetParent(holder.transform, false);
            LineRenderer lr = lineGo.AddComponent<LineRenderer>();
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startWidth = lr.endWidth = 0.001f;
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, Vector3.zero);
            lr.SetPosition(1, Vector3.right * 0.001f);

            // 4. 大招和 Boss 招式的圖片、發光材質（第一次按 R 才不會頓一下）
            foreach (Sprite sprite in Resources.LoadAll<Sprite>("Ult")) AddSprite(holder.transform, sprite, UltFx.GlowMaterial);
            Sprite dot = UltFx.Sprite("glow");
            AddSprite(holder.transform, dot, UltFx.SolidMaterial);
            AddSprite(holder.transform, dot, UltFx.BeamMaterial);
            AddSprite(holder.transform, dot, UltFx.FlashMaterial);

            // 畫幾幀就夠了
            for (int i = 0; i < 4; i++) yield return null;
            Destroy(holder);
        }
        Destroy(gameObject);
    }

    private static void AddSprite(Transform parent, Sprite sprite, Material material)
    {
        GameObject go = new GameObject("Sprite");
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * 0.001f;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null) sr.sharedMaterial = material;
    }
}

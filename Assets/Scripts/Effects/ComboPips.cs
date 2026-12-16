using UnityEngine;

/// <summary>
/// 玩家頭上的 combo 小方塊（組員 E）：累積幾下就亮幾格，集滿時全部閃金光，
/// 表示下一次攻擊會放出特殊攻擊。
/// SwordController 會自動建立，不用放進場景。
/// </summary>
public class ComboPips : MonoBehaviour
{
    private static readonly Color Empty = new Color(1f, 1f, 1f, 0.25f);
    private static readonly Color Filled = new Color(1f, 0.85f, 0.35f, 0.95f);
    private static Sprite square;

    private SpriteRenderer[] pips = new SpriteRenderer[0];
    private bool ready;

    public int Total => pips.Length;
    public int Lit { get; private set; }
    public bool Ready => ready;

    public static ComboPips Create(Transform player)
    {
        GameObject go = new GameObject("ComboPips");
        go.transform.SetParent(player, false);
        go.transform.localPosition = new Vector3(0f, 0.85f, 0f);
        return go.AddComponent<ComboPips>();
    }

    /// <summary>done = 已經打幾下，total = 要打幾下；total = 0 就隱藏</summary>
    public void Set(int done, int total, bool isReady)
    {
        if (pips.Length != total) Rebuild(total);
        Lit = Mathf.Clamp(done, 0, total);
        ready = isReady && total > 0;
        for (int i = 0; i < pips.Length; i++)
        {
            pips[i].color = i < Lit ? Filled : Empty;
            pips[i].transform.localScale = Vector3.one * 0.13f;
        }
    }

    private void Rebuild(int total)
    {
        foreach (SpriteRenderer p in pips) if (p != null) Destroy(p.gameObject);
        pips = new SpriteRenderer[total];
        if (square == null)
            square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        const float gap = 0.2f;
        for (int i = 0; i < total; i++)
        {
            GameObject go = new GameObject("Pip" + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3((i - (total - 1) * 0.5f) * gap, 0f, 0f);
            go.transform.localScale = Vector3.one * 0.13f;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.sortingOrder = 450;
            sr.color = Empty;
            pips[i] = sr;
        }
    }

    private void LateUpdate()
    {
        // 不跟著玩家或武器轉
        transform.rotation = Quaternion.identity;

        if (!ready) return;
        // 集滿：閃金光、一大一小
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 12f);
        Color glow = Color.Lerp(Filled, Color.white, pulse);
        for (int i = 0; i < pips.Length; i++)
        {
            pips[i].color = glow;
            pips[i].transform.localScale = Vector3.one * Mathf.Lerp(0.13f, 0.19f, pulse);
        }
    }
}

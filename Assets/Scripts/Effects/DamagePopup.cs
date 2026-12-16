using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 跳出來的傷害數字：往上飄、慢慢變透明，然後消失（組員 E）。
/// 用 DamagePopup.Spawn(位置, 傷害, 是否爆擊) 產生。
///
/// 為了不卡：用完的數字不刪掉，收起來（pool）下次再用；
/// 淡出時改材質的透明度，不用每一幀重新產生文字。
/// </summary>
public class DamagePopup : MonoBehaviour
{
    private const float Lifetime = 0.7f;
    private const float RiseSpeed = 1.6f;
    private const int MaxPooled = 64;

    private static readonly int FaceColorId = Shader.PropertyToID("_FaceColor");
    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly Stack<DamagePopup> pool = new Stack<DamagePopup>();
    private static Material outlineMaterial;
    private static bool triedLoadingMaterial;

    private TextMeshPro text;
    private Renderer textRenderer;
    private MaterialPropertyBlock block;
    private Color faceColor = Color.white;
    private Color outlineColor = Color.black;
    private float age;
    private bool isCrit;

    /// <summary>收起來等著重複使用的數字有幾個（測試用）</summary>
    public static int PooledCount => pool.Count;

    public static DamagePopup Spawn(Vector3 position, float damage, bool isCrit)
    {
        DamagePopup popup = null;
        while (pool.Count > 0 && popup == null) popup = pool.Pop();   // 換場景後舊的可能已經被刪掉，跳過
        if (popup == null) popup = Create();

        position.x += Random.Range(-0.2f, 0.2f);
        position.z = 0f;
        popup.Show(position, damage, isCrit);
        return popup;
    }

    private static DamagePopup Create()
    {
        GameObject go = new GameObject("DamagePopup");
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(3f, 1f);
        tmp.sortingOrder = 500; // 蓋在地圖和角色上面

        // 黑色外框比較看得清楚（TextMesh Pro 內建的材質）
        if (!triedLoadingMaterial)
        {
            triedLoadingMaterial = true;
            outlineMaterial = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
        }
        if (outlineMaterial != null) tmp.fontSharedMaterial = outlineMaterial;

        DamagePopup popup = go.AddComponent<DamagePopup>();
        popup.text = tmp;
        popup.textRenderer = tmp.GetComponent<Renderer>();
        popup.block = new MaterialPropertyBlock();
        Material mat = tmp.fontSharedMaterial;
        if (mat != null && mat.HasProperty(OutlineColorId)) popup.outlineColor = mat.GetColor(OutlineColorId);
        return popup;
    }

    private void Show(Vector3 position, float damage, bool crit)
    {
        isCrit = crit;
        age = 0f;
        transform.position = position;
        transform.localScale = Vector3.one * (crit ? 1.5f : 1f);
        gameObject.SetActive(true);

        text.fontSize = crit ? 6f : 4.5f;
        text.color = Color.white;
        faceColor = crit ? new Color(1f, 0.85f, 0.2f) : Color.white;
        text.text = FormatDamage(damage);
        SetAlpha(1f);
    }

    private static string FormatDamage(float damage)
    {
        // 整數就不顯示小數點；有小數就顯示一位，例如 1.2
        return Mathf.Approximately(damage, Mathf.Round(damage)) ? Mathf.RoundToInt(damage).ToString() : damage.ToString("0.#");
    }

    private void SetAlpha(float alpha)
    {
        if (textRenderer == null) return;
        textRenderer.GetPropertyBlock(block);
        Color f = faceColor; f.a = alpha;
        Color o = outlineColor; o.a = outlineColor.a * alpha;
        block.SetColor(FaceColorId, f);
        block.SetColor(OutlineColorId, o);
        textRenderer.SetPropertyBlock(block);
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age / Lifetime;

        if (t >= 1f)
        {
            // 收起來下次再用
            gameObject.SetActive(false);
            if (pool.Count < MaxPooled) pool.Push(this);
            else Destroy(gameObject);
            return;
        }

        // 往上飄，越來越慢
        transform.position += Vector3.up * RiseSpeed * (1f - t) * Time.deltaTime;

        // 爆擊一開始放大再縮回來
        if (isCrit) transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Mathf.Clamp01(t * 4f));

        // 後半段淡出
        if (t > 0.5f) SetAlpha(Mathf.Lerp(1f, 0f, (t - 0.5f) / 0.5f));
    }
}

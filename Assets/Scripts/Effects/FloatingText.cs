using TMPro;
using UnityEngine;

/// <summary>
/// 角色頭上飄出來的一行字，例如「Out of mana」（組員 E）。
/// 傷害數字用的是 DamagePopup，這個是給一般文字用的。
/// </summary>
public class FloatingText : MonoBehaviour
{
    private const float Lifetime = 0.9f;

    private TextMeshPro text;
    private Color color;
    private float age;

    public static FloatingText Spawn(Vector3 position, string content, Color color)
    {
        GameObject go = new GameObject("FloatingText");
        position.z = 0f;
        go.transform.position = position;
        FloatingText popup = go.AddComponent<FloatingText>();
        popup.text = WorldText(go, content, 3.6f, color);
        popup.color = color;
        return popup;
    }

    /// <summary>在世界裡放一行有黑框的字</summary>
    public static TextMeshPro WorldText(GameObject go, string content, float size, Color color)
    {
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        Material outline = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
        if (outline != null) tmp.fontSharedMaterial = outline;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(8f, 1f);
        tmp.sortingOrder = 480;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.text = content;
        return tmp;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }
        transform.position += Vector3.up * Time.deltaTime * 0.9f;
        Color c = color;
        c.a = Mathf.Clamp01((Lifetime - age) / 0.35f);
        text.color = c;
    }
}

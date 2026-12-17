using UnityEngine;

/// <summary>
/// 一條發光的光束（組員 E）：弩的大招、Boss 的光束都用這個。
/// 只負責畫，傷害由使用的人自己算。
/// </summary>
public class FxBeam : MonoBehaviour
{
    private static readonly float[] Taper = { 0f, 0.015f, 0.04f, 0.08f, 0.14f, 1f };
    private static readonly AnimationCurve TaperCurve = new AnimationCurve(
        new Keyframe(0f, 0.12f), new Keyframe(0.015f, 0.5f), new Keyframe(0.04f, 0.78f), new Keyframe(0.08f, 0.94f), new Keyframe(0.14f, 1f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));

    private LineRenderer outer;
    private LineRenderer core;
    private Color color;

    public static FxBeam Create(Color color, int order = FxSprite.DefaultOrder)
    {
        GameObject go = new GameObject("FxBeam");
        FxBeam beam = go.AddComponent<FxBeam>();
        beam.color = color;
        beam.outer = MakeLine(go.transform, "Outer", order);
        beam.core = MakeLine(go.transform, "Core", order + 1);
        return beam;
    }

    private static LineRenderer MakeLine(Transform parent, string lineName, int order)
    {
        GameObject go = new GameObject(lineName);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = UltFx.BeamMaterial;
        line.textureMode = LineTextureMode.Tile;
        line.useWorldSpace = true;
        // 開頭那一小段越來越寬，看起來像從一個點射出來
        line.positionCount = Taper.Length;
        line.widthCurve = TaperCurve;
        line.sortingOrder = order;
        line.numCapVertices = 0;
        return line;
    }

    /// <summary>從哪到哪、多寬、多亮（0～1）</summary>
    public void Set(Vector2 from, Vector2 to, float width, float alpha)
    {
        for (int i = 0; i < Taper.Length; i++)
        {
            Vector3 p = Vector2.Lerp(from, to, Taper[i]);
            outer.SetPosition(i, p);
            core.SetPosition(i, p);
        }
        float wobble = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 55f);
        outer.widthMultiplier = width * 2.4f * wobble;
        core.widthMultiplier = width * 1.2f * wobble;
        // 圖片的長寬比是 4:1，光束越寬，圖片也要拉越長才不會變形
        outer.textureScale = new Vector2(1f / Mathf.Max(0.2f, width * 6f), 1f);
        core.textureScale = new Vector2(1f / Mathf.Max(0.2f, width * 4f), 1f);
        Color c = color;
        c.a = alpha * 0.75f;
        outer.startColor = outer.endColor = c;
        c = Color.Lerp(color, Color.white, 0.5f);
        c.a = alpha;
        core.startColor = core.endColor = c;
    }

    private void Update()
    {
        // 光束裡的紋路一直往前流
        UltFx.BeamMaterial.SetFloat("_Scroll", -Time.unscaledTime * 3f % 1f);
    }
}

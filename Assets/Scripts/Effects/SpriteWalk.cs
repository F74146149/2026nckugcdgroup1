using UnityEngine;

/// <summary>
/// 簡單的走路動畫（組員 E）：移動時輪流換圖，並依照方向左右翻面。
/// 掛在有 SpriteRenderer 的角色身上，填好 Idle（站著）和 Walk（走路的幾張圖，臉朝右）。
/// 之後有新的圖，直接換掉這裡的圖就好。
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteWalk : MonoBehaviour
{
    [SerializeField] private Sprite idle;
    [SerializeField] private Sprite[] walk;
    [Tooltip("走路時每秒換幾張圖")]
    [Min(1f)] [SerializeField] private float framesPerSecond = 8f;
    [Tooltip("玩家勾選：臉朝滑鼠的方向，而不是移動方向")]
    [SerializeField] private bool faceAim = false;

    private SpriteRenderer sprite;
    private SwordController aim;
    private Vector3 lastPosition;
    private float movingUntil;
    private float clock;

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        if (faceAim) aim = GetComponentInChildren<SwordController>(true);
        lastPosition = transform.position;
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f) return;

        Vector2 velocity = (transform.position - lastPosition) / Time.deltaTime;
        lastPosition = transform.position;
        if (velocity.magnitude > 0.2f) movingUntil = Time.time + 0.1f;   // 停一下下不要馬上切回站著，才不會閃

        if (aim != null) sprite.flipX = Mathf.Cos(aim.angle * Mathf.Deg2Rad) < 0f;
        else if (Mathf.Abs(velocity.x) > 0.2f) sprite.flipX = velocity.x < 0f;

        if (Time.time < movingUntil && walk != null && walk.Length > 0)
        {
            clock += Time.deltaTime * framesPerSecond;
            sprite.sprite = walk[(int)clock % walk.Length];
        }
        else
        {
            clock = 0f;
            if (idle != null) sprite.sprite = idle;
        }
    }
}

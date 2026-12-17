using UnityEngine;

/// <summary>
/// 讓敵人的子彈追著玩家轉彎（組員 E）。轉彎有上限，跑起來、繞個圈就甩得掉；追幾秒後就直直飛。
/// </summary>
public class HomingShot : MonoBehaviour
{
    private Rigidbody2D rb;
    private float turnSpeed;
    private float left;

    public static void Attach(GameObject shot, float degreesPerSecond, float seconds, Color color)
    {
        HomingShot homing = shot.AddComponent<HomingShot>();
        homing.rb = shot.GetComponent<Rigidbody2D>();
        homing.turnSpeed = degreesPerSecond;
        homing.left = seconds;
        SpriteRenderer sr = shot.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.color = color;
        FxSprite glow = UltFx.Glow("glow", shot.transform.position, 1.5f, color, 2.9f).Order(0);
        glow.Follow(shot.transform);
        homing.glow = glow;
    }

    private FxSprite glow;

    private void OnDestroy()
    {
        if (glow != null && glow.IsPlaying) glow.End(0.1f);
    }

    private void FixedUpdate()
    {
        left -= Time.fixedDeltaTime;
        PlayerController player = EnemyHazard.Player;
        if (left <= 0f || player == null || rb == null) return;
        Vector2 v = rb.linearVelocity;
        Vector2 to = (Vector2)player.transform.position - rb.position;
        float now = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        float want = Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
        float a = Mathf.MoveTowardsAngle(now, want, turnSpeed * Time.fixedDeltaTime) * Mathf.Deg2Rad;
        rb.linearVelocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v.magnitude;
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 召喚型 Boss「亡靈祭司」（組員 E）：離玩家遠遠的，輪流使用：
///   召喚：叫出 3 隻小怪（場上最多 5 隻），Boss 死掉時小怪會一起消失
///   詛咒：紅圈一個接一個追著玩家的腳步
///   靈彈：一圈慢慢飛的子彈
///   玩家靠太近時會瞬間移動到別的地方
///   血量剩一半：一次召喚 4 隻、詛咒變多
/// </summary>
public class SummonerBoss : BossBase
{
    [Header("召喚")]
    [Tooltip("會召喚哪些小怪（留空 = 用 WaveManager 的敵人）")]
    [SerializeField] private GameObject[] minionPrefabs;
    [Min(1)] [SerializeField] private int maxMinions = 5;
    [Tooltip("召喚出來的小怪血量是一般的幾倍")]
    [Min(0.05f)] [SerializeField] private float minionHealth = 0.5f;

    [Header("移動")]
    [SerializeField] private float keepDistance = 7f;
    [Tooltip("玩家多近就瞬間移動")]
    [SerializeField] private float blinkDistance = 2.6f;
    [Min(0f)] [SerializeField] private float blinkCooldown = 4f;

    private static readonly Color MagicColor = new Color(0.7f, 0.4f, 1f);

    private readonly List<GameObject> minions = new List<GameObject>();
    private WaveManager waves;
    private RoomManager room;
    private int pattern;
    private float nextBlink;

    /// <summary>召喚過幾隻、瞬移幾次（測試用）</summary>
    public int Summoned { get; private set; }
    public int Blinks { get; private set; }

    public int MinionsAlive
    {
        get
        {
            minions.RemoveAll(m => m == null);
            return minions.Count;
        }
    }

    protected override void Start()
    {
        base.Start();
        waves = FindFirstObjectByType<WaveManager>();
        room = FindFirstObjectByType<RoomManager>();
    }

    private void OnDestroy()
    {
        if (!gameObject.scene.isLoaded) return;   // 換場景、停止遊戲時不用做

        // Boss 死掉，小怪跟著消失（不會掉錢、不會影響下一間房間）
        foreach (GameObject m in minions)
        {
            if (m == null) continue;
            DeathBurst.Spawn(m.transform.position, MagicColor);
            Destroy(m);
        }
    }

    protected override IEnumerator Act()
    {
        yield return Strafe(Enraged ? 0.8f : 1.3f, keepDistance);
        if (ToPlayer.magnitude < blinkDistance && Time.time >= nextBlink) yield return Blink();

        switch (pattern++ % 3)
        {
            case 0: yield return Summon(); break;
            case 1: yield return Curse(); break;
            default: yield return Orbs(); break;
        }
    }

    private IEnumerator Summon()
    {
        GameObject[] prefabs = minionPrefabs != null && minionPrefabs.Length > 0 ? minionPrefabs : waves != null ? waves.EnemyPrefabs : null;
        if (prefabs == null || prefabs.Length == 0) yield break;

        int count = Mathf.Min(Enraged ? 4 : 3, maxMinions - MinionsAlive);
        Tint(MagicColor);
        Sfx.Play("cast");
        for (int i = 0; i < count; i++)
        {
            Vector3 spot = SafeSpotNear(rb.position, 2.2f);
            DeathBurst.Spawn(spot, MagicColor);
            yield return new WaitForSeconds(0.25f);

            GameObject prefab = prefabs[Random.Range(0, prefabs.Length)];
            if (prefab == null) continue;
            GameObject minion = Instantiate(prefab, spot, Quaternion.identity, waves != null ? waves.transform : null);
            EnemyController c = minion.GetComponent<EnemyController>();
            if (c != null)
            {
                if (waves != null) waves.Difficulty.ApplyTo(c);
                c.currentHealth *= minionHealth;
                c.goldDrop = Mathf.Min(1, c.goldDrop);   // 不能一直召喚來刷錢
                c.detectionRange = 30f;                  // 一出來就追玩家
            }
            minions.Add(minion);
            Summoned++;
        }
        Tint(baseColor);
        yield return new WaitForSeconds(0.6f);
    }

    private IEnumerator Curse()
    {
        Tint(MagicColor);
        int count = Enraged ? 6 : 4;
        for (int i = 0; i < count; i++)
        {
            EnemyBlast.Spawn(rb.position + ToPlayer, 1.4f, 0.85f, Damage);   // 落在玩家現在站的地方，一直走就不會被打到
            Sfx.Play("cast", 0.5f);
            yield return new WaitForSeconds(0.4f);
        }
        Tint(baseColor);
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator Orbs()
    {
        for (int i = 0; i < (Enraged ? 3 : 2); i++)
        {
            ShootRing(10, 4.5f, i * 18f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    private IEnumerator Blink()
    {
        nextBlink = Time.time + blinkCooldown;
        Blinks++;
        velocity = Vector2.zero;
        DeathBurst.Spawn(transform.position, MagicColor, 20, 1.3f);
        Sfx.Play("blink");

        // 隨機挑一塊離玩家 6～12 格的地板
        Vector2 playerPos = rb.position + ToPlayer;
        Vector3[] floor = room != null ? room.GetEnemySpawnPoints() : new Vector3[0];
        var choices = new List<Vector3>();
        foreach (Vector3 p in floor)
        {
            float d = Vector2.Distance(p, playerPos);
            if (d >= 6f && d <= 12f) choices.Add(p);
        }
        if (choices.Count > 0)
        {
            Vector2 target = choices[Random.Range(0, choices.Count)];
            rb.position = target;
            transform.position = target;
        }
        DeathBurst.Spawn(transform.position, MagicColor, 20, 1.3f);
        yield return new WaitForSeconds(0.4f);
    }

    // 附近的一塊地板（不會把小怪生在牆裡）
    private Vector3 SafeSpotNear(Vector2 center, float distance)
    {
        Vector3[] floor = room != null ? room.GetEnemySpawnPoints() : new Vector3[0];
        var near = new List<Vector3>();
        foreach (Vector3 p in floor)
        {
            float d = Vector2.Distance(p, center);
            if (d >= 1.2f && d <= distance + 1f) near.Add(p);
        }
        if (near.Count > 0) return near[Random.Range(0, near.Count)];
        return center + Random.insideUnitCircle.normalized * distance;
    }
}

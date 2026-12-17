using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 召喚型 Boss「亡靈祭司」（組員 E）：離玩家遠遠的，輪流使用：
///   召喚：叫出 3 隻小怪（場上最多 5 隻），Boss 死掉時小怪會一起消失
///   詛咒：紅圈一個接一個追著玩家的腳步
///   靈彈：一圈慢慢飛的子彈
///   怨靈：會轉彎追著玩家的靈魂
///   墓環：一圈爆炸圍住玩家（有兩個出口），接著中間爆炸
///   邪眼：從身上射出好幾道光束慢慢旋轉，玩家要跟著繞（階段 2 以後）
///   玩家靠太近時會瞬間移動到別的地方
///   階段越後面：召喚更多、每一招都變多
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
        yield return Strafe(1.2f * Rest, keepDistance);
        if (ToPlayer.magnitude < blinkDistance && Time.time >= nextBlink) yield return Blink();

        switch (NextAttack(Phase == 1 ? 5 : 6))
        {
            case 0: yield return Summon(); break;
            case 1: yield return Curse(); break;
            case 2: yield return Orbs(); break;
            case 3: yield return Wraiths(); break;
            case 4: yield return GraveRing(); break;
            default: yield return EvilEye(); break;
        }
    }

    // 怨靈：追著玩家的靈魂
    private IEnumerator Wraiths()
    {
        Using("Wraiths");
        Tint(MagicColor);
        UltFx.Gather(rb.position, 3f, MagicColor, 24, 0.5f);
        Sfx.Play("cast");
        yield return new WaitForSeconds(0.45f);
        yield return HomingShots(3 + Phase * 2, 5.2f, 110f, MagicColor);
        Tint(baseColor);
        yield return new WaitForSeconds(0.7f * Rest);
    }

    // 墓環：一圈爆炸圍住玩家，留兩個出口，然後中間爆炸
    private IEnumerator GraveRing()
    {
        Using("GraveRing");
        Tint(MagicColor);
        for (int round = 0; round < Phase; round++)
        {
            Vector2 center = rb.position + ToPlayer;
            int exit = Random.Range(0, 5);
            for (int i = 0; i < 10; i++)
            {
                if (i % 5 == exit) continue;   // 出口
                EnemyBlast.Spawn(center + Direction(i * 36f) * 3.4f, 1.05f, 0.7f, Damage).Tint(MagicColor).Pillar();
            }
            EnemyBlast.Spawn(center, 2.5f, 1.35f, Damage).Tint(MagicColor);
            UltFx.Glow("sigil_outer", center, 8f, MagicColor, 1.4f).Size(6f, 8.4f).Turn(0f, 70f).Fade(0.2f, 0.3f).Order(37);
            Sfx.Play("cast", 0.8f);
            yield return new WaitForSeconds(1.25f);
        }
        Tint(baseColor);
        yield return new WaitForSeconds(0.5f);
    }

    // 邪眼：光束從身上射出，慢慢旋轉
    private IEnumerator EvilEye()
    {
        Using("EvilEye");
        velocity = Vector2.zero;
        Tint(MagicColor);
        Sfx.Play("cast");
        const float warn = 1.1f;
        float seconds = 3f + Phase * 0.5f;
        int beams = Phase == 3 ? 4 : 3;
        float spin = (Random.value < 0.5f ? 1f : -1f) * 36f;
        // 一開始不會直接打到玩家：玩家在兩道光束中間
        float start = Mathf.Atan2(ToPlayer.y, ToPlayer.x) * Mathf.Rad2Deg + 180f / beams;
        UltFx.Glow("sigil_inner", rb.position, 5f, MagicColor, warn + seconds).Size(1f, 5f).Turn(0f, spin * 2f).Fade(0.2f, 0.4f).Order(37).Follow(transform);
        for (int i = 0; i < beams; i++)
            EnemyBeam.Spawn(rb.position, start + i * 360f / beams, 18f, 0.85f, warn, seconds, Damage, MagicColor, spin, transform);
        yield return new WaitForSeconds(warn + 0.3f);
        // 同時放慢慢飛的靈彈
        for (float t = 0f; t < seconds - 0.3f; t += 1.1f)
        {
            if (Phase == 3) ShootRing(8, 3.8f, Random.Range(0f, 45f));
            yield return new WaitForSeconds(1.1f);
        }
        Tint(baseColor);
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator Summon()
    {
        GameObject[] prefabs = minionPrefabs != null && minionPrefabs.Length > 0 ? minionPrefabs : waves != null ? waves.EnemyPrefabs : null;
        if (prefabs == null || prefabs.Length == 0) yield break;

        Using("Summon");
        int count = Mathf.Min(2 + Phase, maxMinions - MinionsAlive);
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
        Using("Curse");
        Tint(MagicColor);
        int count = 3 + Phase * 2;
        for (int i = 0; i < count; i++)
        {
            EnemyBlast.Spawn(rb.position + ToPlayer, 1.4f, 0.85f, Damage).Tint(MagicColor).Pillar();   // 落在玩家現在站的地方，一直走就不會被打到
            Sfx.Play("cast", 0.5f);
            yield return new WaitForSeconds(0.34f);
        }
        Tint(baseColor);
        yield return new WaitForSeconds(0.5f);
    }

    private IEnumerator Orbs()
    {
        Using("Orbs");
        for (int i = 0; i < 2 + Phase; i++)
        {
            ShootRing(10 + Phase * 2, 4.8f, i * 13f);
            yield return new WaitForSeconds(0.45f);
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
            if (d >= 6f && d <= 12f && EnemyPath.IsFree(p, 0.8f)) choices.Add(p);   // 旁邊要夠空才站得下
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

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一波一波生敵人（組員 D）。
///
///   StartWaves() → 生第 1 波 → 這波全部死掉 → 等一下 → 生下一波 → …
///   → 最後一波也打完 → 發出 OnAllWavesCleared（GameManager 收到後開商店）
///
/// 生出來的敵人都放在 WaveManager 底下，用「底下還剩幾隻」判斷這波打完了沒，
/// 所以敵人的程式不用特別通知這裡，只要死的時候 Destroy 自己就好。
/// </summary>
public class WaveManager : MonoBehaviour
{
    /// <summary>到第幾間房間才會開始出現的敵人（組員 E）</summary>
    [Serializable]
    public class EnemyUnlock
    {
        public GameObject prefab;
        [Tooltip("第幾間房間開始出現（那一間的第 1 波一定會有一隻）")]
        [Min(1)] public int fromRoom = 2;
        [Tooltip("多常出現（基本的敵人每種都是 1）")]
        [Min(0f)] public float weight = 0.5f;
        [Tooltip("一波最多幾隻（之後每 4 間房間多 1 隻）")]
        [Min(1)] public int maxPerWave = 3;
    }

    [Tooltip("會隨機從這些敵人裡挑（第 1 間就會出現）")]
    [SerializeField] private GameObject[] enemyPrefabs;
    [Tooltip("後面的房間才會出現的敵人")]
    [SerializeField] private EnemyUnlock[] unlocks = new EnemyUnlock[0];
    [Tooltip("留空會自動找場景裡的 RoomManager")]
    [SerializeField] private RoomManager roomManager;

    [Header("波數")]
    [Min(1)] [SerializeField] private int waves = 2;
    [Tooltip("一波打完到下一波之間等幾秒")]
    [Min(0f)] [SerializeField] private float timeBetweenWaves = 1.5f;

    [Header("每波敵人數量（地圖越大敵人越多）")]
    [Tooltip("地圖上每幾格地板生 1 隻敵人（數字越小敵人越多）。\n最小的地圖約 70 格地板、最大的約 2200 格")]
    [Min(1)] [SerializeField] private int tilesPerEnemy = 100;
    [Tooltip("一波最少幾隻（很小的地圖也至少有這麼多）")]
    [Min(1)] [SerializeField] private int minEnemiesPerWave = 5;
    [Tooltip("一波最多幾隻（很大的地圖也不會超過這個數字）")]
    [Min(1)] [SerializeField] private int maxEnemiesPerWave = 40;
    [Tooltip("離玩家至少幾格才會生敵人，避免一出生就撞到玩家")]
    [Min(0f)] [SerializeField] private float safeRadius = 5f;
    [Tooltip("每一幀最多生幾隻（一大波分成好幾幀生，遊戲才不會卡一下）")]
    [Min(1)] [SerializeField] private int spawnPerFrame = 3;

    // 這一波還沒生出來的敵人（分批生）
    private readonly Queue<KeyValuePair<GameObject, Vector3>> pendingSpawns = new Queue<KeyValuePair<GameObject, Vector3>>();

    /// <summary>正在打波次中（還沒全部打完）</summary>
    [NonSerialized] public bool spawning = false;

    /// <summary>現在是第幾波（從 1 開始）</summary>
    public int CurrentWave { get; private set; }
    /// <summary>Inspector 設定的基本波數（第 1 間的波數）</summary>
    public int BaseWaves => waves;
    /// <summary>這間房間總共幾波（難度提高時可能比 Waves 多）</summary>
    public int TotalWaves => difficulty.waves > 0 ? difficulty.waves : waves;
    /// <summary>場上還活著幾隻（包含這一波還沒生出來的）</summary>
    public int AliveEnemies => CountAliveEnemies() + pendingSpawns.Count;
    /// <summary>這間房間的難度（GameManager 給的）</summary>
    public RoomDifficulty Difficulty => difficulty;

    /// <summary>小怪的 Prefab（召喚型 Boss 用）</summary>
    public GameObject[] EnemyPrefabs => enemyPrefabs;
    /// <summary>後面才會出現的敵人</summary>
    public EnemyUnlock[] Unlocks => unlocks;

    private RoomDifficulty difficulty = RoomDifficulty.Normal;

    /// <summary>新的一波開始（第幾波, 總共幾波）</summary>
    public event Action<int, int> OnWaveStarted;
    /// <summary>所有波次都打完了</summary>
    public event Action OnAllWavesCleared;

    private bool waitingForNextWave;
    private float nextWaveTimer;
    private Transform player;
    private EnemyCountManager enemyCounter;

    private void Awake()
    {
        if (roomManager == null) roomManager = FindFirstObjectByType<RoomManager>();
    }

    /// <summary>從第 1 波開始（沒有加強）</summary>
    public void StartWaves()
    {
        StartWaves(RoomDifficulty.Normal);
    }

    /// <summary>從第 1 波開始，生出來的敵人套用這間房間的難度</summary>
    public void StartWaves(RoomDifficulty roomDifficulty)
    {
        difficulty = roomDifficulty;
        ClearEnemies();
        CurrentWave = 0;
        waitingForNextWave = false;
        spawning = true;
        SpawnNextWave();
    }

    /// <summary>舊的名字，跟 StartWaves 一樣</summary>
    public void countwaves()
    {
        StartWaves();
    }

    private void Update()
    {
        if (!spawning) return;

        if (waitingForNextWave)
        {
            nextWaveTimer -= Time.deltaTime;
            if (nextWaveTimer <= 0f)
            {
                waitingForNextWave = false;
                SpawnNextWave();
            }
            return;
        }

        // 這一波還沒生完：繼續生，生完才檢查打完了沒
        if (pendingSpawns.Count > 0)
        {
            SpawnPending();
            return;
        }

        if (CountAliveEnemies() > 0) return;

        // 這一波打完了
        if (CurrentWave >= TotalWaves)
        {
            spawning = false;
            Debug.Log("All waves cleared");
            OnAllWavesCleared?.Invoke();
        }
        else
        {
            waitingForNextWave = true;
            nextWaveTimer = timeBetweenWaves;
        }
    }

    private void SpawnNextWave()
    {
        CurrentWave++;
        int count = SpawnEnemy();

        // 讓舊的 EnemyCountManager 也知道這波有幾隻
        if (enemyCounter == null) enemyCounter = FindFirstObjectByType<EnemyCountManager>();
        if (enemyCounter != null) enemyCounter.enemyCount = count;

        Debug.Log("Wave " + CurrentWave + " / " + TotalWaves + ": " + count + " enemies");
        OnWaveStarted?.Invoke(CurrentWave, TotalWaves);
    }

    /// <summary>
    /// 這張地圖一波要生幾隻：地板格數 ÷ tilesPerEnemy（四捨五入），再限制在最少～最多之間。
    /// 例：每 100 格 1 隻 → 地板 70 格 = 4 隻（最少）、1000 格 = 10 隻、2200 格 = 22 隻
    /// </summary>
    public int EnemiesForFloorTiles(int floorTiles)
    {
        int count = Mathf.RoundToInt((float)floorTiles / tilesPerEnemy);
        return Mathf.Clamp(count, minEnemiesPerWave, Mathf.Max(minEnemiesPerWave, maxEnemiesPerWave));
    }

    /// <summary>生一波敵人，回傳生了幾隻</summary>
    private int SpawnEnemy()
    {
        if (roomManager == null)
        {
            Debug.LogError("Assign the RoomManager in the Inspector.", this);
            return 0;
        }

        List<GameObject> validEnemyPrefabs = new List<GameObject>();
        if (enemyPrefabs != null)
        {
            foreach (GameObject enemyPrefab in enemyPrefabs)
            {
                if (enemyPrefab != null)
                {
                    validEnemyPrefabs.Add(enemyPrefab);
                }
            }
        }

        if (validEnemyPrefabs.Count == 0)
        {
            Debug.LogError("Assign at least one enemy prefab in the Inspector.", this);
            return 0;
        }

        int interiorWidth = roomManager.map_width - 2;
        int interiorHeight = roomManager.map_height - 2;
        if (interiorWidth <= 0 || interiorHeight <= 0)
        {
            Debug.LogError("The map must be at least 3 by 3 to spawn enemies.", this);
            return 0;
        }

        // 只用離玩家夠遠的地板
        Vector3 playerPos = GetPlayerPosition();
        Vector3[] allSpawnPoints = roomManager.GetEnemySpawnPoints();
        List<Vector3> availableSpawnPoints = new List<Vector3>();
        // 地圖太小、離玩家夠遠的地板不夠多：距離放寬一點再找
        for (float radius = safeRadius; availableSpawnPoints.Count < minEnemiesPerWave && radius >= 0f; radius -= 1f)
        {
            availableSpawnPoints.Clear();
            foreach (Vector3 point in allSpawnPoints)
            {
                Vector2 offset = point - playerPos;
                if (offset.magnitude >= radius) availableSpawnPoints.Add(point);
            }
        }

        if (availableSpawnPoints.Count == 0)
        {
            Debug.LogError("No floor spawn points are available for enemies.", this);
            return 0;
        }

        // 地圖越大（地板越多）敵人越多
        // 難度越高每波越多（一樣不超過 Max Enemies Per Wave）
        int enemyCount = EnemiesForFloorTiles(allSpawnPoints.Length);
        enemyCount = Mathf.Clamp(Mathf.RoundToInt(enemyCount * difficulty.countMultiplier), minEnemiesPerWave, Mathf.Max(minEnemiesPerWave, maxEnemiesPerWave));
        enemyCount = Mathf.Min(enemyCount, availableSpawnPoints.Count);

        var used = new int[unlocks.Length];   // 這一波每種「後面才出現的敵人」已經有幾隻
        for (int i = 0; i < enemyCount; i++)
        {
            int spawnPointIndex = UnityEngine.Random.Range(0, availableSpawnPoints.Count);
            Vector3 position = availableSpawnPoints[spawnPointIndex];
            availableSpawnPoints.RemoveAt(spawnPointIndex);
            GameObject enemyPrefab = PickEnemy(validEnemyPrefabs, used, i == 0 && CurrentWave == 1);
            pendingSpawns.Enqueue(new KeyValuePair<GameObject, Vector3>(enemyPrefab, position));
        }

        SpawnPending();   // 第一批馬上出現，剩下的接下來幾幀生
        return enemyCount;
    }

    // 隨機挑一種敵人：基本的每種機率一樣，後面才出現的依照 weight。
    // introduce = 這間房間剛開放的新敵人一定要出現（讓玩家認識牠）
    private GameObject PickEnemy(List<GameObject> basic, int[] used, bool introduce)
    {
        float total = basic.Count;
        for (int i = 0; i < unlocks.Length; i++)
        {
            if (!CanSpawn(unlocks[i], used[i])) continue;
            if (introduce && unlocks[i].fromRoom == difficulty.room)
            {
                used[i]++;
                return unlocks[i].prefab;
            }
            total += unlocks[i].weight;
        }

        float roll = UnityEngine.Random.value * total;
        for (int i = 0; i < unlocks.Length; i++)
        {
            if (!CanSpawn(unlocks[i], used[i])) continue;
            roll -= unlocks[i].weight;
            if (roll > 0f) continue;
            used[i]++;
            return unlocks[i].prefab;
        }
        return basic[UnityEngine.Random.Range(0, basic.Count)];
    }

    private bool CanSpawn(EnemyUnlock unlock, int already)
    {
        if (unlock == null || unlock.prefab == null || difficulty.room < unlock.fromRoom) return false;
        return already < unlock.maxPerWave + (difficulty.room - unlock.fromRoom) / 4;
    }

    // 生出排隊中的敵人，每一幀最多 spawnPerFrame 隻
    private void SpawnPending()
    {
        for (int i = 0; i < spawnPerFrame && pendingSpawns.Count > 0; i++)
        {
            KeyValuePair<GameObject, Vector3> next = pendingSpawns.Dequeue();
            GameObject spawned = Instantiate(next.Key, next.Value, Quaternion.identity, transform);
            difficulty.ApplyTo(spawned.GetComponent<EnemyController>());   // 越後面的房間敵人越強
        }
    }

    private int CountAliveEnemies()
    {
        int alive = 0;
        foreach (Transform child in transform)
        {
            if (child.gameObject.activeInHierarchy) alive++;
        }
        return alive;
    }

    private void ClearEnemies()
    {
        pendingSpawns.Clear();
        foreach (Transform child in transform)
        {
            Destroy(child.gameObject);
        }
    }

    private Vector3 GetPlayerPosition()
    {
        if (player == null)
        {
            GameObject found = GameObject.FindWithTag("Player");
            if (found != null) player = found.transform;
        }
        return player != null ? player.position : Vector3.zero;
    }
}

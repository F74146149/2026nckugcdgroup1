using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 整局遊戲的流程（組員 D）。
///
/// 無限模式（Endless，預設）：
///   第 1 間 → 小怪一波一波 → 打完開商店 → 下一間 → …一直打下去，直到玩家死掉
///   每 Boss Every Rooms 間（預設第 5、10、15… 間）小怪打完後會出 Boss，打倒才進商店
///   房間越後面，敵人越強（難度曲線，見下面「難度曲線」那幾個數值）
///
/// 一般模式（Endless 關掉）：
///   打完 Rooms To Win 間就勝利；最後一間有 Boss 的話，打倒 Boss 才勝利
///
/// 玩家死掉時，組員 E 的 PlayerHealthDisplay 會打開失敗畫面，這裡不用管。
/// </summary>
public class GameManager : MonoBehaviour
{
    [SerializeField] private RoomManager roomManager;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private Transform player;

    [Header("流程")]
    [Tooltip("進場景就自動開始第 1 間房間")]
    [SerializeField] private bool startOnPlay = true;
    [Tooltip("無限關卡：一直打下去，直到玩家死掉（不會出現勝利畫面）")]
    [SerializeField] private bool endless = true;
    [Tooltip("一般模式：打完幾間房間算勝利")]
    [Min(1)] [SerializeField] private int roomsToWin = 3;
    [Tooltip("每多一間房間，商店價格增加多少（0.25 = 貴 25%）")]
    [Min(0f)] [SerializeField] private float priceIncreasePerRoom = 0.25f;

    [Header("Boss")]
    [Tooltip("場景裡的 Boss（當作範本，開始時會藏起來；每次 Boss 房間複製一隻出來）。\n留空 = 沒有 Boss")]
    [SerializeField] private GameObject boss;
    [Tooltip("其他 Boss 的 Prefab。每次 Boss 房間從「上面那隻 + 這些」裡輪流出現，全部出過一輪才會重複")]
    [SerializeField] private List<GameObject> extraBosses = new List<GameObject>();
    [Tooltip("Boss 至少離玩家幾格出現")]
    [Min(0f)] [SerializeField] private float bossSpawnDistance = 5f;
    [Tooltip("無限模式：每幾間房間出一隻 Boss（5 = 第 5、10、15… 間）")]
    [Min(1)] [SerializeField] private int bossEveryRooms = 5;

    [Header("難度曲線（每多一間房間）")]
    [Tooltip("敵人血量每間 +多少（0.2 = 每間 +20%）")]
    [Min(0f)] [SerializeField] private float healthPerRoom = 0.2f;
    [Tooltip("血量每間再乘多少（0.12 = 再 x1.12）。會越滾越大，才追得上玩家後期買的一堆能力。\n例：第 5 間約 2.8 倍、第 10 間約 8 倍、第 15 間約 19 倍")]
    [Min(0f)] [SerializeField] private float healthGrowth = 0.12f;
    [Tooltip("敵人移動速度每間 +多少（0.03 = +3%）")]
    [Min(0f)] [SerializeField] private float speedPerRoom = 0.03f;
    [Tooltip("移動速度最多幾倍（太快會躲不掉）")]
    [Min(1f)] [SerializeField] private float maxSpeedMultiplier = 1.5f;
    [Tooltip("敵人攻擊頻率每間 +多少（0.03 = +3%）")]
    [Min(0f)] [SerializeField] private float attackRatePerRoom = 0.03f;
    [Tooltip("攻擊頻率最多幾倍")]
    [Min(1f)] [SerializeField] private float maxAttackRate = 1.6f;
    [Tooltip("每波敵人數量每間 +多少（0.13 = +13%，一樣不超過 WaveManager 的上限）")]
    [Min(0f)] [SerializeField] private float enemyCountPerRoom = 0.13f;
    [Tooltip("每幾間房間多一波（0 = 不加）")]
    [Min(0)] [SerializeField] private int extraWaveEveryRooms = 5;
    [Tooltip("一間最多幾波")]
    [Min(1)] [SerializeField] private int maxWaves = 4;
    [Tooltip("每幾間房間，敵人攻擊多扣 1 格（0 = 不加）")]
    [Min(0)] [SerializeField] private int extraDamageEveryRooms = 6;
    [Tooltip("敵人掉的金幣每間 +多少（0.1 = +10%，讓商店變貴時也買得起）")]
    [Min(0f)] [SerializeField] private float goldPerRoom = 0.1f;

    /// <summary>現在是第幾間房間（從 1 開始）</summary>
    public int CurrentRoom { get; private set; }
    public int RoomsToWin => roomsToWin;
    public bool Endless => endless;

    /// <summary>這間房間的難度</summary>
    public RoomDifficulty Difficulty { get; private set; } = RoomDifficulty.Normal;

    /// <summary>Boss 已經出現、還沒被打倒</summary>
    public bool BossFightActive { get; private set; }
    /// <summary>現在場上的 Boss（沒有就是 null）</summary>
    public GameObject CurrentBoss => currentBoss;

    /// <summary>新房間開始時觸發（第幾間, 總共幾間；無限模式的總共是 0）</summary>
    public event Action<int, int> OnRoomStarted;
    /// <summary>房間的敵人全部打完時觸發（第幾間）</summary>
    public event Action<int> OnRoomCleared;
    /// <summary>Boss 出現時觸發</summary>
    public event Action OnBossSpawned;

    // 商店是不是「房間打完」才打開的；測試鍵 O 打開的商店關掉時不換房間
    private bool waitingForShop;
    private ShopManager subscribedShop;
    private bool subscribedWaves;
    private bool bossSpawnedThisRoom;
    private bool clearedDuringUltimate;
    private GameObject currentBoss;
    private readonly List<GameObject> bossBag = new List<GameObject>();   // 這一輪還沒出現過的 Boss

    private void Start()
    {
        if (startOnPlay) StartGame();
    }

    private void Update()
    {
        // 最後一隻是被大招打死的：等大招演完才開商店
        if (clearedDuringUltimate && !UltimateController.IsBusy)
        {
            clearedDuringUltimate = false;
            AfterRoomCleared();
        }

        // Boss 被打倒（死掉時會把自己刪掉）
        if (BossFightActive && (currentBoss == null || !currentBoss.activeInHierarchy))
        {
            BossFightActive = false;
            currentBoss = null;
            Debug.Log("Boss defeated!");
            AfterRoomCleared();
        }
    }

    private void OnDestroy()
    {
        if (subscribedWaves && waveManager != null) waveManager.OnAllWavesCleared -= HandleAllWavesCleared;
        if (subscribedShop != null) subscribedShop.OnShopClosed -= HandleShopClosed;
    }

    /// <summary>從第 1 間房間開始</summary>
    public void StartGame()
    {
        if (roomManager == null || waveManager == null || player == null)
        {
            Debug.LogError("Assign the RoomManager, WaveManager, and player in the Inspector.", this);
            return;
        }

        Subscribe();
        CurrentRoom = 0;
        waitingForShop = false;
        clearedDuringUltimate = false;
        BossFightActive = false;
        if (currentBoss != null) Destroy(currentBoss);
        bossBag.Clear();
        if (boss != null) boss.SetActive(false);   // Boss 範本藏起來，Boss 房間再複製出來
        LoadNextRoom();
    }

    /// <summary>第幾間房間是 Boss 房間</summary>
    public bool IsBossRoom(int room)
    {
        if (boss == null && extraBosses.Count == 0) return false;
        return endless ? room % bossEveryRooms == 0 : room == roomsToWin;
    }

    /// <summary>第幾間房間的難度（第 1 間全部 1 倍）</summary>
    public RoomDifficulty DifficultyFor(int room)
    {
        int steps = Mathf.Max(0, room - 1);
        return new RoomDifficulty
        {
            room = room,
            healthMultiplier = (1f + healthPerRoom * steps) * Mathf.Pow(1f + healthGrowth, steps),
            speedMultiplier = Mathf.Min(maxSpeedMultiplier, 1f + speedPerRoom * steps),
            attackRate = Mathf.Min(maxAttackRate, 1f + attackRatePerRoom * steps),
            countMultiplier = 1f + enemyCountPerRoom * steps,
            goldMultiplier = 1f + goldPerRoom * steps,
            extraDamage = extraDamageEveryRooms > 0 ? steps / extraDamageEveryRooms : 0,
            waves = Mathf.Min(maxWaves, waveManager.BaseWaves + (extraWaveEveryRooms > 0 ? steps / extraWaveEveryRooms : 0)),
        };
    }

    private void LoadNextRoom()
    {
        CurrentRoom++;
        bossSpawnedThisRoom = false;
        RunRecord.ReportRoomReached(CurrentRoom);

        if (ShopManager.Instance != null)
        {
            ShopManager.Instance.PriceMultiplier = 1f + (CurrentRoom - 1) * priceIncreasePerRoom;
        }

        Difficulty = DifficultyFor(CurrentRoom);
        roomManager.GenerateMap(IsBossRoom(CurrentRoom));
        MovePlayerToStart();
        waveManager.StartWaves(Difficulty);

        Debug.Log(Difficulty + (IsBossRoom(CurrentRoom) ? " + BOSS" : ""));
        OnRoomStarted?.Invoke(CurrentRoom, endless ? 0 : roomsToWin);
    }

    private void MovePlayerToStart()
    {
        player.position = Vector3.zero;

        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = Vector2.zero;
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void HandleAllWavesCleared()
    {
        OnRoomCleared?.Invoke(CurrentRoom);

        // Boss 房間：小怪打完叫 Boss 出來，打倒 Boss 才算這間打完
        if (IsBossRoom(CurrentRoom) && !bossSpawnedThisRoom)
        {
            SpawnBoss();
            return;
        }

        AfterRoomCleared();
    }

    // 這間打完了：一般模式的最後一間 → 勝利；其他 → 開商店，按 Continue 進下一間
    private void AfterRoomCleared()
    {
        if (UltimateController.IsBusy)
        {
            clearedDuringUltimate = true;
            return;
        }

        if (!endless && CurrentRoom >= roomsToWin)
        {
            Victory();
            return;
        }

        if (ShopManager.Instance != null)
        {
            waitingForShop = true;
            ShopManager.Instance.OpenShop();
        }
        else
        {
            LoadNextRoom();
        }
    }

    // 隨機挑一隻這一輪還沒出現過的 Boss
    private GameObject PickBoss()
    {
        if (bossBag.Count == 0)
        {
            if (boss != null) bossBag.Add(boss);
            foreach (GameObject extra in extraBosses) if (extra != null) bossBag.Add(extra);
        }
        int index = UnityEngine.Random.Range(0, bossBag.Count);
        GameObject picked = bossBag[index];
        bossBag.RemoveAt(index);
        return picked;
    }

    private void SpawnBoss()
    {
        bossSpawnedThisRoom = true;

        // 找一塊離玩家夠遠的地板（離玩家 bossSpawnDistance 格以上），隨機挑一個
        Vector2 playerPos = player.position;
        Vector3[] floor = roomManager.GetEnemySpawnPoints();
        var far = new List<Vector3>();
        Vector3 farthest = playerPos + Vector2.right * bossSpawnDistance;
        float farthestDistance = -1f;
        foreach (Vector3 p in floor)
        {
            float d = Vector2.Distance(p, playerPos);
            if (d >= bossSpawnDistance && EnemyPath.IsFree(p, 0.8f)) far.Add(p);   // Boss 比較大，旁邊要夠空
            if (d > farthestDistance) { farthestDistance = d; farthest = p; }
        }
        Vector3 spawn = far.Count > 0 ? far[UnityEngine.Random.Range(0, far.Count)] : farthest;
        spawn.z = 0f;

        // 從範本複製一隻（範本一直藏著，下一個 Boss 房間再複製）
        GameObject template = PickBoss();
        currentBoss = Instantiate(template, spawn, template.transform.rotation);
        currentBoss.name = template.name;
        Difficulty.ApplyTo(currentBoss.GetComponent<EnemyController>());   // Boss 也跟著變強
        currentBoss.SetActive(true);
        BossFightActive = true;

        Debug.Log("Boss appears at " + spawn);
        OnBossSpawned?.Invoke();
    }

    private void Victory()
    {
        if (GameResultUI.Instance != null) GameResultUI.Instance.ShowVictory();
        else Debug.Log("Victory!");
    }

    private void HandleShopClosed()
    {
        if (!waitingForShop) return;
        waitingForShop = false;

        // 商店開著時被打開了失敗畫面，就不進下一間
        if (GameResultUI.Instance != null && GameResultUI.Instance.IsShowing) return;

        LoadNextRoom();
    }

    private void Subscribe()
    {
        if (!subscribedWaves)
        {
            waveManager.OnAllWavesCleared += HandleAllWavesCleared;
            subscribedWaves = true;
        }

        if (subscribedShop == null && ShopManager.Instance != null)
        {
            subscribedShop = ShopManager.Instance;
            subscribedShop.OnShopClosed += HandleShopClosed;
        }
    }
}

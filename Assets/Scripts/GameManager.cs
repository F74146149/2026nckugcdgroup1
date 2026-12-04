using System;
using UnityEngine;

/// <summary>
/// 整局遊戲的流程（組員 D）。
///
///   進場景 → 第 1 間房間：生成地圖、玩家回到中間、一波一波生敵人
///   → 這間房間的敵人全部打完 → 打開商店
///   → 玩家在商店按 Continue → 下一間房間（地圖重新生成、商品變貴一點）
///   → 最後一間的小怪全部打完 → Boss 出現 → 打倒 Boss → 勝利畫面
///   （沒有設定 Boss 的話，打完最後一間就直接勝利）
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
    [Tooltip("打完幾間房間算勝利")]
    [Min(1)] [SerializeField] private int roomsToWin = 3;
    [Tooltip("每多一間房間，商店價格增加多少（0.25 = 貴 25%）")]
    [Min(0f)] [SerializeField] private float priceIncreasePerRoom = 0.25f;

    [Header("Boss")]
    [Tooltip("最後一間房間的小怪打完後才出現的 Boss（場景裡的 Boss 物件，開始時會先藏起來）。\n留空 = 沒有 Boss，打完最後一間直接勝利")]
    [SerializeField] private GameObject boss;
    [Tooltip("Boss 至少離玩家幾格出現")]
    [Min(0f)] [SerializeField] private float bossSpawnDistance = 5f;

    /// <summary>現在是第幾間房間（從 1 開始）</summary>
    public int CurrentRoom { get; private set; }
    public int RoomsToWin => roomsToWin;

    /// <summary>Boss 已經出現、還沒被打倒</summary>
    public bool BossFightActive { get; private set; }

    /// <summary>新房間開始時觸發（第幾間, 總共幾間），可以拿來顯示「Room 1 / 3」</summary>
    public event Action<int, int> OnRoomStarted;
    /// <summary>房間的敵人全部打完時觸發（第幾間）</summary>
    public event Action<int> OnRoomCleared;
    /// <summary>Boss 出現時觸發</summary>
    public event Action OnBossSpawned;

    // 商店是不是「房間打完」才打開的；測試鍵 O 打開的商店關掉時不換房間
    private bool waitingForShop;
    private ShopManager subscribedShop;
    private bool subscribedWaves;
    private bool bossSpawned;

    private void Start()
    {
        if (startOnPlay) StartGame();
    }

    private void Update()
    {
        // Boss 被打倒（死掉時會把自己刪掉）→ 勝利
        if (BossFightActive && (boss == null || !boss.activeInHierarchy))
        {
            BossFightActive = false;
            Debug.Log("Boss defeated!");
            Victory();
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
        bossSpawned = false;
        BossFightActive = false;
        if (boss != null) boss.SetActive(false);   // Boss 等最後一間再出來
        LoadNextRoom();
    }

    private void LoadNextRoom()
    {
        CurrentRoom++;

        if (ShopManager.Instance != null)
        {
            ShopManager.Instance.PriceMultiplier = 1f + (CurrentRoom - 1) * priceIncreasePerRoom;
        }

        roomManager.GenerateMap();
        MovePlayerToStart();
        waveManager.StartWaves();

        Debug.Log("Room " + CurrentRoom + " / " + roomsToWin);
        OnRoomStarted?.Invoke(CurrentRoom, roomsToWin);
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

        // 最後一間：有 Boss 就叫 Boss 出來，打倒 Boss 才勝利；沒有 Boss 就直接勝利
        if (CurrentRoom >= roomsToWin)
        {
            if (boss != null && !bossSpawned) SpawnBoss();
            else if (!BossFightActive) Victory();
            return;
        }

        // 還沒打完 → 開商店，玩家按 Continue 之後才進下一間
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

    private void SpawnBoss()
    {
        bossSpawned = true;

        // 找一塊離玩家夠遠的地板（離玩家 bossSpawnDistance 格以上），隨機挑一個
        Vector2 playerPos = player.position;
        Vector3[] floor = roomManager.GetEnemySpawnPoints();
        var far = new System.Collections.Generic.List<Vector3>();
        Vector3 farthest = playerPos + Vector2.right * bossSpawnDistance;
        float farthestDistance = -1f;
        foreach (Vector3 p in floor)
        {
            float d = Vector2.Distance(p, playerPos);
            if (d >= bossSpawnDistance) far.Add(p);
            if (d > farthestDistance) { farthestDistance = d; farthest = p; }
        }
        Vector3 spawn = far.Count > 0 ? far[UnityEngine.Random.Range(0, far.Count)] : farthest;
        spawn.z = 0f;

        boss.transform.position = spawn;
        Rigidbody2D rb = boss.GetComponent<Rigidbody2D>();
        if (rb != null) rb.position = spawn;
        boss.SetActive(true);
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

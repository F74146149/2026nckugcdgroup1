using System.Collections.Generic;
using UnityEngine;

public class RoomManager : MonoBehaviour
{
    [SerializeField] GameObject floor;
    [SerializeField] GameObject wall;

    [SerializeField] GameObject rock;
    [SerializeField] GameObject water;

    [Header("效能")]
    [Tooltip("地板合併成一大塊：少生成約 2000 個物件，換房間比較不會卡。\n地板圖會自動重複鋪滿（圖的 Mesh Type 要設成 Full Rect）")]
    [SerializeField] private bool mergeFloor = true;

    [Header("外觀")]
    [Tooltip("每間房間隨機挑一個顏色染在地板、牆壁、石頭上")]
    [SerializeField] private Color[] themes =
    {
        Color.white,                            // 沙漠
        new Color(0.78f, 0.86f, 1f),            // 月光
        new Color(1f, 0.82f, 0.7f),             // 夕陽
        new Color(0.8f, 0.95f, 0.8f),           // 長滿青苔的神殿
        new Color(0.86f, 0.76f, 0.94f),         // 法老的墓室
    };
    private Color theme = Color.white;

    /// <summary>這間房間的格局</summary>
    public RoomLayout.Kind? Layout { get; private set; }

    public int map_height;
    public int map_width;
    private readonly List<Vector3> enemySpawnPoints = new List<Vector3>();

    /// <summary>做一張新地圖。bossRoom = Boss 房間（空曠的競技場），forceLayout = 指定格局（測試用）</summary>
    public void GenerateMap(bool bossRoom = false, RoomLayout.Kind? forceLayout = null)
    {
        // Boss 房間不要太小（躲不掉），也不要太大（找不到 Boss）
        map_width = bossRoom ? Random.Range(30, 47) : Random.Range(16, 64);
        map_height = bossRoom ? Random.Range(22, 33) : Random.Range(10, 40);
        if (floor == null || wall == null || rock == null || water == null)
        {
            Debug.LogError("Assign floor, wall, rock, and water prefabs in the Inspector.", this);
            return;
        }

        // 進下一間房間時，先把上一張地圖清掉
        ClearMap();

        float startX = -(map_width - 1) / 2f;
        float startY = -(map_height - 1) / 2f;
        enemySpawnPoints.Clear();

        // 石頭和水放哪裡：隨機挑一種格局（組員 E 的 RoomLayout）
        Layout = forceLayout ?? RoomLayout.Pick(map_width, map_height, bossRoom, Layout);
        RoomLayout.Cell[,] cells = RoomLayout.Build(map_width, map_height, Layout.Value);
        // 每間房間的顏色也換一下
        theme = themes != null && themes.Length > 0 ? themes[Random.Range(0, themes.Length)] : Color.white;

        if (mergeFloor) PlaceMergedFloor();

        // 告訴敵人哪幾格走不過去，牠們才會繞路（組員 E 的 EnemyPath）
        bool[,] blocked = new bool[map_width, map_height];
        for (int x = 0; x < map_width; x++)
        {
            for (int y = 0; y < map_height; y++)
            {
                bool isBorder = x == 0 || x == map_width - 1 || y == 0 || y == map_height - 1;
                GameObject prefab;
                blocked[x, y] = isBorder || cells[x, y] == RoomLayout.Cell.Rock;

                if (isBorder)
                {
                    prefab = wall;
                }
                else
                {
                    prefab = cells[x, y] == RoomLayout.Cell.Rock ? rock : cells[x, y] == RoomLayout.Cell.Water ? water : floor;
                }

                Vector3 position = new Vector3(startX + x, startY + y, 10f);
                if (!isBorder && cells[x, y] == RoomLayout.Cell.Floor)
                {
                    enemySpawnPoints.Add(new Vector3(position.x,position.y,0f));
                    if (mergeFloor) continue;   // 地板已經用一大塊鋪好了
                }

                GameObject tile = Instantiate(prefab, position, Quaternion.identity, transform);
                if (prefab != water && tile.TryGetComponent(out SpriteRenderer tileImage)) tileImage.color *= theme;
            }
        }
        EnemyPath.SetMap(blocked, new Vector2(startX, startY));
    }

    // 用一塊放大的地板鋪滿牆裡面（放在最後面，石頭和水才會蓋在上面）
    private void PlaceMergedFloor()
    {
        GameObject big = Instantiate(floor, new Vector3(0f, 0f, 10.5f), Quaternion.identity, transform);
        big.name = "Floor (merged)";
        SpriteRenderer sr = big.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color *= theme;
            // 圖片重複鋪滿整個房間（不是把一張圖拉大）
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            big.transform.localScale = Vector3.one;   // 換成 Tiled 時 Unity 會把物件放大成圖片的大小，改回來
            sr.size = new Vector2(map_width - 2, map_height - 2);
            return;
        }
        Vector3 s = big.transform.localScale;
        big.transform.localScale = new Vector3(s.x * (map_width - 2), s.y * (map_height - 2), s.z);
    }

    public Vector3[] GetEnemySpawnPoints()
    {
        return enemySpawnPoints.ToArray();
    }

    private void OnDestroy()
    {
        EnemyPath.ClearMap();   // 換場景後不要用到舊的地圖
    }

    /// <summary>刪掉目前的地圖</summary>
    public void ClearMap()
    {
        EnemyPath.ClearMap();
        foreach (Transform child in transform)
        {
            Destroy(child.gameObject);
        }
    }
}

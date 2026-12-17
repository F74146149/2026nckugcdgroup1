using System.Collections.Generic;
using UnityEngine;

public class RoomManager : MonoBehaviour
{
    private const float RockFreeRadius = 1f;

    [SerializeField] GameObject floor;
    [SerializeField] GameObject wall;

    [SerializeField] GameObject rock;
    [SerializeField] GameObject water;

    [Header("效能")]
    [Tooltip("地板合併成一大塊：少生成約 2000 個物件，換房間比較不會卡。\n地板圖會自動重複鋪滿（圖的 Mesh Type 要設成 Full Rect）")]
    [SerializeField] private bool mergeFloor = true;

    public int map_height;
    public int map_width;
    private readonly List<Vector3> enemySpawnPoints = new List<Vector3>();

    public void GenerateMap()
    {
        map_width = Random.Range(16, 64);
        map_height = Random.Range(10, 40);
        if (floor == null || wall == null || rock == null || water == null)
        {
            Debug.LogError("Assign floor, wall, rock, and water prefabs in the Inspector.", this);
            return;
        }

        // 進下一間房間時，先把上一張地圖清掉
        ClearMap();

        float startX = -(map_width - 1) / 2f;
        float startY = -(map_height - 1) / 2f;
        GameObject[,] terrain = new GameObject[map_width, map_height];
        enemySpawnPoints.Clear();
        PlaceClusters(terrain, rock, Random.Range(2, 4), true);
        // 水也避開正中間，不然玩家一出生可能卡在水裡
        PlaceClusters(terrain, water, Random.Range(2, 4), true);

        if (mergeFloor) PlaceMergedFloor();

        // 告訴敵人哪幾格走不過去，牠們才會繞路（組員 E 的 EnemyPath）
        bool[,] blocked = new bool[map_width, map_height];
        for (int x = 0; x < map_width; x++)
        {
            for (int y = 0; y < map_height; y++)
            {
                bool isBorder = x == 0 || x == map_width - 1 || y == 0 || y == map_height - 1;
                GameObject prefab;
                blocked[x, y] = isBorder || terrain[x, y] == rock;

                if (isBorder)
                {
                    prefab = wall;
                }
                else
                {
                    prefab = terrain[x, y] ?? floor;
                }

                Vector3 position = new Vector3(startX + x, startY + y, 10f);
                if (!isBorder && terrain[x, y] == null)
                {
                    enemySpawnPoints.Add(new Vector3(position.x,position.y,0f));
                    if (mergeFloor) continue;   // 地板已經用一大塊鋪好了
                }

                Instantiate(prefab, position, Quaternion.identity, transform);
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

    void PlaceClusters(GameObject[,] terrain, GameObject prefab, int clusterCount, bool avoidOrigin = false)
    {
        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        for (int clusterIndex = 0; clusterIndex < clusterCount; clusterIndex++)
        {
            List<Vector2Int> availableCells = new List<Vector2Int>();
            for (int x = 1; x < map_width - 1; x++)
            {
                for (int y = 1; y < map_height - 1; y++)
                {
                    if (terrain[x, y] == null && (!avoidOrigin || !IsInRockFreeArea(x, y)))
                    {
                        availableCells.Add(new Vector2Int(x, y));
                    }
                }
            }

            if (availableCells.Count == 0)
            {
                break;
            }

            Vector2Int seed = availableCells[Random.Range(0, availableCells.Count)];
            terrain[seed.x, seed.y] = prefab;
            List<Vector2Int> cluster = new List<Vector2Int> { seed };
            int clusterSize = Random.Range(6, 15);

            while (cluster.Count < clusterSize)
            {
                List<Vector2Int> frontier = new List<Vector2Int>();
                foreach (Vector2Int cell in cluster)
                {
                    foreach (Vector2Int direction in directions)
                    {
                        Vector2Int neighbor = cell + direction;
                        if (neighbor.x > 0 && neighbor.x < map_width - 1
                            && neighbor.y > 0 && neighbor.y < map_height - 1
                            && terrain[neighbor.x, neighbor.y] == null
                            && (!avoidOrigin || !IsInRockFreeArea(neighbor.x, neighbor.y)))
                        {
                            frontier.Add(neighbor);
                        }
                    }

                }

                if (frontier.Count == 0)
                {
                    break;
                }

                Vector2Int next = frontier[Random.Range(0, frontier.Count)];
                terrain[next.x, next.y] = prefab;
                cluster.Add(next);
            }
        }
    }

    bool IsInRockFreeArea(int x, int y)
    {
        float worldX = x - (map_width - 1) / 2f;
        float worldY = y - (map_height - 1) / 2f;
        return Mathf.Abs(worldX) <= RockFreeRadius && Mathf.Abs(worldY) <= RockFreeRadius;
    }
}

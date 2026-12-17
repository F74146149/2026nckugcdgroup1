using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 決定一張地圖上石頭和水放在哪裡（組員 E）。RoomManager 會照著這裡的結果把格子放出來。
///
/// 每間房間隨機挑一種格局：
///   Scattered 散落的石堆和水池（地圖越大越多）
///   Pillars   一排一排的柱子，有些倒了
///   Chambers  用牆隔成好幾間，牆上有門
///   River     一條河穿過地圖
///   Courtyard 中庭：一圈有缺口的圍牆
///   Oasis     好幾個圓形水池，旁邊有石頭
///   Arena     Boss 房間：很空曠，只有幾根大柱子可以躲
///
/// 不管哪一種，最後都會檢查：從正中間（玩家出生的地方）每一塊地板都走得到，走不到的會打通或填滿。
/// </summary>
public static class RoomLayout
{
    public enum Kind { Scattered, Pillars, Chambers, River, Courtyard, Oasis, Arena }
    public enum Cell : byte { Floor, Rock, Water }

    private const int SafeRadius = 2;   // 正中間幾格以內保持空的

    private static Cell[,] map;
    private static int width;
    private static int height;

    private static int CenterX => (width - 1) / 2;
    private static int CenterY => (height - 1) / 2;

    /// <summary>隨機挑一種適合這個大小的格局。last = 上一間的格局，盡量不要連續兩間一樣</summary>
    public static Kind Pick(int mapWidth, int mapHeight, bool bossRoom, Kind? last)
    {
        if (bossRoom) return Kind.Arena;
        var choices = new List<Kind> { Kind.Scattered, Kind.River, Kind.Oasis };
        if (mapHeight >= 13) choices.Add(Kind.Pillars);
        if (mapWidth >= 22 && mapHeight >= 14) choices.Add(Kind.Chambers);
        if (mapWidth >= 24 && mapHeight >= 18) choices.Add(Kind.Courtyard);
        if (last.HasValue) choices.Remove(last.Value);
        return choices[Random.Range(0, choices.Count)];
    }

    /// <summary>做出一張地圖（最外圈是牆，這裡不管）</summary>
    public static Cell[,] Build(int mapWidth, int mapHeight, Kind kind)
    {
        width = mapWidth;
        height = mapHeight;
        map = new Cell[width, height];
        int area = (width - 2) * (height - 2);
        if (kind == Kind.Courtyard && (width < 24 || height < 18)) kind = Kind.Scattered;   // 放不下

        switch (kind)
        {
            case Kind.Pillars:
                BuildPillars();
                Clusters(Cell.Water, area / 420, 5, 12);
                break;
            case Kind.Chambers:
                BuildChambers();
                Clusters(Cell.Rock, area / 450, 2, 5);
                Clusters(Cell.Water, area / 500, 5, 10);
                break;
            case Kind.River:
                BuildRiver();
                Clusters(Cell.Rock, Mathf.Max(1, area / 170), 3, 9);
                break;
            case Kind.Courtyard:
                BuildCourtyard();
                Clusters(Cell.Rock, area / 300, 3, 7);
                Clusters(Cell.Water, area / 500, 5, 10);
                break;
            case Kind.Oasis:
                BuildPonds(Mathf.Clamp(area / 220, 1, 7));
                Clusters(Cell.Rock, Mathf.Max(1, area / 200), 2, 7);
                break;
            case Kind.Arena:
                BuildArena();
                break;
            default:
                Clusters(Cell.Rock, Mathf.Max(2, area / 160), 5, 14);
                Clusters(Cell.Water, Mathf.Max(1, area / 320), 6, 14);
                break;
        }

        ClearCenter();
        ConnectEverything();
        Cell[,] result = map;
        map = null;
        return result;
    }

    // ===== 各種格局 =====

    private static void BuildPillars()
    {
        int size = Random.value < 0.5f && width >= 24 ? 2 : 1;
        int gapX = size + Random.Range(3, 5), gapY = size + Random.Range(3, 5);
        int countX = Mathf.Max(1, (width - 4) / gapX), countY = Mathf.Max(1, (height - 4) / gapY);
        // 左右、上下置中
        int startX = (width - ((countX - 1) * gapX + size)) / 2, startY = (height - ((countY - 1) * gapY + size)) / 2;
        for (int i = 0; i < countX; i++)
            for (int j = 0; j < countY; j++)
            {
                if (Random.value < 0.14f) continue;                          // 這根不見了
                int x = startX + i * gapX, y = startY + j * gapY;
                Fill(x, y, size, size, Cell.Rock);
                if (Random.value < 0.1f) Fill(x + size, y, 2, 1, Cell.Rock);   // 倒在旁邊的
            }
    }

    private static void BuildChambers()
    {
        int columns = width >= 46 ? 3 : 2, rows = height >= 26 ? 2 : height >= 18 && Random.value < 0.5f ? 2 : 1;
        // 牆不要剛好在正中間，玩家會出生在牆裡
        var xs = new List<int>();
        for (int i = 1; i < columns; i++)
        {
            int x = Mathf.RoundToInt((float)width * i / columns) + Random.Range(-2, 3);
            if (Mathf.Abs(x - CenterX) <= SafeRadius + 1) x = CenterX + (Random.value < 0.5f ? -1 : 1) * (SafeRadius + 2 + Random.Range(0, 3));
            xs.Add(x);
        }
        var ys = new List<int>();
        for (int j = 1; j < rows; j++)
        {
            int y = Mathf.RoundToInt((float)height * j / rows) + Random.Range(-1, 2);
            if (Mathf.Abs(y - CenterY) <= SafeRadius + 1) y = CenterY + (Random.value < 0.5f ? -1 : 1) * (SafeRadius + 2 + Random.Range(0, 2));
            ys.Add(Mathf.Clamp(y, 4, height - 5));
        }
        foreach (int x in xs) Fill(x, 1, 1, height - 2, Cell.Rock);
        foreach (int y in ys) Fill(1, y, width - 2, 1, Cell.Rock);

        // 每一段牆都開一個門（3～4 格寬）
        var cutsX = new List<int>(xs) { width - 1 };
        cutsX.Insert(0, 0);
        cutsX.Sort();
        var cutsY = new List<int>(ys) { height - 1 };
        cutsY.Insert(0, 0);
        cutsY.Sort();
        foreach (int x in xs)
            for (int j = 0; j + 1 < cutsY.Count; j++) Door(x, cutsY[j] + 1, cutsY[j + 1] - 1, true);
        foreach (int y in ys)
            for (int i = 0; i + 1 < cutsX.Count; i++) Door(y, cutsX[i] + 1, cutsX[i + 1] - 1, false);
    }

    // 在牆上 from～to 這一段開門
    private static void Door(int wall, int from, int to, bool vertical)
    {
        int length = to - from + 1;
        if (length <= 0) return;
        int door = Mathf.Min(length, Random.Range(3, 5));
        int at = from + Random.Range(0, length - door + 1);
        if (vertical) Fill(wall, at, 1, door, Cell.Floor);
        else Fill(at, wall, door, 1, Cell.Floor);
        // 很長的牆再開一個
        if (length >= 16)
        {
            int other = at < from + length / 2 ? Random.Range(from + length / 2 + 1, to - door + 2) : Random.Range(from, from + length / 2 - door);
            if (vertical) Fill(wall, other, 1, door, Cell.Floor);
            else Fill(other, wall, door, 1, Cell.Floor);
        }
    }

    private static void BuildRiver()
    {
        bool vertical = width > height * 1.2f || Random.value < 0.4f;   // 河往短的方向流比較不會佔滿
        int length = vertical ? height : width, across = vertical ? width : height;
        int wide = Random.Range(2, across >= 26 ? 5 : 4);
        // 不要流過正中間
        float offset = (Random.value < 0.5f ? -1f : 1f) * Random.Range(SafeRadius + wide, Mathf.Max(SafeRadius + wide + 1f, across * 0.32f));
        float middle = across * 0.5f + offset;
        float bend = Random.Range(0.8f, 2.6f), speed = Random.Range(0.18f, 0.35f), phase = Random.value * 10f;
        for (int i = 1; i < length - 1; i++)
        {
            int at = Mathf.RoundToInt(middle + Mathf.Sin(i * speed + phase) * bend - wide * 0.5f);
            if (vertical) Fill(at, i, wide, 1, Cell.Water);
            else Fill(i, at, 1, wide, Cell.Water);
        }
        // 一、兩座橋
        int bridges = length >= 20 ? 2 : 1;
        for (int b = 0; b < bridges; b++)
        {
            int at = Mathf.RoundToInt(length * (b + Random.Range(0.3f, 0.7f)) / bridges);
            for (int i = at; i < at + 3; i++)
                for (int k = 1; k < across - 1; k++)
                {
                    int x = vertical ? k : i, y = vertical ? i : k;
                    if (Inside(x, y) && map[x, y] == Cell.Water) map[x, y] = Cell.Floor;
                }
        }
    }

    private static void BuildCourtyard()
    {
        int halfW = Mathf.Clamp(width / 4 + Random.Range(-1, 2), 6, width / 2 - 4);
        int halfH = Mathf.Clamp(height / 4 + Random.Range(0, 2), 5, height / 2 - 4);
        int x0 = CenterX - halfW, x1 = CenterX + halfW, y0 = CenterY - halfH, y1 = CenterY + halfH;
        Fill(x0, y0, x1 - x0 + 1, 1, Cell.Rock);
        Fill(x0, y1, x1 - x0 + 1, 1, Cell.Rock);
        Fill(x0, y0, 1, y1 - y0 + 1, Cell.Rock);
        Fill(x1, y0, 1, y1 - y0 + 1, Cell.Rock);
        // 四面都有門，另外再隨機塌掉幾段
        Door(y0, x0 + 1, x1 - 1, false);
        Door(y1, x0 + 1, x1 - 1, false);
        Door(x0, y0 + 1, y1 - 1, true);
        Door(x1, y0 + 1, y1 - 1, true);
        for (int i = 0; i < 2; i++)
        {
            bool top = Random.value < 0.5f;
            Fill(Random.Range(x0, x1 - 2), top ? y1 : y0, 3, 1, Cell.Floor);
        }
        // 外面的四個角落放柱子
        foreach (int x in new[] { (1 + x0) / 2, (x1 + width - 2) / 2 })
            foreach (int y in new[] { (1 + y0) / 2, (y1 + height - 2) / 2 })
                if (Random.value < 0.7f) Fill(x, y, 2, 2, Cell.Rock);
    }

    private static void BuildPonds(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float rx = Random.Range(1.6f, 3.6f), ry = Random.Range(1.4f, 2.8f);
            int cx = Random.Range(3, width - 3), cy = Random.Range(3, height - 3);
            if (Mathf.Abs(cx - CenterX) < rx + SafeRadius && Mathf.Abs(cy - CenterY) < ry + SafeRadius) continue;
            for (int x = 1; x < width - 1; x++)
                for (int y = 1; y < height - 1; y++)
                {
                    float dx = (x - cx) / rx, dy = (y - cy) / ry;
                    if (dx * dx + dy * dy <= 1f + Random.Range(-0.12f, 0.12f)) map[x, y] = Cell.Water;
                }
            // 池邊的石頭
            if (Random.value < 0.6f) Set(cx + Mathf.RoundToInt(rx) + 1, cy, Cell.Rock);
            if (Random.value < 0.6f) Set(cx - Mathf.RoundToInt(rx) - 1, cy, Cell.Rock);
        }
    }

    private static void BuildArena()
    {
        // 四根（大房間六根）2x2 的大柱子，左右對稱；旁邊留很寬，Boss 才不會卡住
        int dx = Mathf.Max(5, width / 4), dy = Mathf.Max(4, height / 4);
        int[] columns = width >= 44 ? new[] { -dx - dx / 2, 0, dx + dx / 2 } : new[] { -dx, dx };
        foreach (int cx in columns)
            foreach (int sy in new[] { -1, 1 })
                Fill(CenterX + cx, CenterY + sy * dy, 2, 2, Cell.Rock);
        // 兩個小水池在角落
        if (Random.value < 0.6f)
        {
            Fill(1, 1, 3, 2, Cell.Water);
            Fill(width - 4, height - 3, 3, 2, Cell.Water);
        }
    }

    /// <summary>隨機形狀的一團一團（石堆、水池）</summary>
    private static void Clusters(Cell cell, int count, int minSize, int maxSize)
    {
        var cluster = new List<Vector2Int>();
        for (int i = 0; i < count; i++)
        {
            int size = Random.Range(minSize, maxSize + 1);
            cluster.Clear();
            for (int attempt = 0; attempt < 30 && cluster.Count == 0; attempt++)
            {
                var seed = new Vector2Int(Random.Range(1, width - 1), Random.Range(1, height - 1));
                if (CanPlace(seed.x, seed.y)) Add(cluster, seed, cell);
            }
            // 從已經有的格子隨機往旁邊長
            for (int attempt = 0; attempt < size * 6 && cluster.Count > 0 && cluster.Count < size; attempt++)
            {
                Vector2Int from = cluster[Random.Range(0, cluster.Count)];
                int d = Random.Range(0, 4);
                var next = new Vector2Int(from.x + (d == 0 ? 1 : d == 1 ? -1 : 0), from.y + (d == 2 ? 1 : d == 3 ? -1 : 0));
                if (CanPlace(next.x, next.y)) Add(cluster, next, cell);
            }
        }
    }

    private static void Add(List<Vector2Int> cluster, Vector2Int at, Cell cell)
    {
        map[at.x, at.y] = cell;
        cluster.Add(at);
    }

    private static bool CanPlace(int x, int y)
    {
        return Inside(x, y) && map[x, y] == Cell.Floor && !NearCenter(x, y);
    }

    // ===== 收尾 =====

    private static bool Inside(int x, int y)
    {
        return x > 0 && y > 0 && x < width - 1 && y < height - 1;
    }

    private static bool NearCenter(int x, int y)
    {
        float dx = x - (width - 1) / 2f, dy = y - (height - 1) / 2f;
        return Mathf.Abs(dx) <= SafeRadius && Mathf.Abs(dy) <= SafeRadius;
    }

    private static void Set(int x, int y, Cell cell)
    {
        if (Inside(x, y)) map[x, y] = cell;
    }

    private static void Fill(int x, int y, int w, int h, Cell cell)
    {
        for (int i = x; i < x + w; i++)
            for (int j = y; j < y + h; j++) Set(i, j, cell);
    }

    // 玩家出生的地方清空（水也不要，不然一出生就變慢）
    private static void ClearCenter()
    {
        for (int x = 1; x < width - 1; x++)
            for (int y = 1; y < height - 1; y++)
                if (NearCenter(x, y)) map[x, y] = Cell.Floor;
    }

    /// <summary>從正中間開始走，走不到的小洞填成石頭、大塊的就打一條通道過去</summary>
    private static void ConnectEverything()
    {
        for (int guard = 0; guard < 60; guard++)
        {
            bool[,] reached = Flood(CenterX, CenterY, out _);
            bool found = false;
            for (int x = 1; x < width - 1 && !found; x++)
                for (int y = 1; y < height - 1 && !found; y++)
                {
                    if (reached[x, y] || map[x, y] == Cell.Rock) continue;
                    found = true;
                    bool[,] pocket = Flood(x, y, out int size);
                    if (size <= 8)
                    {
                        for (int i = 1; i < width - 1; i++)
                            for (int j = 1; j < height - 1; j++)
                                if (pocket[i, j]) map[i, j] = Cell.Rock;
                    }
                    else Dig(x, y, reached);
                }
            if (!found) return;
        }
    }

    // 從 (x, y) 往中間挖一條 2 格寬的路，挖到本來就走得到的地方為止
    private static void Dig(int x, int y, bool[,] reached)
    {
        while (x != CenterX || y != CenterY)
        {
            if (Mathf.Abs(x - CenterX) > Mathf.Abs(y - CenterY)) x += x < CenterX ? 1 : -1;
            else y += y < CenterY ? 1 : -1;
            if (reached[x, y]) return;
            if (map[x, y] == Cell.Rock) map[x, y] = Cell.Floor;
            if (Inside(x + 1, y) && map[x + 1, y] == Cell.Rock) map[x + 1, y] = Cell.Floor;
            if (Inside(x, y + 1) && map[x, y + 1] == Cell.Rock) map[x, y + 1] = Cell.Floor;
        }
    }

    /// <summary>從一格開始，上下左右走得到的所有格子</summary>
    private static bool[,] Flood(int startX, int startY, out int size)
    {
        var seen = new bool[width, height];
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(new Vector2Int(startX, startY));
        seen[startX, startY] = true;
        size = 0;
        while (queue.Count > 0)
        {
            Vector2Int at = queue.Dequeue();
            size++;
            for (int d = 0; d < 4; d++)
            {
                int x = at.x + (d == 0 ? 1 : d == 1 ? -1 : 0), y = at.y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (!Inside(x, y) || seen[x, y] || map[x, y] == Cell.Rock) continue;
                seen[x, y] = true;
                queue.Enqueue(new Vector2Int(x, y));
            }
        }
        return seen;
    }
}

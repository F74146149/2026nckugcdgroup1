using UnityEngine;

/// <summary>
/// 讓敵人繞過石頭走到玩家身邊（組員 E）。
///
/// RoomManager 生成地圖時，把哪幾格是牆壁或石頭記在這裡。敵人要走的時候問 Next()「下一步往哪裡走」：
///   1. 中間沒有石頭 → 直接朝玩家走（跟以前一樣）
///   2. 被擋住 → 從玩家那一格往外一圈一圈數「走到玩家要幾步」，敵人往數字小的格子走，就會繞過去
/// 玩家換格子時才重新數一次，所有敵人共用同一份，所以敵人再多也不會變慢。
/// 水可以走（只是變慢），所以不算障礙物。沒有地圖的場景就是直直走。
/// </summary>
public static class EnemyPath
{
    private const float Margin = 0.02f;      // 跟石頭留一點點距離，才不會磨到邊邊卡住
    private const int LookAhead = 14;        // 最多往前看幾格，挑最遠又走得到的那一格，走起來才不會一格一格轉彎

    private static bool[] blocked;
    private static int width, height;
    private static Vector2 origin;           // 左下角那一格的中心

    private static readonly Field small = new Field(0);   // 一般敵人：比一格小，一格寬的縫也過得去
    private static readonly Field big = new Field(1);     // Boss：比一格大，旁邊那一圈也要是空的

    private static readonly int[] StepX = { 1, -1, 0, 0 };
    private static readonly int[] StepY = { 0, 0, 1, -1 };

    /// <summary>從玩家那一格開始，走到每一格要幾步（-1 = 走不到）</summary>
    private class Field
    {
        public readonly int room;            // 旁邊要空幾格才放得下身體
        public int[] steps;
        public int target = -1;
        public int[] queue;
        public Field(int room) { this.room = room; }
    }

    public static bool HasMap => blocked != null;

    /// <summary>記下地圖：isBlocked[x, y] = 這一格是牆壁或石頭。bottomLeft = 左下角那一格中心的位置</summary>
    public static void SetMap(bool[,] isBlocked, Vector2 bottomLeft)
    {
        width = isBlocked.GetLength(0);
        height = isBlocked.GetLength(1);
        origin = bottomLeft;
        blocked = new bool[width * height];
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                blocked[y * width + x] = isBlocked[x, y];
        foreach (Field f in new[] { small, big })
        {
            f.steps = new int[blocked.Length];
            f.queue = new int[blocked.Length];
            f.target = -1;
        }
    }

    // 編輯器按 Play 不會清掉 static 變數，所以自己清
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearMap()
    {
        blocked = null;
    }

    /// <summary>身體一半寬（碰撞箱比較長的那一邊）</summary>
    public static float HalfSize(Component body)
    {
        Collider2D box = body.GetComponent<Collider2D>();
        return box != null ? Mathf.Max(box.bounds.extents.x, box.bounds.extents.y) : 0.4f;
    }

    /// <summary>從 from 走到玩家（target），下一步要朝哪個點走</summary>
    public static Vector2 Next(Vector2 from, Vector2 target, float halfSize)
    {
        if (blocked == null) return target;

        if (CanTouch(from, target, halfSize)) return target;

        int cell = CellAt(from), goal = CellAt(target);
        if (cell < 0 || goal < 0 || cell == goal) return target;

        Field field = halfSize <= 0.5f ? small : big;
        if (field.target != goal) CountSteps(field, goal);

        // 不在格子正中間時，這一格可能放不下身體（Boss 貼著石頭走）：改從旁邊走得過去的格子開始看
        if (field.steps[cell] < 0 || !IsClear(from, Center(cell), halfSize)) cell = BestNearby(field, cell, from, halfSize);
        if (cell < 0) return target;

        Vector2 best = Center(cell);         // 連下一格都被角落擋住時，先回到自己這一格的中間
        for (int i = 0; i < LookAhead && field.steps[cell] > 0; i++)
        {
            cell = Downhill(field, cell);
            Vector2 point = Center(cell);
            if (IsClear(from, point, halfSize)) best = point;
        }
        return best;
    }

    /// <summary>
    /// 從 from 直直走過去碰得到玩家嗎。兩個人碰到就算走到了，
    /// 所以最後那一小段不用檢查（玩家比較小，可以貼在石頭旁邊）
    /// </summary>
    public static bool CanTouch(Vector2 from, Vector2 target, float halfSize)
    {
        Vector2 to = target - from;
        float distance = to.magnitude, touch = halfSize + 0.3f;
        return distance <= touch || IsClear(from, target - to * (touch / distance), halfSize);
    }

    /// <summary>這個位置放得下嗎（在地圖裡面，而且沒有碰到牆壁、石頭）</summary>
    public static bool IsFree(Vector2 position, float halfSize)
    {
        if (blocked == null) return true;
        if (CellAt(position) < 0) return false;
        float reach = 0.5f + halfSize;
        int x0 = Mathf.CeilToInt(position.x - origin.x - reach), x1 = Mathf.FloorToInt(position.x - origin.x + reach);
        int y0 = Mathf.CeilToInt(position.y - origin.y - reach), y1 = Mathf.FloorToInt(position.y - origin.y + reach);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (x < 0 || y < 0 || x >= width || y >= height || blocked[y * width + x]) return false;
        return true;
    }

    /// <summary>從 from 直直走到 to，身體（或子彈）會不會撞到牆壁、石頭</summary>
    public static bool IsClear(Vector2 from, Vector2 to, float halfSize)
    {
        if (blocked == null) return true;

        float reach = 0.5f + halfSize + Margin;
        int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(from.x, to.x) - origin.x - reach));
        int x1 = Mathf.Min(width - 1, Mathf.FloorToInt(Mathf.Max(from.x, to.x) - origin.x + reach));
        int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(from.y, to.y) - origin.y - reach));
        int y1 = Mathf.Min(height - 1, Mathf.FloorToInt(Mathf.Max(from.y, to.y) - origin.y + reach));

        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (blocked[y * width + x] && Hits(from - origin - new Vector2(x, y), to - from, reach)) return false;
        return true;
    }

    // 從 start 移動 move，會不會碰到中心在原點、一半寬 reach 的方塊
    private static bool Hits(Vector2 start, Vector2 move, float reach)
    {
        // 已經貼著這塊石頭了：往石頭裡面走才算撞到，沿著邊走或離開都可以
        reach = Mathf.Min(reach, Mathf.Max(Mathf.Abs(start.x), Mathf.Abs(start.y)) - 0.0001f);

        float enter = 0f, leave = 1f;
        return Overlap(start.x, move.x, reach, ref enter, ref leave) && Overlap(start.y, move.y, reach, ref enter, ref leave);
    }

    private static bool Overlap(float start, float move, float reach, ref float enter, ref float leave)
    {
        if (Mathf.Abs(move) < 1e-6f) return Mathf.Abs(start) < reach;
        float a = (-reach - start) / move, b = (reach - start) / move;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        leave = Mathf.Min(leave, Mathf.Max(a, b));
        return enter < leave;
    }

    private static void CountSteps(Field field, int goal)
    {
        field.target = goal;
        for (int i = 0; i < field.steps.Length; i++) field.steps[i] = -1;

        int head = 0, tail = 0, gx = goal % width, gy = goal / width;
        field.steps[goal] = 0;
        field.queue[tail++] = goal;
        while (head < tail)
        {
            int cell = field.queue[head++], x = cell % width, y = cell / width;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + StepX[d], ny = y + StepY[d];
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                int next = ny * width + nx;
                if (field.steps[next] >= 0 || blocked[next]) continue;
                // 玩家站在石頭旁邊時，Boss 不用擠到同一格，走到旁邊就打得到
                bool nextToPlayer = Mathf.Abs(nx - gx) <= field.room && Mathf.Abs(ny - gy) <= field.room;
                if (!nextToPlayer && !Fits(nx, ny, field.room)) continue;
                field.steps[next] = field.steps[cell] + 1;
                field.queue[tail++] = next;
            }
        }
    }

    private static bool Fits(int x, int y, int room)
    {
        for (int dy = -room; dy <= room; dy++)
            for (int dx = -room; dx <= room; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height || blocked[ny * width + nx]) return false;
            }
        return true;
    }

    private static int Downhill(Field field, int cell)
    {
        int x = cell % width, y = cell / width;
        for (int d = 0; d < 4; d++)
        {
            int nx = x + StepX[d], ny = y + StepY[d];
            if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
            int next = ny * width + nx;
            if (field.steps[next] == field.steps[cell] - 1) return next;
        }
        return cell;
    }

    // 附近直直走得到的格子裡，離玩家最近的那一格
    private static int BestNearby(Field field, int cell, Vector2 from, float halfSize)
    {
        int best = -1, cx = cell % width, cy = cell / width;
        for (int y = Mathf.Max(0, cy - 2); y <= Mathf.Min(height - 1, cy + 2); y++)
            for (int x = Mathf.Max(0, cx - 2); x <= Mathf.Min(width - 1, cx + 2); x++)
            {
                int i = y * width + x;
                if (field.steps[i] < 0 || (best >= 0 && field.steps[i] >= field.steps[best])) continue;
                if (IsClear(from, Center(i), halfSize)) best = i;
            }
        return best;
    }

    private static int CellAt(Vector2 position)
    {
        int x = Mathf.RoundToInt(position.x - origin.x), y = Mathf.RoundToInt(position.y - origin.y);
        return x < 0 || y < 0 || x >= width || y >= height ? -1 : y * width + x;
    }

    private static Vector2 Center(int cell) => origin + new Vector2(cell % width, cell / width);
}

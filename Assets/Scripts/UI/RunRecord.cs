using UnityEngine;

/// <summary>
/// 輪迴紀錄（存在玩家電腦上，關掉遊戲也不會消失）。
/// README：「記錄玩家成功通關的輪迴次數」。
/// </summary>
public static class RunRecord
{
    private const string DeathsKey = "RunRecord.Deaths";
    private const string ClearsKey = "RunRecord.Clears";
    private const string BestRoomKey = "RunRecord.BestRoom";

    /// <summary>無限關卡：最遠打到第幾間（最高紀錄）</summary>
    public static int BestRoom => PlayerPrefs.GetInt(BestRoomKey, 0);

    /// <summary>這一輪打到第幾間</summary>
    public static int CurrentRoom { get; private set; }

    /// <summary>進到新房間時呼叫（GameManager 會呼叫），破紀錄就存起來</summary>
    public static void ReportRoomReached(int room)
    {
        CurrentRoom = room;
        if (room > BestRoom)
        {
            PlayerPrefs.SetInt(BestRoomKey, room);
            PlayerPrefs.Save();
        }
    }

    /// <summary>死亡次數（失敗的輪迴）</summary>
    public static int Deaths => PlayerPrefs.GetInt(DeathsKey, 0);

    /// <summary>通關次數</summary>
    public static int Clears => PlayerPrefs.GetInt(ClearsKey, 0);

    /// <summary>總共輪迴幾次</summary>
    public static int TotalRuns => Deaths + Clears;

    public static void RecordDeath()
    {
        PlayerPrefs.SetInt(DeathsKey, Deaths + 1);
        PlayerPrefs.Save();
    }

    public static void RecordClear()
    {
        PlayerPrefs.SetInt(ClearsKey, Clears + 1);
        PlayerPrefs.Save();
    }

    /// <summary>清除所有紀錄（測試用）</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(DeathsKey);
        PlayerPrefs.DeleteKey(ClearsKey);
        PlayerPrefs.DeleteKey(BestRoomKey);
        PlayerPrefs.Save();
    }
}

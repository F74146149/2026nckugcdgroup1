#if UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AOT;
using UnityEditor;

/// <summary>
/// 修正「在編輯器裡快速轉滑鼠，遊戲會很卡」（組員 E）。只影響 Windows 的 Unity 編輯器，輸出的遊戲本來就不會卡。
///
/// 原因：電競滑鼠每秒會回報幾千次，Unity 編輯器每一次都要處理，而且處理完以前不畫下一張，
/// 所以一卡就是 0.1 秒。螢幕每秒也才更新 60～240 次，根本用不到那麼多次。
///
/// 作法：按 Play 的期間，「滑鼠移動」每 4 毫秒最多收一次（每秒 250 次），多的請 Windows 直接丟掉。
/// 滑鼠按鍵、滾輪、鍵盤都不受影響，離開 Play 就恢復原狀。
/// 想關掉：上方選單 Tools → 組員E → 快速滑鼠修正。
/// </summary>
[InitializeOnLoad]
public static class FastMouseFix
{
    private const string MenuPath = "Tools/組員E/快速滑鼠修正（編輯器轉視角會卡時打勾）";
    private const string PrefKey = "GroupE.FastMouseFix";
    private const double MinGapMs = 4.0;

    private const int WH_MOUSE = 7;
    private const int HC_ACTION = 0;
    private const int WM_MOUSEMOVE = 0x0200;

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

    private static readonly HookProc proc = OnMouse;   // 要一直留著，不能被回收
    private static IntPtr hook = IntPtr.Zero;
    private static long lastMove;

    /// <summary>丟掉、收下幾次滑鼠移動（測試用）</summary>
    public static long Dropped { get; private set; }
    public static long Kept { get; private set; }
    public static bool Running => hook != IntPtr.Zero;

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    static FastMouseFix()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && Enabled) Install();
            if (state == PlayModeStateChange.ExitingPlayMode) Remove();
        };
        // 重新編譯、關掉 Unity 之前一定要拿掉
        AssemblyReloadEvents.beforeAssemblyReload += Remove;
        EditorApplication.quitting += Remove;
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Enabled = !Enabled;
        if (!Enabled) Remove();
        else if (EditorApplication.isPlaying) Install();
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleCheck()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    public static void Install()
    {
        if (hook != IntPtr.Zero || UnityEngine.Application.isBatchMode) return;
        // 只掛在 Unity 自己的主執行緒上，不會影響其他程式
        hook = SetWindowsHookEx(WH_MOUSE, proc, IntPtr.Zero, GetCurrentThreadId());
    }

    public static void Remove()
    {
        if (hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    // Unity 每拿到一則滑鼠訊息之前都會先經過這裡，回傳 1 = 丟掉這一則
    [MonoPInvokeCallback(typeof(HookProc))]
    private static IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code == HC_ACTION && (int)wParam == WM_MOUSEMOVE)
        {
            long now = Stopwatch.GetTimestamp();
            if ((now - lastMove) * 1000.0 / Stopwatch.Frequency < MinGapMs)
            {
                Dropped++;
                return (IntPtr)1;
            }
            lastMove = now;
            Kept++;
        }
        return CallNextHookEx(hook, code, wParam, lParam);
    }
}
#endif

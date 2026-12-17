using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 武器的終極進化（組員 E）：在商店花 1000 金幣進化「手上的武器」，之後拿著它按 R 就能放大招。
///
/// 進化是跟著武器種類走：進化了劍，換成斧頭再換回劍，劍還是進化過的。
/// 死掉、重新開始（RunReset）會全部重置。
///
///   WeaponEvolution.IsEvolved(武器)   // 進化了沒
///   WeaponEvolution.TryBuy(武器)      // 花錢進化，成功回傳 true
/// </summary>
public static class WeaponEvolution
{
    /// <summary>進化要多少金幣（不會跟著房間變貴）</summary>
    public const int Price = 1000;

    private static readonly HashSet<WeaponData> evolved = new HashSet<WeaponData>();

    /// <summary>有武器進化、或全部重置時觸發</summary>
    public static event Action OnChanged;

    public static bool CanEvolve(WeaponData weapon)
    {
        return weapon != null && weapon.Ultimate != WeaponUltimate.None && !IsEvolved(weapon);
    }

    public static bool IsEvolved(WeaponData weapon)
    {
        return weapon != null && evolved.Contains(weapon);
    }

    /// <summary>花錢進化</summary>
    public static bool TryBuy(WeaponData weapon)
    {
        if (!CanEvolve(weapon)) return false;
        if (CurrencyManager.Instance == null || !CurrencyManager.Instance.TrySpendGold(Price)) return false;
        Evolve(weapon);
        return true;
    }

    /// <summary>直接進化，不用錢（測試用）</summary>
    public static void Evolve(WeaponData weapon)
    {
        if (weapon == null || !evolved.Add(weapon)) return;
        OnChanged?.Invoke();
    }

    /// <summary>全部重置（新的一局）</summary>
    public static void ResetAll()
    {
        if (evolved.Count == 0) return;
        evolved.Clear();
        OnChanged?.Invoke();
    }

    // Unity 編輯器按 Play 時不一定會清掉 static，自己清
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        evolved.Clear();
        OnChanged = null;
    }

    // ===== 每一招的名字、說明、顏色（目前字型只支援英文）=====

    public static string NameOf(WeaponUltimate ultimate)
    {
        switch (ultimate)
        {
            case WeaponUltimate.BladesOfRa: return "BLADES OF RA";
            case WeaponUltimate.TombBreaker: return "TOMB BREAKER";
            case WeaponUltimate.AnubisExecution: return "ANUBIS EXECUTION";
            case WeaponUltimate.WingsOfHorus: return "WINGS OF HORUS";
            case WeaponUltimate.RainOfNeith: return "RAIN OF NEITH";
            case WeaponUltimate.WadjetsFang: return "WADJET'S FANG";
            case WeaponUltimate.FallingSun: return "FALLING SUN";
            default: return "";
        }
    }

    public static string DescriptionOf(WeaponUltimate ultimate)
    {
        switch (ultimate)
        {
            case WeaponUltimate.BladesOfRa: return "Blades of light rain down on every enemy around you";
            case WeaponUltimate.TombBreaker: return "Leap up and shatter the ground around you";
            case WeaponUltimate.AnubisExecution: return "Vanish and cut one enemy to pieces";
            case WeaponUltimate.WingsOfHorus: return "Bring down a giant blade of light in front of you";
            case WeaponUltimate.RainOfNeith: return "Hundreds of arrows fall at the cursor";
            case WeaponUltimate.WadjetsFang: return "A venom beam that follows your aim";
            case WeaponUltimate.FallingSun: return "Drop the sun at the cursor";
            default: return "";
        }
    }

    /// <summary>範圍型還是單體型</summary>
    public static string KindOf(WeaponUltimate ultimate)
    {
        switch (ultimate)
        {
            case WeaponUltimate.AnubisExecution: return "SINGLE TARGET";
            case WeaponUltimate.WingsOfHorus:
            case WeaponUltimate.WadjetsFang: return "HIGH DAMAGE LINE";
            default: return "HUGE AREA";
        }
    }

    public static Color ColorOf(WeaponUltimate ultimate)
    {
        switch (ultimate)
        {
            case WeaponUltimate.BladesOfRa: return new Color(1f, 0.74f, 0.22f);
            case WeaponUltimate.TombBreaker: return new Color(1f, 0.32f, 0.12f);
            case WeaponUltimate.AnubisExecution: return new Color(0.66f, 0.3f, 1f);
            case WeaponUltimate.WingsOfHorus: return new Color(0.3f, 0.6f, 1f);
            case WeaponUltimate.RainOfNeith: return new Color(0.25f, 1f, 0.7f);
            case WeaponUltimate.WadjetsFang: return new Color(0.62f, 1f, 0.2f);
            case WeaponUltimate.FallingSun: return new Color(1f, 0.5f, 0.12f);
            default: return Color.white;
        }
    }
}

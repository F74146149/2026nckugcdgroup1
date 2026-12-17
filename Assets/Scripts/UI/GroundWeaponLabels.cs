using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 地上武器的名字（組員 E）：玩家走近時顯示武器名稱，可以撿的那一把顯示「[F] Bow」。
/// </summary>
public class GroundWeaponLabels : MonoBehaviour
{
    private const float ShowDistance = 5f;
    private static readonly Color Near = new Color(1f, 0.85f, 0.4f);
    private static readonly Color Far = new Color(0.9f, 0.88f, 0.82f, 0.75f);

    private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
    private readonly List<string> shown = new List<string>();
    private PlayerWeaponPickup pickup;

    /// <summary>某把地上武器現在顯示什麼字（測試用）</summary>
    public string LabelFor(GroundWeapon weapon)
    {
        foreach (TextMeshPro label in labels)
        {
            if (label != null && label.gameObject.activeSelf && Vector2.Distance(label.transform.position, weapon.transform.position) < 1f) return label.text;
        }
        return "";
    }

    private void LateUpdate()
    {
        if (pickup == null) pickup = FindFirstObjectByType<PlayerWeaponPickup>();
        int used = 0;
        if (pickup != null)
        {
            foreach (GroundWeapon weapon in GroundWeapon.All)
            {
                if (weapon == null || weapon.WeaponData == null) continue;
                if (Vector2.Distance(weapon.transform.position, pickup.transform.position) > ShowDistance) continue;

                bool canPick = weapon == pickup.NearbyWeapon;
                if (used >= labels.Count)
                {
                    labels.Add(FloatingText.WorldText(new GameObject("WeaponLabel"), "", 3f, Far));
                    shown.Add("");
                }
                string weaponName = weapon.WeaponData.WeaponName + (WeaponEvolution.IsEvolved(weapon.WeaponData) ? " *EVOLVED*" : "");
                string text = canPick ? "[F] " + weaponName : weaponName;
                if (shown[used] != text)
                {
                    shown[used] = text;
                    labels[used].text = text;
                    labels[used].color = canPick ? Near : Far;
                    labels[used].fontSize = canPick ? 3.8f : 2.8f;
                }
                labels[used].transform.position = weapon.transform.position + Vector3.up * 0.9f;
                if (!labels[used].gameObject.activeSelf) labels[used].gameObject.SetActive(true);
                used++;
            }
        }
        for (int i = used; i < labels.Count; i++)
        {
            if (labels[i].gameObject.activeSelf) labels[i].gameObject.SetActive(false);
        }
    }
}

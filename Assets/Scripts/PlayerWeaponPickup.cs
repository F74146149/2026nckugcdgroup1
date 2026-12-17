using System;
using UnityEngine;

/// <summary>
/// 走到地上的武器旁邊按 F 交換武器。
///
/// 只看「玩家本人」離武器多遠，最近的那一把就是會撿到的那一把。
/// （以前用碰撞判斷，玩家手上的劍也算在內：一轉滑鼠，劍掃過武器就會一直進出範圍，
///   可以撿的武器會亂跳，Console 也會狂印訊息，遊戲就變卡了。）
/// </summary>
public class PlayerWeaponPickup : MonoBehaviour
{
    private WeaponManager weaponManager;
    private GroundWeapon nearbyWeapon;

    [Header("Pickup Settings")]
    [Tooltip("離武器多近可以撿（Unity 單位）")]
    [Min(0.1f)] [SerializeField] private float pickupDistance = 1.6f;

    [Header("Drop Settings")]
    [SerializeField] private GameObject groundWeaponPrefab;
    [SerializeField] private Transform dropPoint;

    /// <summary>現在按 F 會撿到的武器（附近沒有就是 null）</summary>
    public GroundWeapon NearbyWeapon => nearbyWeapon;

    /// <summary>撿起武器時觸發</summary>
    public event Action<WeaponData> OnPickedUp;

    private void Awake()
    {
        weaponManager = GetComponent<WeaponManager>();
    }

    void Update()
    {
        nearbyWeapon = FindNearest();

        if (Time.timeScale > 0f && Input.GetKeyDown(KeyCode.F) && nearbyWeapon != null && !UltimateController.IsBusy)
        {
            PickupWeapon();
        }
    }

    private GroundWeapon FindNearest()
    {
        GroundWeapon best = null;
        float bestDistance = pickupDistance;
        foreach (GroundWeapon weapon in GroundWeapon.All)
        {
            if (weapon == null || weapon.WeaponData == null) continue;
            float distance = Vector2.Distance(weapon.transform.position, transform.position);
            if (distance > bestDistance) continue;
            bestDistance = distance;
            best = weapon;
        }
        return best;
    }

    private void PickupWeapon()
    {
        if (nearbyWeapon == null) return;

        WeaponData newWeapon = nearbyWeapon.WeaponData;
        WeaponData oldWeapon = weaponManager.CurrentWeaponData;

        if (newWeapon == null)
        {
            Debug.LogError("地面武器沒有設定 WeaponData！");
            return;
        }

        if (newWeapon == oldWeapon)
        {
            Debug.Log("已經裝備這把武器！");
            return;
        }

        // 先生成原本的武器
        DropWeapon(oldWeapon);

        // 裝備新武器
        weaponManager.EquipWeapon(newWeapon);

        // 移除原本被拾取的地面物件
        Destroy(nearbyWeapon.gameObject);

        nearbyWeapon = null;
        Sfx.Play("pickup");
        OnPickedUp?.Invoke(newWeapon);
    }

    private void DropWeapon(WeaponData weaponData)
    {
        GameObject newObject = Instantiate(
        groundWeaponPrefab,
        dropPoint.position,
        Quaternion.identity);

        // 放到 WeaponDropper 底下，換房間時會跟其他沒撿的武器一起清掉
        if (WeaponDropper.Instance != null) newObject.transform.SetParent(WeaponDropper.Instance.transform);

        GroundWeapon groundWeapon = newObject.GetComponent<GroundWeapon>();

        if (groundWeapon == null)
        {
            Debug.LogError("Prefab 找不到 GroundWeapon！");
            Destroy(newObject);
            return;
        }

        groundWeapon.Initialize(weaponData);
    }
}

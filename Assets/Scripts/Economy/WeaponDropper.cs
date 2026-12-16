using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 小怪死掉時有機率掉一把武器（組員 E）。
/// 掉在小怪死掉的地方，玩家走過去按 F 撿起來（用戰鬥組原本的 PlayerWeaponPickup）。
///
///   - 從 Drop Pool 隨機挑一把，不會掉玩家手上正在用的那把
///   - Boss 不掉（打倒 Boss 會進商店或勝利）
///   - 換房間時，地上沒撿的武器會清掉
///
/// EnemyController 死掉時會呼叫 WeaponDropper.Instance.OnEnemyKilled(this)。
/// </summary>
public class WeaponDropper : MonoBehaviour
{
    public static WeaponDropper Instance { get; private set; }

    [Tooltip("可能掉落的武器")]
    [SerializeField] private List<WeaponData> dropPool = new List<WeaponData>();
    [Tooltip("每隻小怪死掉時掉武器的機率（0.1 = 10%）")]
    [Range(0f, 1f)] [SerializeField] private float dropChance = 0.1f;
    [Tooltip("地上的武器 Prefab（要有 GroundWeapon）")]
    [SerializeField] private GameObject groundWeaponPrefab;
    [Tooltip("不掉玩家手上正在用的那把")]
    [SerializeField] private bool skipEquipped = true;
    [Tooltip("換房間時清掉地上沒撿的武器")]
    [SerializeField] private bool clearOnNewRoom = true;

    public float DropChance
    {
        get => dropChance;
        set => dropChance = Mathf.Clamp01(value);
    }

    /// <summary>地上現在有幾把掉落的武器</summary>
    public int DropsOnGround => transform.childCount;
    public GroundWeapon LastDrop { get; private set; }
    public IReadOnlyList<WeaponData> DropPool => dropPool;

    private WeaponManager playerWeapons;
    private GameManager game;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        game = FindFirstObjectByType<GameManager>();
        if (game != null) game.OnRoomStarted += HandleRoomStarted;

        int empty = dropPool.FindAll(w => w == null).Count;
        if (empty > 0)
            Debug.LogWarning("WeaponDropper：Drop Pool 有 " + empty + " 格是空的，那幾把武器不會掉", this);
    }

    private void OnDestroy()
    {
        if (game != null) game.OnRoomStarted -= HandleRoomStarted;
        if (Instance == this) Instance = null;
    }

    /// <summary>小怪死掉時呼叫：擲骰決定要不要掉武器</summary>
    public void OnEnemyKilled(EnemyController enemy)
    {
        if (enemy == null) return;
        if (enemy.GetComponent<BossHealthBar>() != null) return;   // Boss 不掉
        if (Random.value >= dropChance) return;
        Drop(enemy.transform.position);
    }

    /// <summary>在指定位置掉一把隨機武器</summary>
    public GroundWeapon Drop(Vector3 position)
    {
        if (groundWeaponPrefab == null)
        {
            Debug.LogWarning("WeaponDropper：沒有設定 Ground Weapon Prefab", this);
            return null;
        }

        WeaponData weapon = PickWeapon();
        if (weapon == null) return null;

        position.z = 0f;
        GameObject go = Instantiate(groundWeaponPrefab, position, Quaternion.identity, transform);
        GroundWeapon ground = go.GetComponent<GroundWeapon>();
        if (ground != null) ground.Initialize(weapon);
        LastDrop = ground;
        Debug.Log("掉落武器：" + weapon.WeaponName);
        return ground;
    }

    private WeaponData PickWeapon()
    {
        if (playerWeapons == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) playerWeapons = player.GetComponent<WeaponManager>();
        }
        WeaponData equipped = playerWeapons != null ? playerWeapons.CurrentWeaponData : null;

        var choices = new List<WeaponData>();
        foreach (WeaponData w in dropPool)
        {
            if (w == null) continue;
            if (skipEquipped && w == equipped) continue;
            choices.Add(w);
        }
        return choices.Count > 0 ? choices[Random.Range(0, choices.Count)] : null;
    }

    private void HandleRoomStarted(int room, int total)
    {
        if (!clearOnNewRoom) return;
        foreach (Transform child in transform) Destroy(child.gameObject);
    }
}

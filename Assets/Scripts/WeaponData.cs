using UnityEngine;

[System.Serializable]
public class AttackData
{
    public float damage;
    public float duration;
    public float startAngle;
    public float endAngle;
}

/// <summary>武器的攻擊方式（README 的武器種類）</summary>
public enum WeaponAttackType
{
    Swing,        // 揮砍：刀、重型刀、快速刀（點一下揮一刀，可以連擊）
    ChargeSwing,  // 蓄力揮砍：蓄力刀（按住蓄力，放開揮一刀，蓄越久越痛）
    ChargeShot,   // 蓄力射擊：弓（按住拉弓，放開射箭，蓄力不夠射不出去）
    Shot,         // 直接射擊：弩（點一下就射）
    Cast,         // 指定施放：法器（在滑鼠的位置放法陣，一下子後爆炸）
}

[CreateAssetMenu(fileName ="New Weapon", menuName = "Weapon/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("WeaponInformation")]
    [SerializeField]private string weaponName;
    [SerializeField]private Sprite weaponSprite;

    [Header("Attack type")]
    [Tooltip("Swing = 揮砍、ChargeSwing = 蓄力揮砍、ChargeShot = 弓、Shot = 弩、Cast = 法器")]
    [SerializeField] private WeaponAttackType attackType = WeaponAttackType.Swing;

    [Header("combo Setting（Swing / ChargeSwing 用）")]
    [SerializeField]private AttackData[] comboAttacks;
    [SerializeField]private float comboResetDuration = 0.5f;
    [SerializeField] private float comboInputWindow = 0.15f;

    [Header("Size")]
    [Tooltip("武器在畫面上的長度（Unity 單位）。圖片會縮放成這個長度，攻擊範圍就是圖片的形狀")]
    [Min(0.1f)] [SerializeField] private float weaponLength = 2f;

    [Header("Charge（ChargeSwing / ChargeShot 用）")]
    [Tooltip("按住幾秒蓄滿")]
    [Min(0.05f)] [SerializeField] private float chargeTime = 0.8f;
    [Tooltip("蓄滿時傷害是幾倍")]
    [Min(1f)] [SerializeField] private float maxChargeMultiplier = 2.5f;
    [Tooltip("弓：至少要蓄到幾成才射得出去（0.25 = 25%）")]
    [Range(0f, 1f)] [SerializeField] private float minCharge = 0.25f;

    [Header("Projectile（ChargeShot / Shot 用）")]
    [SerializeField] private float projectileDamage = 20f;
    [SerializeField] private float projectileSpeed = 14f;
    [Tooltip("兩發之間至少隔幾秒")]
    [Min(0f)] [SerializeField] private float fireCooldown = 0.5f;
    [SerializeField] private Color projectileColor = Color.white;

    [Header("Cast（法器用）")]
    [Tooltip("法陣最遠可以放多遠")]
    [SerializeField] private float castRange = 6f;
    [Tooltip("法陣爆炸的半徑")]
    [SerializeField] private float castRadius = 1.5f;
    [Tooltip("放下法陣後幾秒爆炸")]
    [SerializeField] private float castDelay = 0.5f;
    [SerializeField] private float castDamage = 40f;
    [Min(0f)] [SerializeField] private float castCooldown = 1.2f;
    [SerializeField] private Color castColor = new Color(0.55f, 0.35f, 1f);

    public string WeaponName => weaponName;
    public float WeaponLength => weaponLength;
    public Sprite WeaponSprite => weaponSprite;
    public float ComboInputWindow => comboInputWindow;
    public AttackData[] ComboAttacks => comboAttacks;

    public float ComboResetDuration => comboResetDuration;

    public WeaponAttackType AttackType => attackType;
    public float ChargeTime => chargeTime;
    public float MaxChargeMultiplier => maxChargeMultiplier;
    public float MinCharge => minCharge;
    public float ProjectileDamage => projectileDamage;
    public float ProjectileSpeed => projectileSpeed;
    public float FireCooldown => fireCooldown;
    public Color ProjectileColor => projectileColor;
    public float CastRange => castRange;
    public float CastRadius => castRadius;
    public float CastDelay => castDelay;
    public float CastDamage => castDamage;
    public float CastCooldown => castCooldown;
    public Color CastColor => castColor;

    /// <summary>近戰（揮劍）類的武器</summary>
    public bool IsMelee => attackType == WeaponAttackType.Swing || attackType == WeaponAttackType.ChargeSwing;
}

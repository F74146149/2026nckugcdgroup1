using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(EnemyController))]
public class BossHealthBar : MonoBehaviour
{
    [SerializeField] private Slider healthBar;

    private EnemyController enemy;

    private void Start()
    {
        enemy = GetComponent<EnemyController>();

        // Inspector 的連結不見時（例如合併場景後），自己找 Boss 底下的 Slider
        if (healthBar == null) healthBar = GetComponentInChildren<Slider>(true);
        if (healthBar == null)
        {
            Debug.LogWarning("BossHealthBar：找不到血條 Slider", this);
            enabled = false;
            return;
        }

        healthBar.minValue = 0f;
        healthBar.maxValue = enemy.currentHealth;
        healthBar.value = enemy.currentHealth;
    }

    private void LateUpdate()
    {
        if (healthBar != null && enemy != null) healthBar.value = enemy.currentHealth;
    }
}

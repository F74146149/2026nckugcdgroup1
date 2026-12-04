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
        healthBar.minValue = 0f;
        healthBar.maxValue = enemy.currentHealth;
        healthBar.value = enemy.currentHealth;
    }

    private void LateUpdate()
    {
        healthBar.value = enemy.currentHealth;
    }
}
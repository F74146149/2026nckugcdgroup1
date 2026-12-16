using Unity.VisualScripting;
using UnityEngine;

public class GunContorller : MonoBehaviour
{
    private Camera mainCamera;
    [SerializeField]private Transform firePoint;
    [SerializeField]private GameObject projectilePrefab;
    private SkillController skillController;
    public float ProjectileSpeed = 12f;

    /// <summary>槍的子彈（弓、弩沒指定箭時也用這個）</summary>
    public GameObject ProjectilePrefab => projectilePrefab;

    public float angle;
    
    
    void Start()
    {
        mainCamera = Camera.main;
        skillController = GetComponentInParent<SkillController>();
    }


    void Update()
    {

        Vector3 mousePosition = Input.mousePosition;
        mousePosition.z = -mainCamera.transform.position.z;
        Vector3 worldMousePosition = mainCamera.ScreenToWorldPoint(mousePosition);

        Vector2 direction = (Vector2)(worldMousePosition - transform.position);
        angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        if (angle < 0)
        {
            angle += 360f;
        }

        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        if(Time.timeScale > 0f && Input.GetMouseButtonDown(0) && skillController.IsGunMode)
        {
            Shoot();
            skillController.ReturnToSword();
        }
    }

    void Shoot()
    {
        GameObject newProjectile = Instantiate(
            projectilePrefab,
            firePoint.position,
            firePoint.rotation
        );

        ProjectileController projectilContoller = newProjectile.GetComponent<ProjectileController>();

        projectilContoller.Launch(firePoint.right, ProjectileSpeed);
        Sfx.Play("gun");
    }

}

using UnityEngine;

public class Bullet : MonoBehaviour
{
    public GameObject impactPrefab;
    public int damage = 1;
    public float maxLifetime = 8f;

    private Rigidbody rb;
    private Collider col;
    private GameSettingsSO settings;
    private Vector3 spawnPosition;
    private bool hasHit = false;

    public void Initialize(GameSettingsSO gameSettings)
    {
        Initialize(gameSettings, damage);
    }

    public void Initialize(GameSettingsSO gameSettings, int bulletDamage)
    {
        settings = gameSettings;
        damage = Mathf.Max(1, bulletDamage);
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
    }

    void Start()
    {
        spawnPosition = transform.position;
        Destroy(gameObject, maxLifetime);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (hasHit) return;
        hasHit = true;

        Vector3 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        float shotDistance = Vector3.Distance(spawnPosition, hitPoint);

        AnimalHitZone hitZone = collision.collider.GetComponent<AnimalHitZone>();
        if (hitZone != null && hitZone.parentAnimal != null)
        {
            if (hitZone.parentAnimal.gameSettings == null && settings != null)
                hitZone.parentAnimal.gameSettings = settings;

            int finalDamage = Mathf.Max(1, damage * hitZone.damageMultiplier);
            hitZone.parentAnimal.TakeHit(finalDamage, hitPoint, hitZone.isCritical, hitZone.bonusPoints, shotDistance);

            if (HuntSessionManager.Instance != null)
                HuntSessionManager.Instance.RecordShotHit();
        }
        else
        {
            AnimalAI animal = collision.collider.GetComponentInParent<AnimalAI>();
            if (animal != null)
            {
                if (animal.gameSettings == null && settings != null)
                    animal.gameSettings = settings;

                animal.TakeHit(damage, hitPoint, false, 0, shotDistance);

                if (HuntSessionManager.Instance != null)
                    HuntSessionManager.Instance.RecordShotHit();
            }
            else
            {
                RangeTarget target = collision.collider.GetComponentInParent<RangeTarget>();
                if (target != null)
                {
                    if (target.gameSettings == null && settings != null)
                        target.gameSettings = settings;

                    target.OnTargetHit(hitPoint);

                    if (HuntSessionManager.Instance != null)
                        HuntSessionManager.Instance.RecordShotHit();
                }
            }
        }

        if (impactPrefab != null && collision.contactCount > 0)
        {
            ContactPoint contact = collision.GetContact(0);
            GameObject mark = Instantiate(
                impactPrefab,
                contact.point,
                Quaternion.LookRotation(contact.normal)
            );
            mark.transform.SetParent(collision.transform);
            Destroy(mark, 20f);
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        if (col != null)
            col.enabled = false;

        transform.SetParent(collision.transform);
        Destroy(gameObject, 12f);
    }
}
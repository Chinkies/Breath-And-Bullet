using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class SniperShoot : MonoBehaviour
{
    [Header("Identité & Balistique")]
    public string weaponName = "Mauser 98K";
    public GameObject bulletPrefab;
    public Transform muzzlePoint;
    public float bulletSpeed = 95f;
    public int pelletsPerShot = 1;
    public float spreadAngle = 0f;
    public float fireCooldown = 0.75f;
    public int bulletDamage = 1;

    [Header("Réglages, Culasse & Bruit")]
    public GameSettingsSO gameSettings;
    public MauserBoltReload boltReload;
    public float fallbackNoiseRadius = 30f;

    [Header("Audio & Haptique VR")]
    public float shotPitch = 1.0f;
    [Range(0f, 1f)] public float hapticAmplitude = 0.65f;
    public float hapticDuration = 0.12f;

    private XRGrabInteractable grabInteractable;
    private IWeaponReloadable reloadable;
    private AudioSource audioSource;
    private AudioClip shotClip;
    private GameObject muzzleFlashGo;
    private float flashTimer;
    private float nextFireTime;
    private Collider[] gunColliders;
    private readonly Collider[] noiseBuffer = new Collider[48];

    void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
        reloadable = GetComponent<IWeaponReloadable>();
        if (reloadable == null && boltReload != null)
            reloadable = boltReload;

        gunColliders = GetComponentsInChildren<Collider>(true);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.volume = 0.85f;
    }

    void OnEnable()
    {
        if (grabInteractable != null)
            grabInteractable.activated.AddListener(Fire);
    }

    void OnDisable()
    {
        if (grabInteractable != null)
            grabInteractable.activated.RemoveListener(Fire);
    }

    void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f && muzzleFlashGo != null)
                muzzleFlashGo.SetActive(false);
        }
    }

    private void Fire(ActivateEventArgs args)
    {
        if (grabInteractable != null && grabInteractable.firstInteractorSelecting != null &&
            args.interactorObject != null &&
            !ReferenceEquals(args.interactorObject, grabInteractable.firstInteractorSelecting))
        {
            return;
        }

        if (Time.time < nextFireTime) return;
        if (bulletPrefab == null || muzzlePoint == null) return;

        if (reloadable != null && !reloadable.CanFire())
        {
            reloadable.PlayDryFireClick();
            return;
        }

        nextFireTime = Time.time + fireCooldown;

        int pellets = Mathf.Max(1, pelletsPerShot);
        Collider[] pelletCols = new Collider[pellets];

        for (int i = 0; i < pellets; i++)
        {
            Vector3 shotDir = GetSpreadDirection(muzzlePoint.forward, spreadAngle);
            Quaternion shotRot = Quaternion.LookRotation(shotDir, muzzlePoint.up);
            Vector3 spawnPos = muzzlePoint.position + shotDir * 0.05f;
            GameObject bullet = Instantiate(bulletPrefab, spawnPos, shotRot);

            Collider bulletCol = bullet.GetComponent<Collider>();
            pelletCols[i] = bulletCol;
            if (bulletCol != null && gunColliders != null)
            {
                for (int g = 0; g < gunColliders.Length; g++)
                {
                    if (gunColliders[g] != null)
                        Physics.IgnoreCollision(bulletCol, gunColliders[g], true);
                }
            }

            if (bullet.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.linearVelocity = shotDir * bulletSpeed;
            }

            if (bullet.TryGetComponent<Bullet>(out Bullet bulletComp))
            {
                bulletComp.Initialize(gameSettings, bulletDamage);
            }
        }

        for (int i = 0; i < pellets; i++)
        {
            for (int j = i + 1; j < pellets; j++)
            {
                if (pelletCols[i] != null && pelletCols[j] != null)
                    Physics.IgnoreCollision(pelletCols[i], pelletCols[j], true);
            }
        }

        if (HuntSessionManager.Instance != null)
            HuntSessionManager.Instance.RecordShotFired();

        if (reloadable != null)
            reloadable.NotifyShotFired();

        PlayShotEffects(args);
        AlertNearbyAnimals();
    }

    private Vector3 GetSpreadDirection(Vector3 forward, float maxAngleDeg)
    {
        if (maxAngleDeg <= 0.01f) return forward;

        float angleRad = maxAngleDeg * Mathf.Deg2Rad;
        Vector2 randomCircle = Random.insideUnitCircle * Mathf.Tan(angleRad);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        if (right.sqrMagnitude < 0.001f) right = Vector3.right;
        right.Normalize();
        Vector3 up = Vector3.Cross(forward, right).normalized;

        return (forward + right * randomCircle.x + up * randomCircle.y).normalized;
    }

    private void PlayShotEffects(ActivateEventArgs args)
    {
        if (audioSource != null && audioSource.isActiveAndEnabled)
        {
            if (shotClip == null)
                shotClip = CreateGunshotClip();
            audioSource.pitch = shotPitch * Random.Range(0.95f, 1.05f);
            audioSource.PlayOneShot(shotClip);
        }

        EnsureMuzzleFlash();
        if (muzzleFlashGo != null)
        {
            muzzleFlashGo.SetActive(true);
            flashTimer = 0.05f;
        }

        if (args.interactorObject != null && args.interactorObject.transform != null)
        {
            HapticImpulsePlayer haptics = args.interactorObject.transform.GetComponentInParent<HapticImpulsePlayer>();
            if (haptics != null)
                haptics.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
    }

    private void EnsureMuzzleFlash()
    {
        if (muzzleFlashGo != null || muzzlePoint == null) return;

        muzzleFlashGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        muzzleFlashGo.name = "MuzzleFlash";
        muzzleFlashGo.transform.SetParent(muzzlePoint, false);
        muzzleFlashGo.transform.localPosition = Vector3.forward * 0.03f;
        muzzleFlashGo.transform.localScale = new Vector3(0.09f, 0.09f, 0.16f);

        Collider col = muzzleFlashGo.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer rend = muzzleFlashGo.GetComponent<Renderer>();
        if (rend != null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                Material m = new Material(unlit);
                m.color = new Color(1f, 0.78f, 0.25f, 1f);
                rend.sharedMaterial = m;
            }
        }

        Light flashLight = muzzleFlashGo.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.75f, 0.3f);
        flashLight.range = 6f;
        flashLight.intensity = 3.5f;

        muzzleFlashGo.SetActive(false);
    }

    private AudioClip CreateGunshotClip()
    {
        int sampleRate = 22050;
        int length = Mathf.RoundToInt(sampleRate * 0.28f);
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float crackEnv = Mathf.Exp(-t * 28f);
            float boomEnv = Mathf.Exp(-t * 14f);
            float noise = (Random.value * 2f - 1f) * crackEnv;
            float lowThump = Mathf.Sin(2f * Mathf.PI * (110f - t * 180f) * t) * boomEnv;
            samples[i] = Mathf.Clamp(noise * 0.75f + lowThump * 0.55f, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("Shot_" + weaponName, length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void AlertNearbyAnimals()
    {
        float sensitivity = gameSettings != null ? gameSettings.noiseSensitivity : 1f;
        float searchRadius = fallbackNoiseRadius * sensitivity;
        int count = Physics.OverlapSphereNonAlloc(muzzlePoint.position, searchRadius, noiseBuffer);

        for (int i = 0; i < count; i++)
        {
            AnimalAI animal = noiseBuffer[i].GetComponentInParent<AnimalAI>();
            if (animal != null)
            {
                animal.HearNoise(muzzlePoint.position, fallbackNoiseRadius);
            }
        }
    }
}

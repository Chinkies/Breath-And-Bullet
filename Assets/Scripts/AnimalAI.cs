using System;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

public class AnimalAI : MonoBehaviour
{
    public enum AnimalState { Idle, Wander, Flee, Dead }
    public enum AnimalSpecies { Cerf, Sanglier, Lievre }

    [Header("Identité & Stats")]
    public AnimalSpecies species = AnimalSpecies.Cerf;
    public int baseMaxHealth = 1;
    public int pointsValue = 100;
    public float hearingMultiplier = 1f;

    [Header("Vision & Alerte")]
    public float visionRange = 22f;
    public float visionHalfAngle = 55f;
    public float visionCheckInterval = 0.5f;
    public Transform playerEyeTransform;

    [Header("Paramètres de déplacement")]
    public AnimalState currentState = AnimalState.Idle;
    public float walkSpeed = 2f;
    public float fleeSpeed = 7f;
    public float wanderRadius = 15f;
    public float fleeDistance = 20f;

    [Header("Limites de zone")]
    public Vector3 zoneCenter;
    public float zoneRadius = 28f;
    public bool useZoneBounds = false;

    [Header("Temps d'attente & Animation procédurale")]
    public float idleTime = 3f;
    public float proceduralBobAmplitude = 0.06f;
    public float proceduralBobSpeed = 9f;

    [Header("Références")]
    public GameSettingsSO gameSettings;

    public bool IsDead => currentState == AnimalState.Dead;
    public int CurrentHealth => currentHealth;
    public event Action<AnimalAI> OnDied;

    private float timer;
    private float visionTimer;
    private int currentHealth;
    private NavMeshAgent agent;
    private Animator animator;
    private Collider[] cachedColliders;
    private Transform visualRoot;
    private Vector3 visualBaseLocalPos;
    private AudioSource audioSource;

    private static AudioClip stagCallClip;
    private static AudioClip boarCallClip;
    private static AudioClip hareCallClip;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        cachedColliders = GetComponentsInChildren<Collider>(true);
        currentHealth = Mathf.Max(1, baseMaxHealth);

        visualRoot = transform.Find("VisualRoot");
        if (visualRoot != null)
            visualBaseLocalPos = visualRoot.localPosition;

        if (playerEyeTransform == null && Camera.main != null)
            playerEyeTransform = Camera.main.transform;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.maxDistance = 45f;
        }
    }

    void Start()
    {
        if (currentHealth <= 0)
            currentHealth = Mathf.Max(1, baseMaxHealth);

        if (currentState != AnimalState.Dead)
            ChangeState(AnimalState.Wander);
    }

    public void Configure(Vector3 center, float radius, GameSettingsSO settings)
    {
        zoneCenter = center;
        zoneRadius = Mathf.Max(5f, radius);
        useZoneBounds = true;
        gameSettings = settings;

        int bonusHp = (settings != null && settings.hitDifficultyMultiplier >= 2f && species != AnimalSpecies.Lievre) ? 1 : 0;
        currentHealth = Mathf.Max(1, baseMaxHealth + bonusHp);
    }

    void Update()
    {
        if (currentState == AnimalState.Dead) return;

        switch (currentState)
        {
            case AnimalState.Idle:
                timer -= Time.deltaTime;
                if (timer <= 0f) ChangeState(AnimalState.Wander);
                break;

            case AnimalState.Wander:
                if (agent != null && agent.enabled && agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance <= 0.6f)
                    ChangeState(AnimalState.Idle);
                break;

            case AnimalState.Flee:
                if (agent != null && agent.enabled && agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance <= 1.1f)
                    ChangeState(AnimalState.Idle);
                break;
        }

        if (currentState != AnimalState.Flee)
        {
            visionTimer += Time.deltaTime;
            if (visionTimer >= visionCheckInterval)
            {
                visionTimer = 0f;
                CheckVisionCone();
            }
        }

        if (animator == null && visualRoot != null && agent != null && agent.enabled)
        {
            if (agent.velocity.sqrMagnitude > 0.1f)
            {
                float speedScale = currentState == AnimalState.Flee ? 1.45f : 1f;
                float bob = Mathf.Abs(Mathf.Sin(Time.time * proceduralBobSpeed * speedScale)) * proceduralBobAmplitude;
                visualRoot.localPosition = visualBaseLocalPos + new Vector3(0f, bob, 0f);
            }
            else
            {
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, visualBaseLocalPos, Time.deltaTime * 10f);
            }
        }
    }

    private void CheckVisionCone()
    {
        if (playerEyeTransform == null)
        {
            if (Camera.main != null) playerEyeTransform = Camera.main.transform;
            else return;
        }

        Vector3 eyeOrigin = transform.position + Vector3.up * 0.65f;
        Vector3 toPlayer = playerEyeTransform.position - eyeOrigin;
        float dist = toPlayer.magnitude;
        if (dist > visionRange || dist < 0.2f) return;

        Vector3 flatDir = new Vector3(toPlayer.x, 0f, toPlayer.z).normalized;
        float angle = Vector3.Angle(transform.forward, flatDir);
        if (angle > visionHalfAngle) return;

        if (Physics.Raycast(eyeOrigin, toPlayer.normalized, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            // Bloqué par un arbre, rocher ou palissade -> l'animal ne voit pas le joueur
            if (hit.transform.root != playerEyeTransform.root)
                return;
        }

        HearNoise(playerEyeTransform.position, 999f);
    }

    public void ChangeState(AnimalState newState)
    {
        if (currentState == AnimalState.Dead) return;
        currentState = newState;

        switch (currentState)
        {
            case AnimalState.Idle:
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                    agent.isStopped = true;
                timer = idleTime;
                if (animator != null) animator.CrossFade("Repos", 0.25f);
                break;

            case AnimalState.Wander:
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.speed = walkSpeed;
                    MoveToRandomPoint(transform.position, wanderRadius);
                }
                if (animator != null) animator.CrossFade("Marche", 0.25f);
                break;

            case AnimalState.Flee:
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.speed = fleeSpeed;
                }
                if (animator != null) animator.CrossFade("Course", 0.2f);
                PlaySpeciesAlarmCall();
                break;

            case AnimalState.Dead:
                if (agent != null && agent.enabled)
                {
                    if (agent.isOnNavMesh) agent.isStopped = true;
                    agent.enabled = false;
                }
                if (animator != null) animator.enabled = false;
                if (visualRoot != null) visualRoot.localPosition = visualBaseLocalPos;

                if (cachedColliders != null)
                {
                    for (int i = 0; i < cachedColliders.Length; i++)
                    {
                        if (cachedColliders[i] != null)
                            cachedColliders[i].enabled = false;
                    }
                }

                transform.Rotate(0f, 0f, 90f);
                break;
        }
    }

    public void HearNoise(Vector3 noisePosition)
    {
        HearNoise(noisePosition, 999f);
    }

    public void HearNoise(Vector3 noisePosition, float baseNoiseRadius)
    {
        if (currentState == AnimalState.Dead) return;

        float sensitivity = gameSettings != null ? gameSettings.noiseSensitivity : 1f;
        float effectiveRadius = baseNoiseRadius * sensitivity * hearingMultiplier;
        if (Vector3.Distance(transform.position, noisePosition) > effectiveRadius) return;

        ChangeState(AnimalState.Flee);

        Vector3 fleeDirection = transform.position - noisePosition;
        fleeDirection.y = 0f;
        if (fleeDirection.sqrMagnitude < 0.01f)
            fleeDirection = transform.forward;
        fleeDirection.Normalize();

        Vector3 targetPos = transform.position + fleeDirection * fleeDistance;
        if (useZoneBounds)
        {
            Vector3 offsetFromZone = targetPos - zoneCenter;
            offsetFromZone.y = 0f;
            if (offsetFromZone.magnitude > zoneRadius)
                targetPos = zoneCenter + offsetFromZone.normalized * (zoneRadius * 0.9f);
        }

        int areaMask = GetWalkableAreaMask();
        if (agent != null && agent.enabled && agent.isOnNavMesh &&
            NavMesh.SamplePosition(targetPos, out NavMeshHit hit, 12f, areaMask))
        {
            agent.SetDestination(hit.position);
        }
    }

    public bool TakeHit(int damage, Vector3 hitPoint)
    {
        return TakeHit(damage, hitPoint, false, 0, 0f);
    }

    public bool TakeHit(int damage, Vector3 hitPoint, bool isCritical, int bonusPoints, float shotDistance)
    {
        if (currentState == AnimalState.Dead) return false;

        currentHealth -= Mathf.Max(1, damage);
        SpawnHitPuff(hitPoint, isCritical);

        if (currentHealth <= 0)
        {
            ChangeState(AnimalState.Dead);
            int totalPts = pointsValue + (isCritical ? bonusPoints : 0);
            if (gameSettings != null)
                gameSettings.AddScore(totalPts);

            if (HuntSessionManager.Instance != null)
                HuntSessionManager.Instance.RecordAnimalKilled(species, isCritical, shotDistance);

            SpawnFloatingPopup(hitPoint + Vector3.up * 0.8f, isCritical ? $"CRITIQUE! +{totalPts}" : $"+{totalPts}", isCritical);
            OnDied?.Invoke(this);
            return true;
        }

        HearNoise(hitPoint, 999f);
        return false;
    }

    public void OnHit()
    {
        TakeHit(1, transform.position, false, 0, 0f);
    }

    private void MoveToRandomPoint(Vector3 origin, float radius)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        Vector3 sampleOrigin = useZoneBounds ? zoneCenter : origin;
        float sampleRadius = useZoneBounds ? zoneRadius : radius;
        Vector2 randomCircle = UnityEngine.Random.insideUnitCircle * sampleRadius;
        Vector3 candidate = sampleOrigin + new Vector3(randomCircle.x, 0f, randomCircle.y);

        int areaMask = GetWalkableAreaMask();
        if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, sampleRadius, areaMask))
        {
            agent.SetDestination(hit.position);
        }
    }

    private static int GetWalkableAreaMask()
    {
        int area = NavMesh.GetAreaFromName("Walkable");
        return area >= 0 ? (1 << area) : NavMesh.AllAreas;
    }

    private void PlaySpeciesAlarmCall()
    {
        if (audioSource == null || !audioSource.isActiveAndEnabled) return;

        AudioClip clip = null;
        switch (species)
        {
            case AnimalSpecies.Cerf:
                clip = GetOrCreateCallClip(ref stagCallClip, "StagCall", 340f, 190f, 0.32f);
                break;
            case AnimalSpecies.Sanglier:
                clip = GetOrCreateCallClip(ref boarCallClip, "BoarGrunt", 135f, 95f, 0.24f);
                break;
            case AnimalSpecies.Lievre:
                clip = GetOrCreateCallClip(ref hareCallClip, "HareSqueak", 980f, 1280f, 0.16f);
                break;
        }

        if (clip != null)
            audioSource.PlayOneShot(clip, 0.65f);
    }

    private static AudioClip GetOrCreateCallClip(ref AudioClip cache, string name, float fStart, float fEnd, float dur)
    {
        if (cache != null) return cache;
        int sr = 22050;
        int len = Mathf.RoundToInt(sr * dur);
        float[] samples = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float f = Mathf.Lerp(fStart, fEnd, t / dur);
            float env = Mathf.Sin(Mathf.PI * (t / dur));
            samples[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * f * t) * 0.7f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.3f) * env * 0.6f, -1f, 1f);
        }
        cache = AudioClip.Create(name, len, 1, sr, false);
        cache.SetData(samples, 0);
        return cache;
    }

    private static void SpawnHitPuff(Vector3 pos, bool isCritical)
    {
        GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        puff.name = "HitPuff";
        puff.transform.position = pos;
        puff.transform.localScale = Vector3.one * (isCritical ? 0.22f : 0.14f);
        Collider col = puff.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Renderer r = puff.GetComponent<Renderer>();
        if (r != null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null)
            {
                Material m = new Material(s);
                m.color = isCritical ? new Color(0.85f, 0.12f, 0.10f) : new Color(0.55f, 0.15f, 0.12f);
                r.sharedMaterial = m;
            }
        }
        Destroy(puff, 0.35f);
    }

    private static void SpawnFloatingPopup(Vector3 pos, string text, bool isCritical)
    {
        GameObject pop = new GameObject("ScorePopup");
        pop.transform.position = pos;
        if (Camera.main != null)
            pop.transform.rotation = Quaternion.LookRotation(pop.transform.position - Camera.main.transform.position, Vector3.up);

        TextMeshPro tmp = pop.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = isCritical ? 4.5f : 3.5f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = isCritical ? new Color(1f, 0.78f, 0.22f) : new Color(0.45f, 0.95f, 0.55f);
        pop.GetComponent<RectTransform>().sizeDelta = new Vector2(4f, 1.2f);
        Destroy(pop, 1.8f);
    }
}
using UnityEngine;

public class PlayerFootstepNoise : MonoBehaviour
{
    [Header("Références")]
    public Transform trackedHead;
    public GameSettingsSO gameSettings;
    public VRCarEnterExit carEnterExit;

    [Header("Pas & Discrétion")]
    public float stepDistance = 0.62f;
    public float briskWalkSpeed = 2.0f;
    public float footstepNoiseRadius = 10f;
    [Range(0f, 0.5f)] public float stepVolume = 0.18f;

    private Vector3 lastPos;
    private float distanceAccum;
    private AudioSource audioSource;
    private readonly Collider[] alertBuffer = new Collider[24];
    private static AudioClip stepClip;

    void Awake()
    {
        if (trackedHead == null && Camera.main != null)
            trackedHead = Camera.main.transform;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0.3f;
        audioSource.volume = stepVolume;
    }

    void Start()
    {
        if (trackedHead != null)
            lastPos = trackedHead.position;
    }

    void Update()
    {
        if (trackedHead == null) return;
        if (carEnterExit != null && carEnterExit.IsInCar)
        {
            lastPos = trackedHead.position;
            distanceAccum = 0f;
            return;
        }

        Vector3 current = trackedHead.position;
        Vector3 delta = current - lastPos;
        delta.y = 0f;
        float dist = delta.magnitude;
        lastPos = current;

        if (dist < 0.001f || dist > 1.5f) return;

        float speed = dist / Mathf.Max(0.001f, Time.deltaTime);
        distanceAccum += dist;

        if (distanceAccum >= stepDistance)
        {
            distanceAccum = 0f;
            PlayStepSound();

            if (speed >= briskWalkSpeed)
                AlertAnimalsFromStep();
        }
    }

    private void PlayStepSound()
    {
        if (audioSource == null || !audioSource.isActiveAndEnabled) return;
        audioSource.pitch = Random.Range(0.88f, 1.12f);
        audioSource.PlayOneShot(GetOrCreateStepClip());
    }

    private void AlertAnimalsFromStep()
    {
        float sens = gameSettings != null ? gameSettings.noiseSensitivity : 1f;
        int count = Physics.OverlapSphereNonAlloc(trackedHead.position, footstepNoiseRadius * sens, alertBuffer);
        for (int i = 0; i < count; i++)
        {
            AnimalAI animal = alertBuffer[i].GetComponentInParent<AnimalAI>();
            if (animal != null)
                animal.HearNoise(trackedHead.position, footstepNoiseRadius);
        }
    }

    private static AudioClip GetOrCreateStepClip()
    {
        if (stepClip != null) return stepClip;
        int sr = 22050;
        int len = Mathf.RoundToInt(sr * 0.09f);
        float[] samples = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 45f);
            float thud = Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.6f + (Random.value * 2f - 1f) * 0.4f;
            samples[i] = Mathf.Clamp(thud * env * 0.7f, -1f, 1f);
        }
        stepClip = AudioClip.Create("GrassFootstep", len, 1, sr, false);
        stepClip.SetData(samples, 0);
        return stepClip;
    }
}


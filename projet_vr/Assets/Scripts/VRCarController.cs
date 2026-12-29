using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class VRCarController : MonoBehaviour
{
    [Header("Entrées Joystick (Fallback)")]
    public InputActionProperty moveInput; // Ex: XRI LeftHand Locomotion/Move

    [Header("Conduite Réaliste (Volant & Gâchettes)")]
    public VRSteeringWheel steeringWheel;
    public InputActionProperty accelerateInput;   // Ex: XRI Right Interaction/Activate Value
    public InputActionProperty brakeReverseInput; // Ex: XRI Left Interaction/Activate Value

    [Header("Réglages Confort VR")]
    public float maxSpeed = 14f;
    public float reverseMaxSpeed = 6f;
    public float acceleration = 7f;
    public float deceleration = 11f;
    public float turnSpeed = 55f;
    public float turnSmoothing = 6f;

    [Header("Audio Moteur & Accélération")]
    public float minEnginePitch = 0.72f;
    public float maxEnginePitch = 2.25f;
    public float idleVolume = 0.24f;
    public float maxEngineVolume = 0.72f;

    [Header("Bruit moteur (IA Animaux)")]
    public GameSettingsSO gameSettings;
    public float maxEngineNoiseRadius = 24f;
    public float noisePulseInterval = 0.65f;

    private Rigidbody rb;
    private float currentSpeed;
    private float currentTurn;
    private float lastThrottle;
    private float engineRpm;
    private float noiseTimer;
    private readonly Collider[] engineNoiseBuffer = new Collider[32];

    private AudioSource engineAudioSource;
    private AudioSource sfxAudioSource;
    private static AudioClip cachedEngineLoop;
    private static AudioClip cachedIgnitionClip;

    // Valeur entre 0 (arrêt) et 1 (vitesse max) pour la vignette dynamique
    public float SpeedNormalized => Mathf.Clamp01(Mathf.Abs(currentSpeed) / Mathf.Max(0.01f, maxSpeed));
    public float TurnNormalized => Mathf.Clamp01(Mathf.Abs(currentTurn) / Mathf.Max(0.01f, turnSpeed));
    public float CurrentSpeedKmh => Mathf.Abs(currentSpeed) * 3.6f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        SetupAudioSources();
    }

    private void SetupAudioSources()
    {
        AudioSource[] existing = GetComponents<AudioSource>();
        if (existing.Length >= 1) engineAudioSource = existing[0];
        if (existing.Length >= 2) sfxAudioSource = existing[1];

        if (engineAudioSource == null) engineAudioSource = gameObject.AddComponent<AudioSource>();
        if (sfxAudioSource == null) sfxAudioSource = gameObject.AddComponent<AudioSource>();

        engineAudioSource.playOnAwake = false;
        engineAudioSource.loop = true;
        engineAudioSource.spatialBlend = 0.65f;
        engineAudioSource.volume = idleVolume;
        engineAudioSource.pitch = minEnginePitch;
        engineAudioSource.clip = GetOrCreateEngineLoop();

        sfxAudioSource.playOnAwake = false;
        sfxAudioSource.loop = false;
        sfxAudioSource.spatialBlend = 0.65f;
        sfxAudioSource.volume = 0.7f;
    }

    void OnEnable()
    {
        moveInput.action?.Enable();
        accelerateInput.action?.Enable();
        brakeReverseInput.action?.Enable();
        noiseTimer = 0f;
        engineRpm = 0f;

        if (sfxAudioSource != null)
            sfxAudioSource.PlayOneShot(GetOrCreateIgnitionClip());

        if (engineAudioSource != null)
        {
            if (engineAudioSource.clip == null)
                engineAudioSource.clip = GetOrCreateEngineLoop();
            engineAudioSource.pitch = minEnginePitch;
            engineAudioSource.volume = idleVolume;
            if (!engineAudioSource.isPlaying)
                engineAudioSource.Play();
        }
    }

    void OnDisable()
    {
        // Ne jamais désactiver les actions partagées (moveInput / triggers) ici.
        if (engineAudioSource != null && engineAudioSource.isPlaying)
            engineAudioSource.Stop();

        StopImmediately();
    }

    public void StopImmediately()
    {
        currentSpeed = 0f;
        currentTurn = 0f;
        lastThrottle = 0f;
        engineRpm = 0f;
        noiseTimer = 0f;

        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            rb.angularVelocity = Vector3.zero;
        }
    }

    void Update()
    {
        if (engineAudioSource == null || !engineAudioSource.isPlaying) return;

        float targetRpm = Mathf.Clamp01(SpeedNormalized * 0.65f + Mathf.Abs(lastThrottle) * 0.55f);
        engineRpm = Mathf.Lerp(engineRpm, targetRpm, Time.deltaTime * 5.5f);
        engineAudioSource.pitch = Mathf.Lerp(minEnginePitch, maxEnginePitch, engineRpm);
        engineAudioSource.volume = Mathf.Lerp(idleVolume, maxEngineVolume, engineRpm);
    }

    void FixedUpdate()
    {
        Vector2 stick = moveInput.action != null ? moveInput.action.ReadValue<Vector2>() : Vector2.zero;
        float gas = accelerateInput.action != null ? accelerateInput.action.ReadValue<float>() : 0f;
        float brake = brakeReverseInput.action != null ? brakeReverseInput.action.ReadValue<float>() : 0f;

        float triggerThrottle = gas - brake;
        float throttle = Mathf.Abs(triggerThrottle) > 0.05f ? triggerThrottle : stick.y;
        lastThrottle = throttle;

        float steerInput = stick.x;
        if (steeringWheel != null && (steeringWheel.IsHeld || Mathf.Abs(steeringWheel.SteerNormalized) > 0.02f))
            steerInput = steeringWheel.SteerNormalized;
        else if (steeringWheel != null && Mathf.Abs(stick.x) > 0.02f)
            steeringWheel.SetVisualSteerFromFallback(stick.x);

        // Accélération avant/arrière et décélération progressive
        float targetSpeed = throttle >= 0f ? throttle * maxSpeed : throttle * reverseMaxSpeed;
        float accelRate = Mathf.Abs(throttle) > 0.05f ? acceleration : deceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accelRate * Time.fixedDeltaTime);

        // Rotation douce : proportionnelle au mouvement (0.25x à l'arrêt pour braquer au parking)
        float speedFactor = Mathf.Lerp(0.25f, 1f, SpeedNormalized);
        float reverseSign = currentSpeed < -0.1f ? -1f : 1f;
        float targetTurn = steerInput * turnSpeed * speedFactor * reverseSign;
        currentTurn = Mathf.Lerp(currentTurn, targetTurn, turnSmoothing * Time.fixedDeltaTime);

        // Déplacement physique via vélocité horizontale pour respecter la gravité et les collisions
        Vector3 horizontalVelocity = transform.forward * currentSpeed;
        rb.linearVelocity = new Vector3(horizontalVelocity.x, rb.linearVelocity.y, horizontalVelocity.z);

        Quaternion turnDelta = Quaternion.Euler(0f, currentTurn * Time.fixedDeltaTime, 0f);
        rb.MoveRotation(rb.rotation * turnDelta);

        EmitEngineNoise();
    }

    private void EmitEngineNoise()
    {
        if (SpeedNormalized <= 0.15f)
        {
            noiseTimer = 0f;
            return;
        }

        noiseTimer += Time.fixedDeltaTime;
        if (noiseTimer < noisePulseInterval) return;
        noiseTimer = 0f;

        float baseRadius = maxEngineNoiseRadius * SpeedNormalized;
        float sensitivity = gameSettings != null ? gameSettings.noiseSensitivity : 1f;
        int count = Physics.OverlapSphereNonAlloc(transform.position, baseRadius * sensitivity, engineNoiseBuffer);

        for (int i = 0; i < count; i++)
        {
            AnimalAI animal = engineNoiseBuffer[i].GetComponentInParent<AnimalAI>();
            if (animal != null)
            {
                animal.HearNoise(transform.position, baseRadius);
            }
        }
    }

    private static AudioClip GetOrCreateEngineLoop()
    {
        if (cachedEngineLoop != null) return cachedEngineLoop;

        int sampleRate = 22050;
        float duration = 2.0f;
        int length = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[length];

        // 52 Hz fondamental -> 104 cycles exacts sur 2.0s pour une boucle sans clic
        float f0 = 52f;
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float pulse = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 26f * t);
            float wave =
                Mathf.Sin(2f * Mathf.PI * f0 * t) * 0.42f +
                Mathf.Sin(2f * Mathf.PI * (f0 * 2f) * t) * 0.28f +
                Mathf.Sin(2f * Mathf.PI * (f0 * 3f) * t) * 0.16f +
                Mathf.Sin(2f * Mathf.PI * (f0 * 4f) * t) * 0.09f +
                Mathf.Sin(2f * Mathf.PI * (f0 * 6f) * t) * 0.05f;
            samples[i] = Mathf.Clamp(wave * pulse * 0.75f, -1f, 1f);
        }

        cachedEngineLoop = AudioClip.Create("BuggyEngineLoop", length, 1, sampleRate, false);
        cachedEngineLoop.SetData(samples, 0);
        return cachedEngineLoop;
    }

    private static AudioClip GetOrCreateIgnitionClip()
    {
        if (cachedIgnitionClip != null) return cachedIgnitionClip;

        int sampleRate = 22050;
        int length = Mathf.RoundToInt(sampleRate * 0.55f);
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float crank = Mathf.Sin(2f * Mathf.PI * 12f * t) > 0f ? 1f : 0.4f;
            float env = t < 0.35f ? crank * 0.6f : Mathf.Exp(-(t - 0.35f) * 8f);
            float tone = Mathf.Sin(2f * Mathf.PI * (70f + t * 90f) * t);
            samples[i] = Mathf.Clamp(tone * env * 0.55f, -1f, 1f);
        }

        cachedIgnitionClip = AudioClip.Create("BuggyIgnition", length, 1, sampleRate, false);
        cachedIgnitionClip.SetData(samples, 0);
        return cachedIgnitionClip;
    }
}
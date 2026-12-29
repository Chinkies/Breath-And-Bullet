using UnityEngine;

public class ForestAmbienceManager : MonoBehaviour
{
    [Header("Références & Niveaux")]
    public Transform listenerTransform;
    [Range(0f, 0.5f)] public float windVolume = 0.13f;
    [Range(0f, 0.5f)] public float birdVolume = 0.20f;
    public float minBirdInterval = 4f;
    public float maxBirdInterval = 9f;

    private AudioSource windSource;
    private AudioSource birdSource;
    private float nextBirdTime;

    private static AudioClip windLoopClip;
    private static AudioClip birdChirpClip;

    void Awake()
    {
        if (listenerTransform == null && Camera.main != null)
            listenerTransform = Camera.main.transform;

        windSource = gameObject.AddComponent<AudioSource>();
        windSource.loop = true;
        windSource.spatialBlend = 0f;
        windSource.volume = windVolume;
        windSource.clip = GetOrCreateWindClip();

        GameObject birdChild = new GameObject("BirdAudioEmitter");
        birdChild.transform.SetParent(transform, false);
        birdSource = birdChild.AddComponent<AudioSource>();
        birdSource.loop = false;
        birdSource.spatialBlend = 1f;
        birdSource.volume = birdVolume;
        birdSource.maxDistance = 40f;
    }

    void Start()
    {
        if (windSource != null && !windSource.isPlaying)
            windSource.Play();

        nextBirdTime = Time.time + Random.Range(2f, maxBirdInterval);
    }

    void Update()
    {
        if (Time.time >= nextBirdTime)
        {
            nextBirdTime = Time.time + Random.Range(minBirdInterval, maxBirdInterval);
            PlayRandomBirdChirp();
        }
    }

    private void PlayRandomBirdChirp()
    {
        if (birdSource == null || !birdSource.isActiveAndEnabled) return;

        Vector3 center = listenerTransform != null ? listenerTransform.position : Vector3.zero;
        Vector2 rnd = Random.insideUnitCircle.normalized * Random.Range(10f, 22f);
        birdSource.transform.position = center + new Vector3(rnd.x, Random.Range(4f, 9f), rnd.y);
        birdSource.pitch = Random.Range(0.88f, 1.22f);
        birdSource.PlayOneShot(GetOrCreateBirdChirp());
    }

    private static AudioClip GetOrCreateWindClip()
    {
        if (windLoopClip != null) return windLoopClip;
        int sr = 22050;
        float dur = 4.0f;
        int len = Mathf.RoundToInt(sr * dur);
        float[] samples = new float[len];

        // Bruit filtré très doux + lente modulation de brise
        float lp = 0f;
        float prev = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float white = Random.value * 2f - 1f;
            lp = lp * 0.96f + white * 0.04f;
            float breeze = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
            prev = Mathf.Lerp(prev, lp * breeze * 2.2f, 0.2f);
            samples[i] = Mathf.Clamp(prev, -1f, 1f);
        }

        // Crossfade 0.2s aux extrémités pour boucle sans couture
        int fade = Mathf.RoundToInt(sr * 0.2f);
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            samples[i] = Mathf.Lerp(samples[len - fade + i], samples[i], w);
        }

        windLoopClip = AudioClip.Create("ForestWindLoop", len, 1, sr, false);
        windLoopClip.SetData(samples, 0);
        return windLoopClip;
    }

    private static AudioClip GetOrCreateBirdChirp()
    {
        if (birdChirpClip != null) return birdChirpClip;
        int sr = 22050;
        float dur = 0.45f;
        int len = Mathf.RoundToInt(sr * dur);
        float[] samples = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            // Deux trilles rapides d'oiseau
            float env1 = (t < 0.14f) ? Mathf.Sin(Mathf.PI * (t / 0.14f)) : 0f;
            float env2 = (t > 0.20f && t < 0.38f) ? Mathf.Sin(Mathf.PI * ((t - 0.20f) / 0.18f)) : 0f;
            float freq = 2400f + Mathf.Sin(2f * Mathf.PI * 22f * t) * 420f + t * 500f;
            samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * (env1 + env2) * 0.45f;
        }
        birdChirpClip = AudioClip.Create("ForestBirdChirp", len, 1, sr, false);
        birdChirpClip.SetData(samples, 0);
        return birdChirpClip;
    }
}


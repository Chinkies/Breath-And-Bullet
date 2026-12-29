using UnityEngine;

public class RangeTarget : MonoBehaviour
{
    [Header("Score & Visuel")]
    public GameSettingsSO gameSettings;
    public int pointsPerHit = 25;
    public Renderer highlightRenderer;
    public Color hitFlashColor = new Color(0.25f, 0.9f, 0.35f);

    private float flashTimer;
    private MaterialPropertyBlock propBlock;
    private Color originalColor = Color.white;
    private static AudioClip cachedChimeClip;

    void Awake()
    {
        if (highlightRenderer == null)
            highlightRenderer = GetComponentInChildren<Renderer>();

        if (highlightRenderer != null && highlightRenderer.sharedMaterial != null)
        {
            propBlock = new MaterialPropertyBlock();
            if (highlightRenderer.sharedMaterial.HasProperty("_BaseColor"))
                originalColor = highlightRenderer.sharedMaterial.GetColor("_BaseColor");
        }
    }

    void Update()
    {
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            if (flashTimer <= 0f && highlightRenderer != null && propBlock != null)
            {
                highlightRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor("_BaseColor", originalColor);
                highlightRenderer.SetPropertyBlock(propBlock);
            }
        }
    }

    public void OnTargetHit(Vector3 hitPoint)
    {
        if (gameSettings != null)
            gameSettings.AddScore(pointsPerHit);

        if (highlightRenderer != null && propBlock != null)
        {
            highlightRenderer.GetPropertyBlock(propBlock);
            propBlock.SetColor("_BaseColor", hitFlashColor);
            highlightRenderer.SetPropertyBlock(propBlock);
            flashTimer = 0.25f;
        }

        AudioSource.PlayClipAtPoint(GetOrCreateChimeClip(), hitPoint, 0.6f);
    }

    private static AudioClip GetOrCreateChimeClip()
    {
        if (cachedChimeClip != null) return cachedChimeClip;

        int sampleRate = 22050;
        int length = Mathf.RoundToInt(sampleRate * 0.25f);
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 14f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * env * 0.5f;
        }

        cachedChimeClip = AudioClip.Create("TargetDing", length, 1, sampleRate, false);
        cachedChimeClip.SetData(samples, 0);
        return cachedChimeClip;
    }
}


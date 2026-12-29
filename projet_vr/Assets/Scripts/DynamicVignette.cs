using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class DynamicVignette : MonoBehaviour
{
    [Header("Références")]
    public GameSettingsSO gameSettings;
    public VRCarController carController;

    [Header("Intensité")]
    [Range(0f, 1f)] public float maxAlpha = 0.75f;
    public float fadeSpeed = 5f;

    private CanvasGroup canvasGroup;

    void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
    }

    void Update()
    {
        float targetAlpha = 0f;

        if (gameSettings != null && gameSettings.enableDynamicVignette && carController != null)
        {
            // Combine vitesse et rotation (les virages déclenchent le plus de motion sickness)
            float motionIntensity = Mathf.Max(carController.SpeedNormalized, carController.TurnNormalized);
            targetAlpha = motionIntensity * maxAlpha;
        }

        canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, fadeSpeed * Time.deltaTime);
    }
}
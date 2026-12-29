using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HuntHUDController : MonoBehaviour
{
    [Header("Données & HUD")]
    public GameSettingsSO gameSettings;
    public GameObject hudRoot;
    public TMP_Text modeOrTimerText;
    public TMP_Text scoreValueText;
    public Image scoreBarFill;
    public Image timerBadgeBg;

    [Header("Réglages d'affichage")]
    public float barLerpSpeed = 8f;
    public int freeModeBarStep = 500;

    private static readonly Color GoldColor = new Color(0.94f, 0.78f, 0.35f, 1f);
    private static readonly Color OrangeWarningColor = new Color(1.0f, 0.61f, 0.24f, 1f);
    private static readonly Color RedAlertColor = new Color(1.0f, 0.30f, 0.30f, 1f);
    private static readonly Color RedPulseLowColor = new Color(0.55f, 0.14f, 0.14f, 1f);
    private static readonly Color FreeGreenColor = new Color(0.41f, 0.83f, 0.57f, 1f);
    private static readonly Color BarAmberColor = new Color(0.91f, 0.71f, 0.24f, 1f);
    private static readonly Color BarGoalGreenColor = new Color(0.30f, 0.88f, 0.48f, 1f);
    private static readonly Color BadgeDefaultBg = new Color(0.11f, 0.16f, 0.20f, 0.92f);

    void Start()
    {
        if (hudRoot != null)
            hudRoot.SetActive(false);
    }

    void Update()
    {
        bool active = HuntSessionManager.Instance != null && HuntSessionManager.Instance.IsSessionActive;
        if (hudRoot != null && hudRoot.activeSelf != active)
            hudRoot.SetActive(active);

        if (!active || gameSettings == null) return;

        UpdateTimerReadout();
        UpdateScoreBar();
    }

    private void UpdateTimerReadout()
    {
        if (gameSettings.timedHuntMode)
        {
            float rem = HuntSessionManager.Instance != null ? HuntSessionManager.Instance.RemainingTime : 0f;
            int totalSecs = Mathf.Max(0, Mathf.CeilToInt(rem));
            int mins = totalSecs / 60;
            int secs = totalSecs % 60;

            if (modeOrTimerText != null)
            {
                modeOrTimerText.text = $"CHRONO  {mins:00}:{secs:00}";
                if (rem <= 10f)
                {
                    float pulse = Mathf.PingPong(Time.time * 4f, 1f);
                    modeOrTimerText.color = Color.Lerp(OrangeWarningColor, RedAlertColor, pulse);
                    if (timerBadgeBg != null)
                        timerBadgeBg.color = Color.Lerp(BadgeDefaultBg, RedPulseLowColor, pulse * 0.65f);
                }
                else if (rem <= 30f)
                {
                    modeOrTimerText.color = OrangeWarningColor;
                    if (timerBadgeBg != null) timerBadgeBg.color = BadgeDefaultBg;
                }
                else
                {
                    modeOrTimerText.color = GoldColor;
                    if (timerBadgeBg != null) timerBadgeBg.color = BadgeDefaultBg;
                }
            }
        }
        else
        {
            if (modeOrTimerText != null)
            {
                modeOrTimerText.text = "MODE LIBRE";
                modeOrTimerText.color = FreeGreenColor;
            }
            if (timerBadgeBg != null)
                timerBadgeBg.color = BadgeDefaultBg;
        }
    }

    private void UpdateScoreBar()
    {
        int score = gameSettings.Score;
        float targetFill;

        if (gameSettings.timedHuntMode)
        {
            int target = Mathf.Max(1, gameSettings.targetScore);
            targetFill = Mathf.Clamp01(score / (float)target);
            if (scoreValueText != null)
                scoreValueText.text = $"POINTS : {score} / {target}";
        }
        else
        {
            int step = Mathf.Max(100, freeModeBarStep);
            if (score <= 0)
                targetFill = 0f;
            else if (score % step == 0)
                targetFill = 1f;
            else
                targetFill = (score % step) / (float)step;

            if (scoreValueText != null)
                scoreValueText.text = $"POINTS : {score} pts";
        }

        if (scoreBarFill != null)
        {
            if (barLerpSpeed > 0f)
                scoreBarFill.fillAmount = Mathf.Lerp(scoreBarFill.fillAmount, targetFill, Time.deltaTime * barLerpSpeed);
            else
                scoreBarFill.fillAmount = targetFill;

            scoreBarFill.color = targetFill >= 0.999f ? BarGoalGreenColor : BarAmberColor;
        }
    }
}


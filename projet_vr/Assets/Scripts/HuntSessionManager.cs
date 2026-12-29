using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HuntSessionManager : MonoBehaviour
{
    public static HuntSessionManager Instance { get; private set; }

    [Header("Références")]
    public GameSettingsSO gameSettings;
    public AnimalSpawnerManager animalSpawner;
    public Transform cameraTransform;

    [Header("UI Bilan de Chasse")]
    public GameObject summaryCanvas;
    public TMP_Text summaryStatsText;
    public Button newHuntButton;
    public Button closeSummaryButton;

    public int ShotsFired { get; private set; }
    public int ShotsHit { get; private set; }
    public int CriticalKills { get; private set; }
    public float MaxKillDistance { get; private set; }
    public int CerfsHunted { get; private set; }
    public int SangliersHunted { get; private set; }
    public int LievresHunted { get; private set; }
    public float RemainingTime { get; private set; }
    public bool IsSessionActive { get; private set; }
    public bool IsTargetScoreReached { get; private set; }
    public bool SessionWon { get; private set; }

    public float AccuracyPercent => ShotsFired > 0 ? (ShotsHit / (float)ShotsFired) * 100f : 0f;
    public event Action OnSessionStatsChanged;

    void Awake()
    {
        Instance = this;
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    void Start()
    {
        if (summaryCanvas != null)
            summaryCanvas.SetActive(false);
    }

    void OnEnable()
    {
        if (newHuntButton != null) newHuntButton.onClick.AddListener(RestartSession);
        if (closeSummaryButton != null) closeSummaryButton.onClick.AddListener(CloseSummary);
        if (gameSettings != null) gameSettings.OnScoreChanged += HandleScoreChanged;
    }

    void OnDisable()
    {
        if (newHuntButton != null) newHuntButton.onClick.RemoveListener(RestartSession);
        if (closeSummaryButton != null) closeSummaryButton.onClick.RemoveListener(CloseSummary);
        if (gameSettings != null) gameSettings.OnScoreChanged -= HandleScoreChanged;
    }

    void Update()
    {
        if (!IsSessionActive) return;

        if (gameSettings != null && gameSettings.timedHuntMode)
        {
            RemainingTime -= Time.deltaTime;
            if (RemainingTime <= 0f)
            {
                RemainingTime = 0f;
                bool won = gameSettings.Score >= gameSettings.targetScore;
                EndSession(won);
            }
        }
    }

    public void StartSession()
    {
        ShotsFired = 0;
        ShotsHit = 0;
        CriticalKills = 0;
        MaxKillDistance = 0f;
        CerfsHunted = 0;
        SangliersHunted = 0;
        LievresHunted = 0;
        RemainingTime = (gameSettings != null && gameSettings.timedHuntMode) ? gameSettings.huntDurationSeconds : 0f;
        IsTargetScoreReached = false;
        SessionWon = false;
        IsSessionActive = true;

        if (summaryCanvas != null)
            summaryCanvas.SetActive(false);

        OnSessionStatsChanged?.Invoke();
    }

    private void HandleScoreChanged(int newScore)
    {
        if (IsSessionActive &&
            gameSettings != null &&
            gameSettings.timedHuntMode &&
            gameSettings.targetScore > 0 &&
            newScore >= gameSettings.targetScore &&
            !IsTargetScoreReached)
        {
            IsTargetScoreReached = true;
            SessionWon = true;
            EndSession(true);
        }
    }

    public void RecordShotFired()
    {
        ShotsFired++;
        OnSessionStatsChanged?.Invoke();
    }

    public void RecordShotHit()
    {
        ShotsHit++;
        OnSessionStatsChanged?.Invoke();
    }

    public void RecordAnimalKilled(AnimalAI.AnimalSpecies species, bool isCritical, float distance)
    {
        if (isCritical) CriticalKills++;
        if (distance > MaxKillDistance) MaxKillDistance = distance;

        switch (species)
        {
            case AnimalAI.AnimalSpecies.Cerf: CerfsHunted++; break;
            case AnimalAI.AnimalSpecies.Sanglier: SangliersHunted++; break;
            case AnimalAI.AnimalSpecies.Lievre: LievresHunted++; break;
        }

        OnSessionStatsChanged?.Invoke();
    }

    public void EndSession()
    {
        EndSession(IsTargetScoreReached);
    }

    public void EndSession(bool won)
    {
        SessionWon = won;
        IsSessionActive = false;

        if (summaryCanvas != null)
        {
            if (cameraTransform != null)
            {
                Vector3 flatFwd = new Vector3(cameraTransform.forward.x, 0f, cameraTransform.forward.z);
                if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
                flatFwd.Normalize();

                summaryCanvas.transform.position = cameraTransform.position + flatFwd * 1.25f;
                summaryCanvas.transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
            }

            if (summaryStatsText != null)
            {
                int score = gameSettings != null ? gameSettings.Score : 0;
                int target = gameSettings != null ? gameSettings.targetScore : 500;
                bool isTimed = gameSettings != null && gameSettings.timedHuntMode;
                int totalKills = CerfsHunted + SangliersHunted + LievresHunted;

                string header;
                if (isTimed)
                {
                    if (won)
                    {
                        int remSecs = Mathf.Max(0, Mathf.CeilToInt(RemainingTime));
                        header =
                            $"<color=#5CE68A><b>OBJECTIF ATTEINT ! VICTOIRE !</b></color>\n" +
                            $"<b>SCORE : {score} / {target} pts</b>  (Temps restant : {remSecs / 60:00}:{remSecs % 60:00})";
                    }
                    else
                    {
                        header =
                            $"<color=#FF7868><b>TEMPS ECOULE ! OBJECTIF NON ATTEINT</b></color>\n" +
                            $"<b>SCORE : {score} / {target} pts</b>";
                    }
                }
                else
                {
                    header =
                        $"<b>BILAN DE CHASSE (MODE LIBRE)</b>\n" +
                        $"<b>SCORE FINAL : {score} pts</b>";
                }

                summaryStatsText.text =
                    $"{header}\n\n" +
                    $"• Gibier total : <b>{totalKills}</b>  (Cerfs: {CerfsHunted}, Sangliers: {SangliersHunted}, Lievres: {LievresHunted})\n" +
                    $"• Tirs critiques : <b>{CriticalKills}</b>\n" +
                    $"• Precision : <b>{AccuracyPercent:0}%</b> ({ShotsHit}/{ShotsFired})\n" +
                    $"• Tir le plus lointain : <b>{MaxKillDistance:0.0} m</b>";
            }

            summaryCanvas.SetActive(true);
        }

        OnSessionStatsChanged?.Invoke();
    }

    public void RestartSession()
    {
        if (gameSettings != null)
            gameSettings.ResetScore();

        if (animalSpawner != null)
            animalSpawner.RespawnAllAnimals();

        StartSession();
    }

    public void CloseSummary()
    {
        if (summaryCanvas != null)
            summaryCanvas.SetActive(false);
    }
}


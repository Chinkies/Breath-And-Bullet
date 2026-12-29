using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

public class GameMenuController : MonoBehaviour
{
    [Header("Données partagées")]
    public GameSettingsSO gameSettings;

    [Header("Menus & Déplacement")]
    public GameObject mainMenuCanvas;
    public GameObject activeHuntBanner;
    public GameObject settingsPanelCanvas;
    public GameObject gameplayRoot;
    public GameObject locomotionRoot;
    public Behaviour[] extraMovementComponents;

    [Header("Zone de départ & Véhicules")]
    public VRCarEnterExit[] vehicles;
    public StartGateAnimator startGate;
    public TMP_Text statusLabel;

    [Header("Contrôles UI")]
    public Slider animalCountSlider;
    public TMP_Text animalCountLabel;
    public Slider hitDifficultySlider;
    public TMP_Text hitDifficultyLabel;
    public Slider noiseSensitivitySlider;
    public TMP_Text noiseSensitivityLabel;
    public Toggle dynamicVignetteToggle;
    public Toggle timedModeToggle;

    [Header("Mode Libre / Chrono avec objectif")]
    public Button freeModeButton;
    public Button timedModeButton;
    public Image freeModeButtonBg;
    public Image timedModeButtonBg;
    public GameObject timedChallengeGroup;
    public GameObject freeModeHint;
    public Slider durationMinutesSlider;
    public TMP_Text durationMinutesLabel;
    public Slider targetScoreSlider;
    public TMP_Text targetScoreLabel;

    private static readonly Color ActiveFreeColor = new Color(0.16f, 0.56f, 0.36f, 1f);
    private static readonly Color ActiveTimedColor = new Color(0.76f, 0.52f, 0.14f, 1f);
    private static readonly Color InactiveModeColor = new Color(0.20f, 0.24f, 0.28f, 1f);

    void Awake()
    {
        SyncUIFromSettings();
    }

    void Start()
    {
        if (mainMenuCanvas != null) mainMenuCanvas.SetActive(true);
        if (activeHuntBanner != null) activeHuntBanner.SetActive(false);
        if (gameplayRoot != null) gameplayRoot.SetActive(false);
        if (statusLabel != null) statusLabel.text = "En attente de lancement...";
        SetMovementEnabled(false);
        SetVehiclesEnabled(false);
    }

    void OnEnable()
    {
        if (animalCountSlider != null)
            animalCountSlider.onValueChanged.AddListener(SetAnimalCount);
        if (hitDifficultySlider != null)
            hitDifficultySlider.onValueChanged.AddListener(SetHitDifficulty);
        if (noiseSensitivitySlider != null)
            noiseSensitivitySlider.onValueChanged.AddListener(SetNoiseSensitivity);
        if (dynamicVignetteToggle != null)
            dynamicVignetteToggle.onValueChanged.AddListener(SetDynamicVignette);
        if (timedModeToggle != null)
            timedModeToggle.onValueChanged.AddListener(SetTimedMode);
        if (freeModeButton != null)
            freeModeButton.onClick.AddListener(SelectFreeMode);
        if (timedModeButton != null)
            timedModeButton.onClick.AddListener(SelectTimedMode);
        if (durationMinutesSlider != null)
            durationMinutesSlider.onValueChanged.AddListener(SetDurationMinutes);
        if (targetScoreSlider != null)
            targetScoreSlider.onValueChanged.AddListener(SetTargetScore);
    }

    void OnDisable()
    {
        if (animalCountSlider != null)
            animalCountSlider.onValueChanged.RemoveListener(SetAnimalCount);
        if (hitDifficultySlider != null)
            hitDifficultySlider.onValueChanged.RemoveListener(SetHitDifficulty);
        if (noiseSensitivitySlider != null)
            noiseSensitivitySlider.onValueChanged.RemoveListener(SetNoiseSensitivity);
        if (dynamicVignetteToggle != null)
            dynamicVignetteToggle.onValueChanged.RemoveListener(SetDynamicVignette);
        if (timedModeToggle != null)
            timedModeToggle.onValueChanged.RemoveListener(SetTimedMode);
        if (freeModeButton != null)
            freeModeButton.onClick.RemoveListener(SelectFreeMode);
        if (timedModeButton != null)
            timedModeButton.onClick.RemoveListener(SelectTimedMode);
        if (durationMinutesSlider != null)
            durationMinutesSlider.onValueChanged.RemoveListener(SetDurationMinutes);
        if (targetScoreSlider != null)
            targetScoreSlider.onValueChanged.RemoveListener(SetTargetScore);
    }

    public void SyncUIFromSettings()
    {
        if (gameSettings == null) return;

        if (animalCountSlider != null)
        {
            animalCountSlider.wholeNumbers = true;
            animalCountSlider.minValue = 1;
            animalCountSlider.maxValue = 30;
            animalCountSlider.value = gameSettings.animalCount;
        }
        UpdateAnimalLabel(gameSettings.animalCount);

        if (hitDifficultySlider != null)
        {
            hitDifficultySlider.minValue = 0.5f;
            hitDifficultySlider.maxValue = 3f;
            hitDifficultySlider.value = gameSettings.hitDifficultyMultiplier;
        }
        UpdateHitDifficultyLabel(gameSettings.hitDifficultyMultiplier);

        if (noiseSensitivitySlider != null)
        {
            noiseSensitivitySlider.minValue = 0.2f;
            noiseSensitivitySlider.maxValue = 3f;
            noiseSensitivitySlider.value = gameSettings.noiseSensitivity;
        }
        UpdateNoiseSensitivityLabel(gameSettings.noiseSensitivity);

        if (dynamicVignetteToggle != null)
            dynamicVignetteToggle.isOn = gameSettings.enableDynamicVignette;

        if (timedModeToggle != null)
            timedModeToggle.isOn = gameSettings.timedHuntMode;

        int mins = Mathf.Clamp(Mathf.RoundToInt(gameSettings.huntDurationSeconds / 60f), 1, 10);
        if (durationMinutesSlider != null)
        {
            durationMinutesSlider.wholeNumbers = true;
            durationMinutesSlider.minValue = 1;
            durationMinutesSlider.maxValue = 10;
            durationMinutesSlider.value = mins;
        }
        if (durationMinutesLabel != null)
            durationMinutesLabel.text = $"Durée : {mins} min";

        int scoreSteps = Mathf.Clamp(Mathf.RoundToInt(gameSettings.targetScore / 100f), 2, 20);
        if (targetScoreSlider != null)
        {
            targetScoreSlider.wholeNumbers = true;
            targetScoreSlider.minValue = 2;
            targetScoreSlider.maxValue = 20;
            targetScoreSlider.value = scoreSteps;
        }
        if (targetScoreLabel != null)
            targetScoreLabel.text = $"Objectif : {scoreSteps * 100} pts";

        RefreshModeVisuals();
    }

    public void StartGame()
    {
        if (gameSettings != null) gameSettings.ResetScore();
        if (mainMenuCanvas != null) mainMenuCanvas.SetActive(false);
        if (activeHuntBanner != null) activeHuntBanner.SetActive(true);
        if (gameplayRoot != null) gameplayRoot.SetActive(true);
        if (statusLabel != null) statusLabel.text = "Chasse lancée !";

        SetMovementEnabled(true);
        SetVehiclesEnabled(true);

        if (startGate != null)
            startGate.OpenGate();

        if (HuntSessionManager.Instance != null)
            HuntSessionManager.Instance.StartSession();
    }

    public void ToggleSettingsPanel()
    {
        if (settingsPanelCanvas != null)
        {
            settingsPanelCanvas.SetActive(!settingsPanelCanvas.activeSelf);
            return;
        }

        if (mainMenuCanvas != null)
        {
            bool showMenu = !mainMenuCanvas.activeSelf;
            mainMenuCanvas.SetActive(showMenu);
            if (activeHuntBanner != null)
                activeHuntBanner.SetActive(!showMenu);
        }
    }

    public void SetAnimalCount(float value)
    {
        if (gameSettings == null) return;
        gameSettings.animalCount = Mathf.RoundToInt(value);
        UpdateAnimalLabel(gameSettings.animalCount);
        gameSettings.NotifySettingsChanged();
    }

    public void SetHitDifficulty(float value)
    {
        if (gameSettings == null) return;
        gameSettings.hitDifficultyMultiplier = value;
        UpdateHitDifficultyLabel(value);
        gameSettings.NotifySettingsChanged();
    }

    public void SetNoiseSensitivity(float value)
    {
        if (gameSettings == null) return;
        gameSettings.noiseSensitivity = value;
        UpdateNoiseSensitivityLabel(value);
        gameSettings.NotifySettingsChanged();
    }

    public void SetDynamicVignette(bool enabled)
    {
        if (gameSettings == null) return;
        gameSettings.enableDynamicVignette = enabled;
        gameSettings.NotifySettingsChanged();
    }

    public void SetTimedMode(bool enabled)
    {
        if (gameSettings == null) return;
        gameSettings.timedHuntMode = enabled;
        if (timedModeToggle != null && timedModeToggle.isOn != enabled)
            timedModeToggle.SetIsOnWithoutNotify(enabled);
        RefreshModeVisuals();
        gameSettings.NotifySettingsChanged();
    }

    public void SelectFreeMode()
    {
        SetTimedMode(false);
    }

    public void SelectTimedMode()
    {
        SetTimedMode(true);
    }

    public void SetDurationMinutes(float minutes)
    {
        if (gameSettings == null) return;
        int mins = Mathf.Clamp(Mathf.RoundToInt(minutes), 1, 10);
        gameSettings.huntDurationSeconds = mins * 60f;
        if (durationMinutesLabel != null)
            durationMinutesLabel.text = $"Durée : {mins} min";
        gameSettings.NotifySettingsChanged();
    }

    public void SetTargetScore(float stepsOf100)
    {
        if (gameSettings == null) return;
        int steps = Mathf.Clamp(Mathf.RoundToInt(stepsOf100), 2, 20);
        gameSettings.targetScore = steps * 100;
        if (targetScoreLabel != null)
            targetScoreLabel.text = $"Objectif : {gameSettings.targetScore} pts";
        gameSettings.NotifySettingsChanged();
    }

    private void RefreshModeVisuals()
    {
        bool timed = gameSettings != null && gameSettings.timedHuntMode;
        if (timedChallengeGroup != null)
            timedChallengeGroup.SetActive(timed);
        if (freeModeHint != null)
            freeModeHint.SetActive(!timed);
        if (freeModeButtonBg != null)
            freeModeButtonBg.color = !timed ? ActiveFreeColor : InactiveModeColor;
        if (timedModeButtonBg != null)
            timedModeButtonBg.color = timed ? ActiveTimedColor : InactiveModeColor;
    }

    private void SetVehiclesEnabled(bool enabled)
    {
        if (vehicles == null) return;
        for (int i = 0; i < vehicles.Length; i++)
        {
            if (vehicles[i] != null)
                vehicles[i].SetInteractionEnabled(enabled);
        }
    }

    private void SetMovementEnabled(bool enabled)
    {
        if (locomotionRoot != null)
            locomotionRoot.SetActive(enabled);

        LocomotionProvider[] providers = FindObjectsByType<LocomotionProvider>();
        for (int i = 0; i < providers.Length; i++)
        {
            providers[i].enabled = enabled;
        }

        if (extraMovementComponents != null)
        {
            for (int i = 0; i < extraMovementComponents.Length; i++)
            {
                if (extraMovementComponents[i] != null)
                    extraMovementComponents[i].enabled = enabled;
            }
        }
    }

    private void UpdateAnimalLabel(int count)
    {
        if (animalCountLabel != null)
            animalCountLabel.text = $"Animaux : {count}";
    }

    private void UpdateHitDifficultyLabel(float difficulty)
    {
        if (hitDifficultyLabel != null)
            hitDifficultyLabel.text = $"Difficulté tir : {difficulty:0.0}x";
    }

    private void UpdateNoiseSensitivityLabel(float sensitivity)
    {
        if (noiseSensitivityLabel != null)
            noiseSensitivityLabel.text = $"Bruit : {sensitivity:0.0}x";
    }
}
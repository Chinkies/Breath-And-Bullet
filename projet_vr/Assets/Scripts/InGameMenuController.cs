using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class InGameMenuController : MonoBehaviour
{
    [Header("Références Gameplay")]
    public GameSettingsSO gameSettings;
    public AnimalSpawnerManager animalSpawner;
    public ChestWeaponMenu chestWeaponMenu;
    public VRCarEnterExit buggyVehicle;
    public Transform cameraTransform;

    [Header("Menu Flottant In-Game")]
    public GameObject menuCanvas;
    public float spawnDistance = 1.15f;

    [Header("HUD Poignet Gauche")]
    public TMP_Text wristScoreText;
    public TMP_Text wristAliveText;
    public Image wristScoreBarFill;
    public Button wristToggleButton;

    [Header("En-tête Menu")]
    public TMP_Text headerScoreText;
    public TMP_Text headerAnimalsText;
    public TMP_Text headerWeaponText;
    public TMP_Text headerTimerText;
    public TMP_Text targetZoneLabel;

    [Header("Paramètres en direct")]
    public Slider animalCountSlider;
    public TMP_Text animalCountLabel;
    public Slider hitDifficultySlider;
    public TMP_Text hitDifficultyLabel;
    public Slider noiseSensitivitySlider;
    public TMP_Text noiseSensitivityLabel;
    public Toggle dynamicVignetteToggle;
    public Toggle realisticReloadToggle;

    [Header("Boutons Apparition & Actions")]
    public Button spawnCerfBtn;
    public Button spawnSanglierBtn;
    public Button spawnLievreBtn;
    public Button cycleZoneBtn;
    public Button respawnAllBtn;
    public Button clearDeadBtn;
    public Button recallBuggyBtn;
    public Button endSessionBtn;
    public Button closeMenuBtn;

    private int selectedZoneIndex = -1;
    private bool isSyncingUI;

    void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    void Start()
    {
        if (menuCanvas != null)
            menuCanvas.SetActive(false);

        SyncAllUI();
    }

    void OnEnable()
    {
        if (gameSettings != null)
        {
            gameSettings.OnScoreChanged += HandleScoreChanged;
            gameSettings.OnSettingsChanged += HandleSettingsChanged;
        }
        if (animalSpawner != null)
            animalSpawner.OnPopulationChanged += RefreshPopulationReadout;
        if (chestWeaponMenu != null)
            chestWeaponMenu.OnWeaponChanged += HandleWeaponChanged;

        if (wristToggleButton != null) wristToggleButton.onClick.AddListener(ToggleMenu);
        if (animalCountSlider != null) animalCountSlider.onValueChanged.AddListener(SetAnimalCount);
        if (hitDifficultySlider != null) hitDifficultySlider.onValueChanged.AddListener(SetHitDifficulty);
        if (noiseSensitivitySlider != null) noiseSensitivitySlider.onValueChanged.AddListener(SetNoiseSensitivity);
        if (dynamicVignetteToggle != null) dynamicVignetteToggle.onValueChanged.AddListener(SetDynamicVignette);
        if (realisticReloadToggle != null) realisticReloadToggle.onValueChanged.AddListener(SetRealisticReload);

        if (spawnCerfBtn != null) spawnCerfBtn.onClick.AddListener(SpawnCerf);
        if (spawnSanglierBtn != null) spawnSanglierBtn.onClick.AddListener(SpawnSanglier);
        if (spawnLievreBtn != null) spawnLievreBtn.onClick.AddListener(SpawnLievre);
        if (cycleZoneBtn != null) cycleZoneBtn.onClick.AddListener(CycleTargetZone);
        if (respawnAllBtn != null) respawnAllBtn.onClick.AddListener(RespawnAll);
        if (clearDeadBtn != null) clearDeadBtn.onClick.AddListener(ClearDead);
        if (recallBuggyBtn != null) recallBuggyBtn.onClick.AddListener(RecallBuggy);
        if (endSessionBtn != null) endSessionBtn.onClick.AddListener(EndHuntSession);
        if (closeMenuBtn != null) closeMenuBtn.onClick.AddListener(CloseMenu);
    }

    void OnDisable()
    {
        if (gameSettings != null)
        {
            gameSettings.OnScoreChanged -= HandleScoreChanged;
            gameSettings.OnSettingsChanged -= HandleSettingsChanged;
        }
        if (animalSpawner != null)
            animalSpawner.OnPopulationChanged -= RefreshPopulationReadout;
        if (chestWeaponMenu != null)
            chestWeaponMenu.OnWeaponChanged -= HandleWeaponChanged;

        if (wristToggleButton != null) wristToggleButton.onClick.RemoveListener(ToggleMenu);
        if (animalCountSlider != null) animalCountSlider.onValueChanged.RemoveListener(SetAnimalCount);
        if (hitDifficultySlider != null) hitDifficultySlider.onValueChanged.RemoveListener(SetHitDifficulty);
        if (noiseSensitivitySlider != null) noiseSensitivitySlider.onValueChanged.RemoveListener(SetNoiseSensitivity);
        if (dynamicVignetteToggle != null) dynamicVignetteToggle.onValueChanged.RemoveListener(SetDynamicVignette);
        if (realisticReloadToggle != null) realisticReloadToggle.onValueChanged.RemoveListener(SetRealisticReload);

        if (spawnCerfBtn != null) spawnCerfBtn.onClick.RemoveListener(SpawnCerf);
        if (spawnSanglierBtn != null) spawnSanglierBtn.onClick.RemoveListener(SpawnSanglier);
        if (spawnLievreBtn != null) spawnLievreBtn.onClick.RemoveListener(SpawnLievre);
        if (cycleZoneBtn != null) cycleZoneBtn.onClick.RemoveListener(CycleTargetZone);
        if (respawnAllBtn != null) respawnAllBtn.onClick.RemoveListener(RespawnAll);
        if (clearDeadBtn != null) clearDeadBtn.onClick.RemoveListener(ClearDead);
        if (recallBuggyBtn != null) recallBuggyBtn.onClick.RemoveListener(RecallBuggy);
        if (endSessionBtn != null) endSessionBtn.onClick.RemoveListener(EndHuntSession);
        if (closeMenuBtn != null) closeMenuBtn.onClick.RemoveListener(CloseMenu);
    }

    void Update()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.mKey.wasPressedThisFrame)
        {
            ToggleMenu();
        }

        UpdateTimerDisplay();
    }

    private void UpdateTimerDisplay()
    {
        if (HuntSessionManager.Instance == null || gameSettings == null) return;

        if (gameSettings.timedHuntMode && HuntSessionManager.Instance.IsSessionActive)
        {
            int secs = Mathf.CeilToInt(HuntSessionManager.Instance.RemainingTime);
            int mins = secs / 60;
            int rem = secs % 60;
            string formatted = $"{mins:00}:{rem:00}";
            if (headerTimerText != null) headerTimerText.text = $"CHRONO : {formatted}";
            if (wristAliveText != null && animalSpawner != null)
                wristAliveText.text = $"Gibier: {animalSpawner.AliveCount} | {formatted}";
        }
        else if (headerTimerText != null)
        {
            headerTimerText.text = "MODE : Libre";
        }
    }

    public void ToggleMenu()
    {
        if (menuCanvas == null) return;
        if (menuCanvas.activeSelf)
            CloseMenu();
        else
            OpenMenu();
    }

    public void OpenMenu()
    {
        if (menuCanvas == null) return;

        if (cameraTransform != null)
        {
            Vector3 flatForward = new Vector3(cameraTransform.forward.x, 0f, cameraTransform.forward.z);
            if (flatForward.sqrMagnitude < 0.001f)
                flatForward = Vector3.forward;
            flatForward.Normalize();

            menuCanvas.transform.position = cameraTransform.position + flatForward * spawnDistance + Vector3.down * 0.05f;
            menuCanvas.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
        }

        menuCanvas.SetActive(true);
        SyncAllUI();
    }

    public void CloseMenu()
    {
        if (menuCanvas != null)
            menuCanvas.SetActive(false);
    }

    public void SyncAllUI()
    {
        isSyncingUI = true;

        if (gameSettings != null)
        {
            if (animalCountSlider != null)
            {
                animalCountSlider.wholeNumbers = true;
                animalCountSlider.minValue = 1;
                animalCountSlider.maxValue = 30;
                animalCountSlider.value = gameSettings.animalCount;
            }
            if (animalCountLabel != null)
                animalCountLabel.text = $"Animaux cibles : {gameSettings.animalCount}";

            if (hitDifficultySlider != null)
            {
                hitDifficultySlider.minValue = 0.5f;
                hitDifficultySlider.maxValue = 3f;
                hitDifficultySlider.value = gameSettings.hitDifficultyMultiplier;
            }
            if (hitDifficultyLabel != null)
                hitDifficultyLabel.text = $"Difficulte tir : {gameSettings.hitDifficultyMultiplier:0.0}x";

            if (noiseSensitivitySlider != null)
            {
                noiseSensitivitySlider.minValue = 0.2f;
                noiseSensitivitySlider.maxValue = 3f;
                noiseSensitivitySlider.value = gameSettings.noiseSensitivity;
            }
            if (noiseSensitivityLabel != null)
                noiseSensitivityLabel.text = $"Sensibilite bruit : {gameSettings.noiseSensitivity:0.0}x";

            if (dynamicVignetteToggle != null)
                dynamicVignetteToggle.isOn = gameSettings.enableDynamicVignette;

            if (realisticReloadToggle != null)
                realisticReloadToggle.isOn = gameSettings.realisticWeaponReload;

            HandleScoreChanged(gameSettings.Score);
        }

        RefreshPopulationReadout();
        HandleWeaponChanged(chestWeaponMenu != null ? chestWeaponMenu.EquippedWeaponName : "Aucune");
        RefreshZoneLabel();
        UpdateTimerDisplay();

        isSyncingUI = false;
    }

    public void SetAnimalCount(float value)
    {
        if (isSyncingUI || gameSettings == null) return;
        gameSettings.animalCount = Mathf.RoundToInt(value);
        if (animalCountLabel != null)
            animalCountLabel.text = $"Animaux cibles : {gameSettings.animalCount}";
        gameSettings.NotifySettingsChanged();
    }

    public void SetHitDifficulty(float value)
    {
        if (isSyncingUI || gameSettings == null) return;
        gameSettings.hitDifficultyMultiplier = value;
        if (hitDifficultyLabel != null)
            hitDifficultyLabel.text = $"Difficulte tir : {value:0.0}x";
        gameSettings.NotifySettingsChanged();
    }

    public void SetNoiseSensitivity(float value)
    {
        if (isSyncingUI || gameSettings == null) return;
        gameSettings.noiseSensitivity = value;
        if (noiseSensitivityLabel != null)
            noiseSensitivityLabel.text = $"Sensibilite bruit : {value:0.0}x";
        gameSettings.NotifySettingsChanged();
    }

    public void SetDynamicVignette(bool enabled)
    {
        if (isSyncingUI || gameSettings == null) return;
        gameSettings.enableDynamicVignette = enabled;
        gameSettings.NotifySettingsChanged();
    }

    public void SetRealisticReload(bool enabled)
    {
        if (isSyncingUI || gameSettings == null) return;
        gameSettings.realisticWeaponReload = enabled;
        gameSettings.realisticMauserReload = enabled;
        gameSettings.NotifySettingsChanged();
    }

    public void SpawnCerf()
    {
        if (animalSpawner != null)
            animalSpawner.SpawnSpeciesInZone(selectedZoneIndex, AnimalAI.AnimalSpecies.Cerf);
    }

    public void SpawnSanglier()
    {
        if (animalSpawner != null)
            animalSpawner.SpawnSpeciesInZone(selectedZoneIndex, AnimalAI.AnimalSpecies.Sanglier);
    }

    public void SpawnLievre()
    {
        if (animalSpawner != null)
            animalSpawner.SpawnSpeciesInZone(selectedZoneIndex, AnimalAI.AnimalSpecies.Lievre);
    }

    public void CycleTargetZone()
    {
        int zoneCount = (animalSpawner != null && animalSpawner.zoneCenters != null) ? animalSpawner.zoneCenters.Length : 3;
        selectedZoneIndex++;
        if (selectedZoneIndex >= zoneCount)
            selectedZoneIndex = -1;
        RefreshZoneLabel();
    }

    public void RespawnAll()
    {
        if (animalSpawner != null)
            animalSpawner.RespawnAllAnimals();
    }

    public void ClearDead()
    {
        if (animalSpawner != null)
            animalSpawner.ClearDeadAnimals();
    }

    public void EndHuntSession()
    {
        CloseMenu();
        if (HuntSessionManager.Instance != null)
            HuntSessionManager.Instance.EndSession();
    }

    public void RecallBuggy()
    {
        if (buggyVehicle == null || buggyVehicle.IsInCar || cameraTransform == null) return;

        Vector3 flatForward = new Vector3(cameraTransform.forward.x, 0f, cameraTransform.forward.z);
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Vector3 targetPos = cameraTransform.position + flatForward * 4.5f;
        targetPos.y = 0.08f;

        Rigidbody rb = buggyVehicle.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        buggyVehicle.transform.position = targetPos;
        Vector3 perpendicular = Vector3.Cross(Vector3.up, flatForward);
        buggyVehicle.transform.rotation = Quaternion.LookRotation(perpendicular, Vector3.up);
    }

    private void HandleScoreChanged(int score)
    {
        bool isTimed = gameSettings != null && gameSettings.timedHuntMode;
        int target = gameSettings != null ? Mathf.Max(1, gameSettings.targetScore) : 500;

        if (wristScoreText != null)
            wristScoreText.text = isTimed ? $"Score : {score}/{target}" : $"Score : {score}";
        if (headerScoreText != null)
            headerScoreText.text = isTimed ? $"SCORE : {score} / {target} pts" : $"SCORE : {score} pts";

        if (wristScoreBarFill != null)
        {
            if (isTimed)
            {
                wristScoreBarFill.fillAmount = Mathf.Clamp01(score / (float)target);
            }
            else
            {
                wristScoreBarFill.fillAmount = score <= 0 ? 0f : ((score % 500 == 0) ? 1f : (score % 500) / 500f);
            }
        }
    }

    private void HandleSettingsChanged()
    {
        if (!isSyncingUI && menuCanvas != null && menuCanvas.activeSelf)
            SyncAllUI();
    }

    private void RefreshPopulationReadout()
    {
        int alive = animalSpawner != null ? animalSpawner.AliveCount : 0;
        int hunted = animalSpawner != null ? animalSpawner.HuntedTotal : 0;

        if (wristAliveText != null && (gameSettings == null || !gameSettings.timedHuntMode))
            wristAliveText.text = $"Gibier : {alive}";
        if (headerAnimalsText != null)
            headerAnimalsText.text = $"VIVANTS : {alive}  |  CHASSES : {hunted}";
    }

    private void HandleWeaponChanged(string weaponName)
    {
        if (headerWeaponText != null)
            headerWeaponText.text = $"ARME : {weaponName}";
    }

    private void RefreshZoneLabel()
    {
        if (targetZoneLabel == null) return;
        switch (selectedZoneIndex)
        {
            case 0:
                targetZoneLabel.text = "Zone cible : 1 - Clairiere des Cerfs";
                break;
            case 1:
                targetZoneLabel.text = "Zone cible : 2 - Vallee du Lac";
                break;
            case 2:
                targetZoneLabel.text = "Zone cible : 3 - Crete des Pins";
                break;
            default:
                targetZoneLabel.text = "Zone cible : Auto (Plus proche)";
                break;
        }
    }
}

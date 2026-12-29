using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CarDashboardUI : MonoBehaviour
{
    [Header("Références Véhicule")]
    public VRCarController carController;
    public VRCarEnterExit carEnterExit;

    [Header("Éléments UI")]
    public TMP_Text speedText;
    public Button exitButton;

    void OnEnable()
    {
        if (exitButton != null)
            exitButton.onClick.AddListener(HandleExitClicked);
    }

    void OnDisable()
    {
        if (exitButton != null)
            exitButton.onClick.RemoveListener(HandleExitClicked);
    }

    void Update()
    {
        if (speedText != null && carController != null)
        {
            speedText.text = $"{Mathf.RoundToInt(carController.CurrentSpeedKmh)} km/h";
        }
    }

    private void HandleExitClicked()
    {
        if (carEnterExit != null)
            carEnterExit.ExitCar();
    }
}


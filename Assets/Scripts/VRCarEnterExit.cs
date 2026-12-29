using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRSimpleInteractable))]
public class VRCarEnterExit : MonoBehaviour
{
    [Header("Joueur & Locomotion")]
    public Transform xrOrigin;
    public Transform cameraTransform; // Glisse ta Main Camera ici
    public GameObject locomotionRoot;

    [Header("Voiture")]
    public VRCarController carController;
    public Transform seatAnchor; // À placer au niveau de la TÊTE du conducteur
    public Transform exitAnchor; // À placer au SOL à côté de la portière

    [Header("UI & Accès")]
    public bool canInteract = true;
    public GameObject exteriorPrompt;
    public GameObject interiorDashboard;
    public InputActionProperty exitInput;

    private XRSimpleInteractable interactable;
    private CharacterController characterController;
    private bool isInCar = false;

    public bool IsInCar => isInCar;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (xrOrigin != null)
            characterController = xrOrigin.GetComponent<CharacterController>();
    }

    void Start()
    {
        if (carController != null)
            carController.enabled = false;

        if (interiorDashboard != null)
            interiorDashboard.SetActive(false);

        RefreshExteriorPrompt();
        if (interactable != null && !isInCar)
            interactable.enabled = canInteract;
    }

    void OnEnable()
    {
        if (interactable != null)
            interactable.selectEntered.AddListener(OnToggleCar);
        exitInput.action?.Enable();
    }

    void OnDisable()
    {
        if (interactable != null)
            interactable.selectEntered.RemoveListener(OnToggleCar);
    }

    void Update()
    {
        if (isInCar && exitInput.action != null && exitInput.action.WasPressedThisFrame())
        {
            ExitCar();
        }
    }

    public void SetInteractionEnabled(bool enabled)
    {
        canInteract = enabled;
        if (interactable != null && !isInCar)
            interactable.enabled = enabled;
        RefreshExteriorPrompt();
    }

    private void RefreshExteriorPrompt()
    {
        if (exteriorPrompt != null)
            exteriorPrompt.SetActive(canInteract && !isInCar);
    }

    private void OnToggleCar(SelectEnterEventArgs args)
    {
        if (!isInCar && !canInteract) return;

        if (isInCar)
            ExitCar();
        else
            EnterCar();
    }

    public void EnterCar()
    {
        if (isInCar || xrOrigin == null || seatAnchor == null) return;

        isInCar = true;

        if (locomotionRoot != null)
            locomotionRoot.SetActive(false);

        if (characterController != null)
            characterController.enabled = false;

        // Attache le joueur au siège
        xrOrigin.SetParent(seatAnchor);

        if (cameraTransform != null)
        {
            // 1. Aligne la direction du regard (Y) avec celle du SeatAnchor (face au volant)
            float yRotationDiff = Mathf.DeltaAngle(cameraTransform.eulerAngles.y, seatAnchor.eulerAngles.y);
            xrOrigin.Rotate(0f, yRotationDiff, 0f, Space.World);

            // 2. Recale ensuite la position des yeux pile sur SeatAnchor
            Vector3 cameraOffset = cameraTransform.position - xrOrigin.position;
            xrOrigin.position = seatAnchor.position - cameraOffset;
        }
        else
        {
            xrOrigin.localRotation = Quaternion.identity;
            xrOrigin.localPosition = Vector3.zero;
        }

        if (carController != null)
            carController.enabled = true;

        // Empêche la saisie du volant ou de l'intérieur de déclencher une sortie accidentelle
        if (interactable != null)
            interactable.enabled = false;

        if (interiorDashboard != null)
            interiorDashboard.SetActive(true);

        RefreshExteriorPrompt();
    }

    public void ExitCar()
    {
        if (!isInCar || xrOrigin == null || exitAnchor == null) return;

        isInCar = false;

        if (carController != null)
        {
            carController.StopImmediately();
            carController.enabled = false;
        }

        if (interiorDashboard != null)
            interiorDashboard.SetActive(false);

        xrOrigin.SetParent(null);
        xrOrigin.rotation = Quaternion.Euler(0f, exitAnchor.eulerAngles.y, 0f);

        Vector3 targetGroundPos = exitAnchor.position;
        if (Physics.Raycast(exitAnchor.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            targetGroundPos = hit.point + Vector3.up * 0.02f;
        }

        // Compense uniquement le décalage horizontal (X, Z) pour garder les pieds au sol sur ExitAnchor
        if (cameraTransform != null)
        {
            Vector3 horizontalOffset = cameraTransform.position - xrOrigin.position;
            horizontalOffset.y = 0f;
            xrOrigin.position = targetGroundPos - horizontalOffset;
        }
        else
        {
            xrOrigin.position = targetGroundPos;
        }

        if (characterController != null)
            characterController.enabled = true;

        if (locomotionRoot != null)
            locomotionRoot.SetActive(true);

        if (interactable != null)
            interactable.enabled = canInteract;

        RefreshExteriorPrompt();
    }
}
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class SniperScopeController : MonoBehaviour
{
    [Header("Lunette Optique")]
    public Camera scopeCamera;
    public GameObject scopeLensObj;
    public GameObject reticleObj;
    public float scopeFov = 14f;

    private XRGrabInteractable grabInteractable;

    void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
        if (scopeCamera != null)
            scopeCamera.fieldOfView = scopeFov;
    }

    void Start()
    {
        UpdateScopeActive(grabInteractable != null && grabInteractable.isSelected);
    }

    void OnEnable()
    {
        if (grabInteractable != null)
        {
            grabInteractable.selectEntered.AddListener(OnWeaponGrabbed);
            grabInteractable.selectExited.AddListener(OnWeaponReleased);
        }
    }

    void OnDisable()
    {
        if (grabInteractable != null)
        {
            grabInteractable.selectEntered.RemoveListener(OnWeaponGrabbed);
            grabInteractable.selectExited.RemoveListener(OnWeaponReleased);
        }
        UpdateScopeActive(false);
    }

    private void OnWeaponGrabbed(SelectEnterEventArgs args)
    {
        UpdateScopeActive(true);
    }

    private void OnWeaponReleased(SelectExitEventArgs args)
    {
        UpdateScopeActive(grabInteractable != null && grabInteractable.isSelected);
    }

    private void UpdateScopeActive(bool active)
    {
        if (scopeCamera != null)
        {
            scopeCamera.fieldOfView = scopeFov;
            scopeCamera.enabled = active;
        }
        if (reticleObj != null)
            reticleObj.SetActive(active);
    }
}


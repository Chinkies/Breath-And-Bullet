using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRSimpleInteractable))]
public class AmmoPouch : MonoBehaviour
{
    [Header("Références")]
    public Transform cameraTransform;
    public ChestWeaponMenu chestWeaponMenu;
    public GameObject cartridgePrefab;
    public GameObject shotgunShellPrefab;
    public GameObject winchesterCartridgePrefab;
    public Vector3 pouchOffset = new Vector3(-0.18f, -0.46f, 0.16f);

    private XRSimpleInteractable interactable;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (chestWeaponMenu == null)
            chestWeaponMenu = FindAnyObjectByType<ChestWeaponMenu>();
    }

    void Start()
    {
        Collider pouchCol = GetComponent<Collider>();
        CharacterController playerCc = FindAnyObjectByType<CharacterController>();
        if (pouchCol != null && playerCc != null)
            Physics.IgnoreCollision(pouchCol, playerCc, true);
    }

    void OnEnable()
    {
        if (interactable != null)
            interactable.selectEntered.AddListener(OnPullCartridge);
    }

    void OnDisable()
    {
        if (interactable != null)
            interactable.selectEntered.RemoveListener(OnPullCartridge);
    }

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        Vector3 flatForward = new Vector3(cameraTransform.forward.x, 0f, cameraTransform.forward.z);
        if (flatForward.sqrMagnitude > 0.001f)
        {
            Quaternion flatRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            transform.rotation = flatRot;
            transform.position = cameraTransform.position + flatRot * pouchOffset;
        }
        else
        {
            transform.position = cameraTransform.position + pouchOffset;
        }
    }

    private GameObject ResolveAmmoPrefab()
    {
        string activeWeaponName = FindHeldWeaponName();
        if (string.IsNullOrEmpty(activeWeaponName) && chestWeaponMenu != null)
            activeWeaponName = chestWeaponMenu.EquippedWeaponName;

        if (!string.IsNullOrEmpty(activeWeaponName))
        {
            if ((activeWeaponName.Contains("12G") || activeWeaponName.Contains("Fusil")) && shotgunShellPrefab != null)
                return shotgunShellPrefab;
            if (activeWeaponName.Contains("Winchester") && winchesterCartridgePrefab != null)
                return winchesterCartridgePrefab;
        }
        return cartridgePrefab;
    }

    private string FindHeldWeaponName()
    {
        if (chestWeaponMenu == null) return null;

        string found = GetHeldWeaponName(chestWeaponMenu.targetHandInteractor as IXRSelectInteractor);
        if (!string.IsNullOrEmpty(found)) return found;

        return GetHeldWeaponName(chestWeaponMenu.secondaryHandInteractor as IXRSelectInteractor);
    }

    private static string GetHeldWeaponName(IXRSelectInteractor interactor)
    {
        if (interactor == null || !interactor.hasSelection) return null;

        IXRSelectInteractable selected = interactor.firstInteractableSelected;
        if (selected != null && selected.transform != null &&
            selected.transform.TryGetComponent<SniperShoot>(out SniperShoot shoot))
        {
            return shoot.weaponName;
        }
        return null;
    }

    private void OnPullCartridge(SelectEnterEventArgs args)
    {
        GameObject prefabToSpawn = ResolveAmmoPrefab();
        if (prefabToSpawn == null || args.interactorObject == null) return;

        if (chestWeaponMenu != null)
            chestWeaponMenu.SuppressTouchBriefly(1.0f);

        IXRSelectInteractor hand = args.interactorObject;
        if (hand is NearFarInteractor nfBefore &&
            nfBefore.interactionAttachController != null &&
            nfBefore.interactionAttachController.hasOffset)
        {
            nfBefore.interactionAttachController.ResetOffset();
        }

        Transform attachTf = hand.GetAttachTransform(interactable);
        Vector3 spawnPos = attachTf != null ? attachTf.position : (hand.transform != null ? hand.transform.position : transform.position);
        Quaternion spawnRot = attachTf != null ? attachTf.rotation : (hand.transform != null ? hand.transform.rotation : transform.rotation);

        if (interactable != null && interactable.interactionManager != null)
            interactable.interactionManager.SelectExit(hand, (IXRSelectInteractable)interactable);

        GameObject cart = Instantiate(prefabToSpawn, spawnPos, spawnRot);

        if (interactable != null &&
            interactable.interactionManager != null &&
            cart.TryGetComponent<IXRSelectInteractable>(out IXRSelectInteractable cartInteractable))
        {
            interactable.interactionManager.SelectEnter(hand, cartInteractable);
        }

        if (hand is NearFarInteractor nfAfter &&
            nfAfter.interactionAttachController != null &&
            nfAfter.interactionAttachController.hasOffset)
        {
            nfAfter.interactionAttachController.ResetOffset();
        }
    }
}

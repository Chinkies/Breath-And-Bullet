using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class ChestWeaponMenu : MonoBehaviour
{
    [Header("UI & Caméra")]
    public GameObject menuCanvas;
    public Transform cameraTransform;
    public TMP_Text equippedWeaponLabel;

    [Header("Prefabs d'armes")]
    public GameObject sniperPrefab;
    public GameObject shotgunPrefab;
    public GameObject carbinePrefab;
    public GameObject pistolPrefab;

    [Header("Données & Direct Touch")]
    public GameSettingsSO gameSettings;
    public Transform leftHandTransform;
    public Transform rightHandTransform;
    public Transform ammoPouchTransform;
    public Vector3 chestOffset = new Vector3(0f, -0.34f, 0.16f);
    public float directTouchRadius = 0.17f;
    public float pouchSafeRadius = 0.18f;
    public float touchCooldown = 0.65f;

    [Header("Point d'apparition / Mains")]
    public Transform spawnPoint;
    public XRBaseInteractor targetHandInteractor;    // Main droite (poignée / gâchette)
    public XRBaseInteractor secondaryHandInteractor; // Main gauche (référence optionnelle)

    public string EquippedWeaponName { get; private set; } = "Aucune";
    public event Action<string> OnWeaponChanged;

    private XRSimpleInteractable interactable;
    private GameObject currentSpawnedWeapon;
    private bool isOpen;
    private bool wasHandInside;
    private float nextTouchAllowedTime;
    private float suppressTouchUntil;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
        if (ammoPouchTransform == null)
        {
            AmmoPouch pouch = FindAnyObjectByType<AmmoPouch>();
            if (pouch != null)
                ammoPouchTransform = pouch.transform;
        }
    }

    void Start()
    {
        if (menuCanvas != null)
            menuCanvas.SetActive(false);

        Collider chestCol = GetComponent<Collider>();
        CharacterController playerCc = FindAnyObjectByType<CharacterController>();
        if (chestCol != null && playerCc != null)
            Physics.IgnoreCollision(chestCol, playerCc, true);

        UpdateWeaponLabel();
    }

    void OnEnable()
    {
        if (interactable != null)
            interactable.selectEntered.AddListener(ToggleMenu);
    }

    void OnDisable()
    {
        if (interactable != null)
            interactable.selectEntered.RemoveListener(ToggleMenu);
    }

    void Update()
    {
        CheckDirectTouch();

        if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
        {
            ToggleMenuPublic();
        }
    }

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        Vector3 flatForward = new Vector3(cameraTransform.forward.x, 0f, cameraTransform.forward.z);
        if (flatForward.sqrMagnitude > 0.001f)
        {
            Quaternion flatRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            transform.rotation = flatRot;
            transform.position = cameraTransform.position + flatRot * chestOffset;
        }
        else
        {
            transform.position = cameraTransform.position + chestOffset;
        }
    }

    public void SuppressTouchBriefly(float duration = 1.0f)
    {
        suppressTouchUntil = Mathf.Max(suppressTouchUntil, Time.time + duration);
        wasHandInside = true;
    }

    private void CheckDirectTouch()
    {
        if (Time.time < suppressTouchUntil)
        {
            wasHandInside = false;
            return;
        }

        bool leftNear = IsFreeHandTouchingChest(leftHandTransform, secondaryHandInteractor);
        bool rightNear = IsFreeHandTouchingChest(rightHandTransform, targetHandInteractor);
        bool isInside = leftNear || rightNear;

        if (isInside && !wasHandInside && Time.time >= nextTouchAllowedTime)
        {
            nextTouchAllowedTime = Time.time + touchCooldown;
            ToggleMenuPublic();
        }

        wasHandInside = isInside;
    }

    private bool IsFreeHandTouchingChest(Transform handTransform, XRBaseInteractor handInteractor)
    {
        if (handTransform == null) return false;

        if (handInteractor is IXRSelectInteractor sel && sel.hasSelection)
            return false;

        float distToChest = Vector3.Distance(transform.position, handTransform.position);
        if (ammoPouchTransform != null)
        {
            float distToPouch = Vector3.Distance(handTransform.position, ammoPouchTransform.position);
            if (distToPouch <= pouchSafeRadius || distToPouch < distToChest)
                return false;
        }

        return distToChest <= directTouchRadius;
    }

    private void ToggleMenu(SelectEnterEventArgs args)
    {
        if (Time.time < suppressTouchUntil) return;

        if (args.interactorObject != null && args.interactorObject.transform != null && ammoPouchTransform != null)
        {
            Vector3 handPos = args.interactorObject.transform.position;
            if (Vector3.Distance(handPos, ammoPouchTransform.position) < Vector3.Distance(handPos, transform.position))
                return;
        }

        ToggleMenuPublic();
    }

    public void ToggleMenuPublic()
    {
        isOpen = !isOpen;
        if (menuCanvas != null)
            menuCanvas.SetActive(isOpen);
    }

    public void SelectSniper()
    {
        SpawnWeapon(sniperPrefab, "Mauser 98K");
        CloseMenu();
    }

    public void SelectShotgun()
    {
        SpawnWeapon(shotgunPrefab, "Fusil 12G");
        CloseMenu();
    }

    public void SelectCarbine()
    {
        GameObject prefab = carbinePrefab != null ? carbinePrefab : pistolPrefab;
        SpawnWeapon(prefab, "Winchester .308");
        CloseMenu();
    }

    public void SelectPistol()
    {
        SelectCarbine();
    }

    public void HolsterWeapon()
    {
        DestroyCurrentWeapon();
        EquippedWeaponName = "Aucune";
        UpdateWeaponLabel();
        OnWeaponChanged?.Invoke(EquippedWeaponName);
        CloseMenu();
    }

    public void CloseMenu()
    {
        isOpen = false;
        if (menuCanvas != null)
            menuCanvas.SetActive(false);
    }

    private void SpawnWeapon(GameObject prefab, string displayName)
    {
        if (prefab == null) return;

        DestroyCurrentWeapon();

        Vector3 pos = targetHandInteractor != null
            ? targetHandInteractor.transform.position
            : (spawnPoint != null ? spawnPoint.position : (transform.position + transform.forward * 0.4f));
        Quaternion rot = targetHandInteractor != null
            ? targetHandInteractor.transform.rotation
            : (spawnPoint != null ? spawnPoint.rotation : transform.rotation);

        currentSpawnedWeapon = Instantiate(prefab, pos, rot);

        SniperShoot shootComp = currentSpawnedWeapon.GetComponent<SniperShoot>();
        if (shootComp != null && shootComp.gameSettings == null && gameSettings != null)
            shootComp.gameSettings = gameSettings;

        MauserBoltReload boltComp = currentSpawnedWeapon.GetComponent<MauserBoltReload>();
        if (boltComp != null && boltComp.gameSettings == null && gameSettings != null)
            boltComp.gameSettings = gameSettings;

        ShotgunBreakReload sgComp = currentSpawnedWeapon.GetComponent<ShotgunBreakReload>();
        if (sgComp != null && sgComp.gameSettings == null && gameSettings != null)
            sgComp.gameSettings = gameSettings;

        WinchesterLeverReload winComp = currentSpawnedWeapon.GetComponent<WinchesterLeverReload>();
        if (winComp != null && winComp.gameSettings == null && gameSettings != null)
            winComp.gameSettings = gameSettings;

        // Saisie propre dans la main droite uniquement ; la main gauche attrape le fût (Attach_Manche) librement.
        if (currentSpawnedWeapon.TryGetComponent<IXRSelectInteractable>(out IXRSelectInteractable selectInteractable))
        {
            if (targetHandInteractor != null &&
                targetHandInteractor.interactionManager != null &&
                targetHandInteractor is IXRSelectInteractor primarySelect)
            {
                targetHandInteractor.interactionManager.SelectEnter(primarySelect, selectInteractable);
            }
        }

        EquippedWeaponName = displayName;
        UpdateWeaponLabel();
        OnWeaponChanged?.Invoke(EquippedWeaponName);
    }

    private void DestroyCurrentWeapon()
    {
        if (currentSpawnedWeapon == null) return;

        if (currentSpawnedWeapon.TryGetComponent<IXRSelectInteractable>(out IXRSelectInteractable selectInteractable))
        {
            if (selectInteractable.interactorsSelecting != null)
            {
                for (int i = selectInteractable.interactorsSelecting.Count - 1; i >= 0; i--)
                {
                    IXRSelectInteractor holdingInteractor = selectInteractable.interactorsSelecting[i];
                    if (holdingInteractor != null && targetHandInteractor != null && targetHandInteractor.interactionManager != null)
                        targetHandInteractor.interactionManager.SelectExit(holdingInteractor, selectInteractable);
                }
            }
            ReleaseInteractor(targetHandInteractor, selectInteractable);
            ReleaseInteractor(secondaryHandInteractor, selectInteractable);
        }

        Destroy(currentSpawnedWeapon);
        currentSpawnedWeapon = null;
    }

    private void ReleaseInteractor(XRBaseInteractor interactor, IXRSelectInteractable interactableObj)
    {
        if (interactor == null || interactor.interactionManager == null) return;
        if (interactor is IXRSelectInteractor selectInteractor && selectInteractor.isSelectActive)
        {
            interactor.interactionManager.SelectExit(selectInteractor, interactableObj);
        }
    }

    private void UpdateWeaponLabel()
    {
        if (equippedWeaponLabel != null)
            equippedWeaponLabel.text = $"Equipee : {EquippedWeaponName}";
    }
}

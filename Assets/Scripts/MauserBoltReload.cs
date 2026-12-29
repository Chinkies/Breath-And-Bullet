using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class MauserBoltReload : MonoBehaviour, IWeaponReloadable
{
    [Header("Réglages & Culasse")]
    public GameSettingsSO gameSettings;
    public Transform boltSlider;
    public XRSimpleInteractable boltHandleInteractable;
    public Transform chamberPoint;
    public GameObject chamberVisualRound;
    public Renderer statusLedRenderer;
    public GameObject spentCasingPrefab;

    [Header("Course de la culasse (local X)")]
    public float closedLocalX = 0f;
    public float openLocalX = -0.11f;
    public float chamberSnapRadius = 0.12f;
    public bool startChambered = true;

    public bool IsBoltOpen => isBoltOpen;
    public bool HasLiveRound => hasLiveRound;

    private bool isBoltOpen;
    private bool hasLiveRound;
    private bool hasSpentCasing;
    private IXRSelectInteractor grabbingInteractor;
    private float grabHandStartX;
    private float grabBoltStartX;

    private AudioSource audioSource;
    private MaterialPropertyBlock ledPropBlock;
    private readonly Collider[] cartBuffer = new Collider[16];

    private static AudioClip boltOpenClip;
    private static AudioClip boltCloseClip;
    private static AudioClip insertRoundClip;
    private static AudioClip dryFireClip;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
        }
        ledPropBlock = new MaterialPropertyBlock();

        hasLiveRound = startChambered;
        isBoltOpen = false;
        hasSpentCasing = false;
    }

    void Start()
    {
        SyncVisualState();
    }

    void OnEnable()
    {
        if (boltHandleInteractable != null)
        {
            boltHandleInteractable.selectEntered.AddListener(OnBoltGrabbed);
            boltHandleInteractable.selectExited.AddListener(OnBoltReleased);
        }
    }

    void OnDisable()
    {
        if (boltHandleInteractable != null)
        {
            boltHandleInteractable.selectEntered.RemoveListener(OnBoltGrabbed);
            boltHandleInteractable.selectExited.RemoveListener(OnBoltReleased);
        }
        grabbingInteractor = null;
    }

    void Update()
    {
        HandleBoltDrag();
        CheckChamberInsertion();

        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            XRGrabInteractable gunGrab = GetComponent<XRGrabInteractable>();
            if (gunGrab != null && gunGrab.isSelected)
                SimulatorQuickCycle();
        }
    }

    private bool IsRealisticReloadEnabled()
    {
        if (gameSettings == null) return true;
        return gameSettings.realisticMauserReload && gameSettings.realisticWeaponReload;
    }

    public bool CanFire()
    {
        if (!IsRealisticReloadEnabled())
            return true;

        return !isBoltOpen && hasLiveRound;
    }

    public void NotifyShotFired()
    {
        if (!IsRealisticReloadEnabled())
            return;

        hasLiveRound = false;
        hasSpentCasing = true;
        SyncVisualState();
    }

    public void PlayDryFireClick()
    {
        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref dryFireClip, "DryFire", 1400f, 0.06f));
    }

    public string GetAmmoStatusText()
    {
        if (!IsRealisticReloadEnabled()) return "Auto";
        if (!isBoltOpen && hasLiveRound) return "1/1 Pret";
        if (isBoltOpen && !hasLiveRound) return "Culasse ouverte (0/1)";
        if (isBoltOpen && hasLiveRound) return "Fermer culasse";
        return "0/1 (Tirer culasse)";
    }

    public bool TryInsertCartridge(MauserCartridge cart)
    {
        if (!isBoltOpen || hasLiveRound || cart == null || cart.isSpent || cart.isConsumed)
            return false;
        if (cart.ammoType != MauserCartridge.AmmoType.Mauser792)
            return false;

        cart.isConsumed = true;

        XRGrabInteractable cartGrab = cart.GetComponent<XRGrabInteractable>();
        if (cartGrab != null && cartGrab.isSelected && cartGrab.interactionManager != null)
        {
            for (int i = cartGrab.interactorsSelecting.Count - 1; i >= 0; i--)
            {
                IXRSelectInteractor sel = cartGrab.interactorsSelecting[i];
                cartGrab.interactionManager.SelectExit(sel, (IXRSelectInteractable)cartGrab);
            }
        }

        Destroy(cart.gameObject);

        hasLiveRound = true;
        hasSpentCasing = false;
        SyncVisualState();

        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref insertRoundClip, "InsertRound", 920f, 0.09f));

        return true;
    }

    public void SimulatorQuickCycle()
    {
        if (!isBoltOpen && !hasLiveRound)
        {
            SetBoltOpenState(true);
        }
        else if (isBoltOpen && !hasLiveRound)
        {
            hasLiveRound = true;
            hasSpentCasing = false;
            SyncVisualState();
            if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref insertRoundClip, "InsertRound", 920f, 0.09f));
        }
        else if (isBoltOpen && hasLiveRound)
        {
            SetBoltOpenState(false);
        }
    }

    private void OnBoltGrabbed(SelectEnterEventArgs args)
    {
        grabbingInteractor = args.interactorObject;
        if (boltSlider != null && boltSlider.parent != null && grabbingInteractor != null)
        {
            Vector3 handLocal = boltSlider.parent.InverseTransformPoint(grabbingInteractor.transform.position);
            grabHandStartX = handLocal.x;
            grabBoltStartX = boltSlider.localPosition.x;
        }
    }

    private void OnBoltReleased(SelectExitEventArgs args)
    {
        if (args.interactorObject == grabbingInteractor)
            grabbingInteractor = null;

        if (boltSlider != null)
        {
            Vector3 pos = boltSlider.localPosition;
            pos.x = isBoltOpen ? openLocalX : closedLocalX;
            boltSlider.localPosition = pos;
        }
    }

    private void HandleBoltDrag()
    {
        if (grabbingInteractor == null || boltSlider == null || boltSlider.parent == null) return;

        Vector3 handLocal = boltSlider.parent.InverseTransformPoint(grabbingInteractor.transform.position);
        float deltaX = handLocal.x - grabHandStartX;
        float minX = Mathf.Min(closedLocalX, openLocalX);
        float maxX = Mathf.Max(closedLocalX, openLocalX);
        float targetX = Mathf.Clamp(grabBoltStartX + deltaX, minX, maxX);

        Vector3 lp = boltSlider.localPosition;
        lp.x = targetX;
        boltSlider.localPosition = lp;

        float progress = Mathf.InverseLerp(closedLocalX, openLocalX, targetX);
        if (!isBoltOpen && progress >= 0.65f)
        {
            SetBoltOpenState(true);
            SendBoltHaptics();
        }
        else if (isBoltOpen && progress <= 0.25f)
        {
            SetBoltOpenState(false);
            SendBoltHaptics();
        }
    }

    private void CheckChamberInsertion()
    {
        if (!isBoltOpen || hasLiveRound || chamberPoint == null) return;

        int count = Physics.OverlapSphereNonAlloc(chamberPoint.position, chamberSnapRadius, cartBuffer);
        for (int i = 0; i < count; i++)
        {
            MauserCartridge cart = cartBuffer[i].GetComponentInParent<MauserCartridge>();
            if (cart != null && !cart.isSpent && !cart.isConsumed && cart.ammoType == MauserCartridge.AmmoType.Mauser792)
            {
                if (TryInsertCartridge(cart))
                    break;
            }
        }
    }

    private void SetBoltOpenState(bool open)
    {
        if (isBoltOpen == open) return;
        isBoltOpen = open;

        if (isBoltOpen)
        {
            if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref boltOpenClip, "BoltOpen", 620f, 0.11f));

            if (hasSpentCasing)
            {
                hasSpentCasing = false;
                EjectSpentCasing();
            }
        }
        else
        {
            if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref boltCloseClip, "BoltClose", 480f, 0.12f));
        }

        SyncVisualState();
    }

    private void EjectSpentCasing()
    {
        if (spentCasingPrefab == null || chamberPoint == null) return;

        GameObject casing = Instantiate(spentCasingPrefab, chamberPoint.position + Vector3.up * 0.03f, chamberPoint.rotation);
        MauserCartridge mc = casing.GetComponent<MauserCartridge>();
        if (mc != null)
        {
            Vector3 ejectDir = (-transform.forward + transform.up * 0.9f).normalized;
            mc.MarkSpentAndEject(ejectDir * 1.9f);
        }
    }

    private void SyncVisualState()
    {
        if (boltSlider != null)
        {
            Vector3 lp = boltSlider.localPosition;
            lp.x = isBoltOpen ? openLocalX : closedLocalX;
            boltSlider.localPosition = lp;
        }

        if (chamberVisualRound != null)
            chamberVisualRound.SetActive(hasLiveRound);

        if (statusLedRenderer != null)
        {
            if (ledPropBlock == null) ledPropBlock = new MaterialPropertyBlock();
            Color ledColor;
            if (!isBoltOpen && hasLiveRound)
                ledColor = new Color(0.20f, 0.88f, 0.32f, 1f);
            else if (isBoltOpen && !hasLiveRound)
                ledColor = new Color(0.95f, 0.68f, 0.18f, 1f);
            else if (isBoltOpen && hasLiveRound)
                ledColor = new Color(0.35f, 0.80f, 0.95f, 1f);
            else
                ledColor = new Color(0.90f, 0.22f, 0.18f, 1f);

            statusLedRenderer.GetPropertyBlock(ledPropBlock);
            ledPropBlock.SetColor("_BaseColor", ledColor);
            statusLedRenderer.SetPropertyBlock(ledPropBlock);
        }
    }

    private void SendBoltHaptics()
    {
        if (grabbingInteractor == null || grabbingInteractor.transform == null) return;
        HapticImpulsePlayer player = grabbingInteractor.transform.GetComponentInParent<HapticImpulsePlayer>();
        if (player != null)
            player.SendHapticImpulse(0.42f, 0.06f);
    }

    private static AudioClip GetOrCreateClickClip(ref AudioClip cache, string clipName, float freq, float duration)
    {
        if (cache != null) return cache;

        int sampleRate = 22050;
        int length = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float env = Mathf.Exp(-t * 36f);
            float clack = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + (Random.value * 2f - 1f) * 0.4f;
            samples[i] = Mathf.Clamp(clack * env * 0.8f, -1f, 1f);
        }

        cache = AudioClip.Create(clipName, length, 1, sampleRate, false);
        cache.SetData(samples, 0);
        return cache;
    }
}

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class ShotgunBreakReload : MonoBehaviour, IWeaponReloadable
{
    [Header("Réglages & Canon Basculant")]
    public GameSettingsSO gameSettings;
    public Transform barrelHinge;
    public XRSimpleInteractable breakLatchInteractable;
    public Transform chamberPoint;
    public GameObject[] chamberVisualShells;
    public Renderer statusLedRenderer;
    public GameObject spentShellPrefab;

    [Header("Paramètres")]
    public float breakOpenAngle = 36f;
    public float chamberSnapRadius = 0.13f;
    public int maxShells = 2;

    public bool IsBrokenOpen => isBrokenOpen;
    public int ShellsLoaded => shellsLoaded;

    private bool isBrokenOpen;
    private int shellsLoaded;
    private int spentToEject;
    private Quaternion closedHingeRot = Quaternion.identity;
    private Quaternion openHingeRot = Quaternion.identity;

    private AudioSource audioSource;
    private MaterialPropertyBlock ledPropBlock;
    private readonly Collider[] shellBuffer = new Collider[16];

    private static AudioClip breakOpenClip;
    private static AudioClip breakCloseClip;
    private static AudioClip insertShellClip;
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

        if (barrelHinge != null)
        {
            closedHingeRot = barrelHinge.localRotation;
            openHingeRot = closedHingeRot * Quaternion.Euler(breakOpenAngle, 0f, 0f);
        }

        shellsLoaded = maxShells;
        spentToEject = 0;
        isBrokenOpen = false;
    }

    void Start()
    {
        SyncVisuals();
    }

    void OnEnable()
    {
        if (breakLatchInteractable != null)
            breakLatchInteractable.selectEntered.AddListener(OnLatchActivated);
    }

    void OnDisable()
    {
        if (breakLatchInteractable != null)
            breakLatchInteractable.selectEntered.RemoveListener(OnLatchActivated);
    }

    void Update()
    {
        if (barrelHinge != null)
        {
            Quaternion target = isBrokenOpen ? openHingeRot : closedHingeRot;
            barrelHinge.localRotation = Quaternion.Slerp(barrelHinge.localRotation, target, Time.deltaTime * 12f);
        }

        CheckShellInsertion();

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
        return gameSettings.realisticWeaponReload;
    }

    public bool CanFire()
    {
        if (!IsRealisticReloadEnabled()) return true;
        return !isBrokenOpen && shellsLoaded > 0;
    }

    public void NotifyShotFired()
    {
        if (!IsRealisticReloadEnabled()) return;
        if (shellsLoaded > 0)
        {
            shellsLoaded--;
            spentToEject++;
        }
        SyncVisuals();
    }

    public void PlayDryFireClick()
    {
        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref dryFireClip, "ShotgunDry", 1300f, 0.06f));
    }

    public string GetAmmoStatusText()
    {
        if (!IsRealisticReloadEnabled()) return "Auto";
        if (isBrokenOpen) return $"Canon ouvert ({shellsLoaded}/{maxShells})";
        return $"{shellsLoaded}/{maxShells} Cartouches";
    }

    public void SimulatorQuickCycle()
    {
        if (!isBrokenOpen && shellsLoaded < maxShells)
        {
            SetBrokenOpen(true);
        }
        else if (isBrokenOpen && shellsLoaded < maxShells)
        {
            shellsLoaded = maxShells;
            spentToEject = 0;
            SyncVisuals();
            if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref insertShellClip, "ShellInsert", 740f, 0.09f));
        }
        else if (isBrokenOpen)
        {
            SetBrokenOpen(false);
        }
    }

    public bool TryInsertShell(MauserCartridge cart)
    {
        if (!isBrokenOpen || shellsLoaded >= maxShells || cart == null || cart.isSpent || cart.isConsumed)
            return false;
        if (cart.ammoType != MauserCartridge.AmmoType.Shotgun12G)
            return false;

        cart.isConsumed = true;
        XRGrabInteractable cartGrab = cart.GetComponent<XRGrabInteractable>();
        if (cartGrab != null && cartGrab.isSelected && cartGrab.interactionManager != null)
        {
            for (int i = cartGrab.interactorsSelecting.Count - 1; i >= 0; i--)
                cartGrab.interactionManager.SelectExit(cartGrab.interactorsSelecting[i], (IXRSelectInteractable)cartGrab);
        }
        Destroy(cart.gameObject);

        shellsLoaded++;
        SyncVisuals();

        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref insertShellClip, "ShellInsert", 740f, 0.09f));

        return true;
    }

    private void OnLatchActivated(SelectEnterEventArgs args)
    {
        if (breakLatchInteractable != null && breakLatchInteractable.interactionManager != null && args.interactorObject != null)
            breakLatchInteractable.interactionManager.SelectExit(args.interactorObject, (IXRSelectInteractable)breakLatchInteractable);

        SetBrokenOpen(!isBrokenOpen);
    }

    private void SetBrokenOpen(bool open)
    {
        if (isBrokenOpen == open) return;
        isBrokenOpen = open;

        if (isBrokenOpen)
        {
            if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref breakOpenClip, "ShotgunBreakOpen", 420f, 0.14f));

            while (spentToEject > 0)
            {
                spentToEject--;
                EjectSpentShell();
            }
        }
        else
        {
            if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref breakCloseClip, "ShotgunBreakClose", 340f, 0.14f));
        }

        SyncVisuals();
    }

    private void CheckShellInsertion()
    {
        if (!isBrokenOpen || shellsLoaded >= maxShells || chamberPoint == null) return;

        int count = Physics.OverlapSphereNonAlloc(chamberPoint.position, chamberSnapRadius, shellBuffer);
        for (int i = 0; i < count; i++)
        {
            MauserCartridge cart = shellBuffer[i].GetComponentInParent<MauserCartridge>();
            if (cart != null && !cart.isSpent && !cart.isConsumed && cart.ammoType == MauserCartridge.AmmoType.Shotgun12G)
            {
                if (TryInsertShell(cart))
                    break;
            }
        }
    }

    private void EjectSpentShell()
    {
        if (spentShellPrefab == null || chamberPoint == null) return;
        GameObject shell = Instantiate(spentShellPrefab, chamberPoint.position + transform.up * 0.04f, chamberPoint.rotation);
        MauserCartridge mc = shell.GetComponent<MauserCartridge>();
        if (mc != null)
        {
            Vector3 ejectDir = (-transform.forward * 0.8f + transform.up * 0.9f + transform.right * 0.3f).normalized;
            mc.MarkSpentAndEject(ejectDir * 1.8f);
        }
    }

    private void SyncVisuals()
    {
        if (chamberVisualShells != null)
        {
            for (int i = 0; i < chamberVisualShells.Length; i++)
            {
                if (chamberVisualShells[i] != null)
                    chamberVisualShells[i].SetActive(i < shellsLoaded);
            }
        }

        if (statusLedRenderer != null)
        {
            if (ledPropBlock == null) ledPropBlock = new MaterialPropertyBlock();
            Color col;
            if (!isBrokenOpen && shellsLoaded > 0)
                col = new Color(0.20f, 0.88f, 0.32f, 1f);
            else if (isBrokenOpen && shellsLoaded < maxShells)
                col = new Color(0.95f, 0.68f, 0.18f, 1f);
            else if (isBrokenOpen && shellsLoaded >= maxShells)
                col = new Color(0.35f, 0.80f, 0.95f, 1f);
            else
                col = new Color(0.90f, 0.22f, 0.18f, 1f);

            statusLedRenderer.GetPropertyBlock(ledPropBlock);
            ledPropBlock.SetColor("_BaseColor", col);
            statusLedRenderer.SetPropertyBlock(ledPropBlock);
        }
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
            float env = Mathf.Exp(-t * 32f);
            samples[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + (Random.value * 2f - 1f) * 0.4f) * env * 0.8f, -1f, 1f);
        }
        cache = AudioClip.Create(clipName, length, 1, sampleRate, false);
        cache.SetData(samples, 0);
        return cache;
    }
}


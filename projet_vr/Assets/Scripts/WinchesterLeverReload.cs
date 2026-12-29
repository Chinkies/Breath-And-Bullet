using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class WinchesterLeverReload : MonoBehaviour, IWeaponReloadable
{
    [Header("Réglages & Levier")]
    public GameSettingsSO gameSettings;
    public Transform leverPivot;
    public XRSimpleInteractable leverInteractable;
    public Transform loadingGatePoint;
    public Renderer statusLedRenderer;
    public GameObject spentCasingPrefab;

    [Header("Magasin .308")]
    public int maxMagazine = 5;
    public float loadingGateRadius = 0.13f;

    public bool IsChambered => isChambered;
    public bool NeedsCycle => needsCycle;
    public int MagazineCount => magazineCount;

    private bool isChambered;
    private bool needsCycle;
    private bool hasSpentCasing;
    private int magazineCount;
    private float leverAnimTimer;

    private AudioSource audioSource;
    private MaterialPropertyBlock ledPropBlock;
    private readonly Collider[] roundBuffer = new Collider[16];

    private static AudioClip leverCycleClip;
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

        isChambered = true;
        needsCycle = false;
        hasSpentCasing = false;
        magazineCount = Mathf.Max(0, maxMagazine - 1);
    }

    void Start()
    {
        SyncVisuals();
    }

    void OnEnable()
    {
        if (leverInteractable != null)
            leverInteractable.selectEntered.AddListener(OnLeverActivated);
    }

    void OnDisable()
    {
        if (leverInteractable != null)
            leverInteractable.selectEntered.RemoveListener(OnLeverActivated);
    }

    void Update()
    {
        if (leverPivot != null && leverAnimTimer > 0f)
        {
            leverAnimTimer -= Time.deltaTime;
            float norm = Mathf.Clamp01(leverAnimTimer / 0.25f);
            float angle = Mathf.Sin(norm * Mathf.PI) * 45f;
            leverPivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
        else if (leverPivot != null)
        {
            leverPivot.localRotation = Quaternion.identity;
        }

        CheckLoadingGate();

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
        return isChambered && !needsCycle;
    }

    public void NotifyShotFired()
    {
        if (!IsRealisticReloadEnabled()) return;
        isChambered = false;
        needsCycle = true;
        hasSpentCasing = true;
        SyncVisuals();
    }

    public void PlayDryFireClick()
    {
        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref dryFireClip, "WinchesterDry", 1350f, 0.06f));
    }

    public string GetAmmoStatusText()
    {
        if (!IsRealisticReloadEnabled()) return "Auto";
        int total = (isChambered ? 1 : 0) + magazineCount;
        if (needsCycle) return $"Actionner levier ({total}/{maxMagazine})";
        return $"{total}/{maxMagazine} .308";
    }

    public void SimulatorQuickCycle()
    {
        if (needsCycle || (!isChambered && magazineCount > 0))
        {
            CycleLever();
        }
        else if ((isChambered ? 1 : 0) + magazineCount < maxMagazine)
        {
            magazineCount++;
            if (!isChambered && !needsCycle)
                CycleLever();
            else if (audioSource != null && audioSource.isActiveAndEnabled)
                audioSource.PlayOneShot(GetOrCreateClickClip(ref insertRoundClip, "WinchesterInsert", 880f, 0.08f));
            SyncVisuals();
        }
    }

    public bool TryLoadRound(MauserCartridge cart)
    {
        int total = (isChambered ? 1 : 0) + magazineCount;
        if (total >= maxMagazine || cart == null || cart.isSpent || cart.isConsumed)
            return false;
        if (cart.ammoType != MauserCartridge.AmmoType.Winchester308)
            return false;

        cart.isConsumed = true;
        XRGrabInteractable cartGrab = cart.GetComponent<XRGrabInteractable>();
        if (cartGrab != null && cartGrab.isSelected && cartGrab.interactionManager != null)
        {
            for (int i = cartGrab.interactorsSelecting.Count - 1; i >= 0; i--)
                cartGrab.interactionManager.SelectExit(cartGrab.interactorsSelecting[i], (IXRSelectInteractable)cartGrab);
        }
        Destroy(cart.gameObject);

        magazineCount++;
        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref insertRoundClip, "WinchesterInsert", 880f, 0.08f));

        if (!isChambered && !needsCycle)
            CycleLever();
        else
            SyncVisuals();

        return true;
    }

    private void OnLeverActivated(SelectEnterEventArgs args)
    {
        if (leverInteractable != null && leverInteractable.interactionManager != null && args.interactorObject != null)
            leverInteractable.interactionManager.SelectExit(args.interactorObject, (IXRSelectInteractable)leverInteractable);

        CycleLever();
    }

    public void CycleLever()
    {
        leverAnimTimer = 0.25f;
        needsCycle = false;

        if (hasSpentCasing)
        {
            hasSpentCasing = false;
            EjectSpentCasing();
        }

        if (!isChambered && magazineCount > 0)
        {
            magazineCount--;
            isChambered = true;
        }

        if (audioSource != null && audioSource.isActiveAndEnabled)
            audioSource.PlayOneShot(GetOrCreateClickClip(ref leverCycleClip, "WinchesterLever", 560f, 0.12f));

        SyncVisuals();
    }

    private void CheckLoadingGate()
    {
        if (loadingGatePoint == null) return;
        int total = (isChambered ? 1 : 0) + magazineCount;
        if (total >= maxMagazine) return;

        int count = Physics.OverlapSphereNonAlloc(loadingGatePoint.position, loadingGateRadius, roundBuffer);
        for (int i = 0; i < count; i++)
        {
            MauserCartridge cart = roundBuffer[i].GetComponentInParent<MauserCartridge>();
            if (cart != null && !cart.isSpent && !cart.isConsumed && cart.ammoType == MauserCartridge.AmmoType.Winchester308)
            {
                if (TryLoadRound(cart))
                    break;
            }
        }
    }

    private void EjectSpentCasing()
    {
        if (spentCasingPrefab == null || loadingGatePoint == null) return;
        GameObject casing = Instantiate(spentCasingPrefab, loadingGatePoint.position + transform.up * 0.03f, loadingGatePoint.rotation);
        MauserCartridge mc = casing.GetComponent<MauserCartridge>();
        if (mc != null)
        {
            Vector3 ejectDir = (transform.right * 0.8f + transform.up * 0.9f).normalized;
            mc.MarkSpentAndEject(ejectDir * 1.9f);
        }
    }

    private void SyncVisuals()
    {
        if (statusLedRenderer != null)
        {
            if (ledPropBlock == null) ledPropBlock = new MaterialPropertyBlock();
            Color col;
            if (isChambered && !needsCycle)
                col = new Color(0.20f, 0.88f, 0.32f, 1f);
            else if (needsCycle || magazineCount > 0)
                col = new Color(0.95f, 0.68f, 0.18f, 1f);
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
            float env = Mathf.Exp(-t * 34f);
            samples[i] = Mathf.Clamp((Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + (Random.value * 2f - 1f) * 0.4f) * env * 0.8f, -1f, 1f);
        }
        cache = AudioClip.Create(clipName, length, 1, sampleRate, false);
        cache.SetData(samples, 0);
        return cache;
    }
}


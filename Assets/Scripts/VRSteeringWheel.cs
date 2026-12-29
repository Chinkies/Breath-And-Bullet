using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class VRSteeringWheel : XRBaseInteractable
{
    [Header("Visuel & Limites")]
    public Transform wheelVisual;
    public float maxWheelAngle = 150f;
    public float returnToCenterSpeed = 240f;
    public float hapticTickAngle = 18f;

    public float CurrentAngle { get; private set; }
    public float SteerNormalized => Mathf.Clamp(CurrentAngle / Mathf.Max(1f, maxWheelAngle), -1f, 1f);
    public bool IsHeld => interactorsSelecting.Count > 0;

    private Quaternion initialLocalRot = Quaternion.identity;
    private float lastHandAngle;
    private float lastHandLocalX;
    private float lastHapticAngle;

    protected override void Awake()
    {
        base.Awake();
        selectMode = InteractableSelectMode.Multiple;
        initialLocalRot = wheelVisual != null ? wheelVisual.localRotation : transform.localRotation;
    }

    void Start()
    {
        Collider wheelCol = GetComponent<Collider>();
        if (wheelCol != null)
        {
            Transform root = transform.parent;
            if (root != null)
            {
                Collider[] rootCols = root.GetComponents<Collider>();
                for (int i = 0; i < rootCols.Length; i++)
                {
                    if (rootCols[i] != null && rootCols[i] != wheelCol)
                        Physics.IgnoreCollision(wheelCol, rootCols[i], true);
                }
            }
            CharacterController playerCc = FindAnyObjectByType<CharacterController>();
            if (playerCc != null)
                Physics.IgnoreCollision(wheelCol, playerCc, true);
        }
    }

    public void SetVisualSteerFromFallback(float normalizedSteer)
    {
        if (IsHeld) return;
        float targetAngle = Mathf.Clamp(normalizedSteer, -1f, 1f) * maxWheelAngle;
        CurrentAngle = Mathf.Lerp(CurrentAngle, targetAngle, Time.deltaTime * 10f);
        ApplyWheelVisual();
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        SampleHandBaseline();
        lastHapticAngle = CurrentAngle;
    }

    protected override void OnSelectExited(SelectExitEventArgs args)
    {
        base.OnSelectExited(args);
        if (IsHeld)
            SampleHandBaseline();
    }

    public override void ProcessInteractable(XRInteractionUpdateOrder.UpdatePhase updatePhase)
    {
        base.ProcessInteractable(updatePhase);

        if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic) return;

        if (IsHeld)
        {
            float delta = 0f;
            if (interactorsSelecting.Count >= 2)
            {
                float curAngle = ComputeTwoHandAngle();
                delta = -Mathf.DeltaAngle(lastHandAngle, curAngle);
                lastHandAngle = curAngle;
            }
            else
            {
                Vector3 localPos = transform.InverseTransformPoint(interactorsSelecting[0].GetAttachTransform(this).position);
                float radialDist = new Vector2(localPos.x, localPos.y).magnitude;
                if (radialDist > 0.055f)
                {
                    float curAngle = Mathf.Atan2(localPos.y, localPos.x) * Mathf.Rad2Deg;
                    delta = -Mathf.DeltaAngle(lastHandAngle, curAngle);
                    lastHandAngle = curAngle;
                }
                else
                {
                    // Fallback linéaire si la main est près du moyeu (ou au simulateur PC)
                    float dx = localPos.x - lastHandLocalX;
                    delta = dx * 420f;
                }
                lastHandLocalX = localPos.x;
            }

            CurrentAngle = Mathf.Clamp(CurrentAngle + delta, -maxWheelAngle, maxWheelAngle);

            if (Mathf.Abs(CurrentAngle - lastHapticAngle) >= hapticTickAngle)
            {
                lastHapticAngle = CurrentAngle;
                SendTickHaptics();
            }
        }
        else
        {
            CurrentAngle = Mathf.MoveTowards(CurrentAngle, 0f, returnToCenterSpeed * Time.deltaTime);
        }

        ApplyWheelVisual();
    }

    private void SampleHandBaseline()
    {
        if (interactorsSelecting.Count == 0) return;
        if (interactorsSelecting.Count >= 2)
        {
            lastHandAngle = ComputeTwoHandAngle();
        }
        else
        {
            Vector3 localPos = transform.InverseTransformPoint(interactorsSelecting[0].GetAttachTransform(this).position);
            lastHandAngle = Mathf.Atan2(localPos.y, localPos.x) * Mathf.Rad2Deg;
            lastHandLocalX = localPos.x;
        }
    }

    private float ComputeTwoHandAngle()
    {
        Vector3 localA = transform.InverseTransformPoint(interactorsSelecting[0].GetAttachTransform(this).position);
        Vector3 localB = transform.InverseTransformPoint(interactorsSelecting[1].GetAttachTransform(this).position);
        Vector3 dir = localB - localA;
        return Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
    }

    private void ApplyWheelVisual()
    {
        Quaternion targetRot = initialLocalRot * Quaternion.Euler(0f, 0f, -CurrentAngle);
        if (wheelVisual != null)
            wheelVisual.localRotation = targetRot;
        else
            transform.localRotation = targetRot;
    }

    private void SendTickHaptics()
    {
        for (int i = 0; i < interactorsSelecting.Count; i++)
        {
            Transform t = interactorsSelecting[i].transform;
            if (t == null) continue;
            HapticImpulsePlayer player = t.GetComponentInParent<HapticImpulsePlayer>();
            if (player != null)
                player.SendHapticImpulse(0.12f, 0.02f);
        }
    }
}

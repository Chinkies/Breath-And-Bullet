using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRSimpleInteractable))]
public class TwoHandedWeaponGrip : MonoBehaviour
{
    [Header("Références Arme")]
    public XRGrabInteractable primaryGrab;
    public Transform rearAttach;
    public Transform muzzlePoint;
    public float aimSmoothSpeed = 28f;

    private XRSimpleInteractable forendInteractable;
    private IXRSelectInteractor forendHand;
    private Vector3 rearLocalPos;
    private Quaternion inverseLocalAimRot = Quaternion.identity;

    private Transform secondHandVisual;
    private Vector3 savedVisualLocalPos;
    private Quaternion savedVisualLocalRot;

    void Awake()
    {
        forendInteractable = GetComponent<XRSimpleInteractable>();
        if (primaryGrab == null)
            primaryGrab = GetComponentInParent<XRGrabInteractable>();

        if (rearAttach != null && primaryGrab != null)
            rearLocalPos = primaryGrab.transform.InverseTransformPoint(rearAttach.position);

        if (rearAttach != null && muzzlePoint != null && primaryGrab != null)
        {
            Vector3 muzzleInRoot = primaryGrab.transform.InverseTransformPoint(muzzlePoint.position);
            Vector3 diff = muzzleInRoot - rearLocalPos;
            if (diff.sqrMagnitude > 0.0001f)
                inverseLocalAimRot = Quaternion.Inverse(Quaternion.LookRotation(diff.normalized, Vector3.up));
        }
    }

    void OnEnable()
    {
        if (forendInteractable != null)
        {
            forendInteractable.selectEntered.AddListener(OnForendGrabbed);
            forendInteractable.selectExited.AddListener(OnForendReleased);
        }
        if (primaryGrab != null)
            primaryGrab.selectExited.AddListener(OnPrimaryReleased);
    }

    void OnDisable()
    {
        if (forendInteractable != null)
        {
            forendInteractable.selectEntered.RemoveListener(OnForendGrabbed);
            forendInteractable.selectExited.RemoveListener(OnForendReleased);
        }
        if (primaryGrab != null)
            primaryGrab.selectExited.RemoveListener(OnPrimaryReleased);

        RestoreSecondHandVisual();
        RestorePrimaryTracking();
        forendHand = null;
    }

    private void OnForendGrabbed(SelectEnterEventArgs args)
    {
        if (primaryGrab == null || !primaryGrab.isSelected)
        {
            if (forendInteractable != null && forendInteractable.interactionManager != null && args.interactorObject != null)
                forendInteractable.interactionManager.SelectExit(args.interactorObject, (IXRSelectInteractable)forendInteractable);
            return;
        }

        forendHand = args.interactorObject;
        primaryGrab.trackRotation = false;
        CacheSecondHandVisual(forendHand);
    }

    private void OnForendReleased(SelectExitEventArgs args)
    {
        if (args.interactorObject == forendHand)
        {
            RestoreSecondHandVisual();
            forendHand = null;
        }
        RestorePrimaryTracking();
    }

    private void OnPrimaryReleased(SelectExitEventArgs args)
    {
        if (primaryGrab != null && !primaryGrab.isSelected)
        {
            if (forendHand != null && forendInteractable != null && forendInteractable.interactionManager != null)
                forendInteractable.interactionManager.SelectExit(forendHand, (IXRSelectInteractable)forendInteractable);

            RestoreSecondHandVisual();
            forendHand = null;
            RestorePrimaryTracking();
        }
    }

    private void CacheSecondHandVisual(IXRSelectInteractor interactor)
    {
        RestoreSecondHandVisual();
        if (interactor == null || interactor.transform == null) return;

        Transform controllerRoot = interactor.transform.parent != null ? interactor.transform.parent : interactor.transform;
        for (int i = 0; i < controllerRoot.childCount; i++)
        {
            Transform child = controllerRoot.GetChild(i);
            if (child.name.Contains("Controller Visual"))
            {
                secondHandVisual = child;
                savedVisualLocalPos = child.localPosition;
                savedVisualLocalRot = child.localRotation;
                return;
            }
        }
    }

    private void RestoreSecondHandVisual()
    {
        if (secondHandVisual != null)
        {
            secondHandVisual.localPosition = savedVisualLocalPos;
            secondHandVisual.localRotation = savedVisualLocalRot;
            secondHandVisual = null;
        }
    }

    private void RestorePrimaryTracking()
    {
        if (primaryGrab != null)
            primaryGrab.trackRotation = true;
    }

    void LateUpdate()
    {
        if (primaryGrab == null || !primaryGrab.isSelected || forendHand == null)
        {
            if (primaryGrab != null && !primaryGrab.trackRotation)
                primaryGrab.trackRotation = true;
            return;
        }

        IXRSelectInteractor primaryHand = primaryGrab.firstInteractorSelecting;
        if (primaryHand == null || primaryHand.transform == null || forendHand.transform == null) return;

        Vector3 rearPos = primaryHand.transform.position;
        Vector3 frontPos = forendHand.transform.position;
        Vector3 aimDir = frontPos - rearPos;
        if (aimDir.sqrMagnitude < 0.0025f) return;

        Quaternion worldAimRot = Quaternion.LookRotation(aimDir.normalized, primaryHand.transform.up);
        Quaternion desiredRot = worldAimRot * inverseLocalAimRot;

        float t = 1f - Mathf.Exp(-aimSmoothSpeed * Time.deltaTime);
        primaryGrab.transform.rotation = Quaternion.Slerp(primaryGrab.transform.rotation, desiredRot, t);

        if (rearAttach != null)
        {
            Vector3 rearOffset = primaryGrab.transform.rotation * Vector3.Scale(rearLocalPos, primaryGrab.transform.lossyScale);
            primaryGrab.transform.position = rearPos - rearOffset;
        }

        if (secondHandVisual != null)
        {
            secondHandVisual.position = transform.TransformPoint(savedVisualLocalPos);
            secondHandVisual.rotation = transform.rotation * savedVisualLocalRot;
        }
    }
}

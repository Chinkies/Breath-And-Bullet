using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

public class TwoHandedRifleGrabTransformer : XRBaseGrabTransformer
{
    [Header("Visée à deux mains")]
    public float twoHandAimSmooth = 32f;
    public bool lockSecondHandVisualToForend = true;

    private XRGrabInteractable linkedGrab;
    private Vector3 lastTwoHandUp = Vector3.up;

    private Transform secondHandVisual;
    private Vector3 savedVisualLocalPos;
    private Quaternion savedVisualLocalRot = Quaternion.identity;

    protected override RegistrationMode registrationMode => RegistrationMode.SingleAndMultiple;

    public override void OnLink(XRGrabInteractable grabInteractable)
    {
        base.OnLink(grabInteractable);
        linkedGrab = grabInteractable;
    }

    public override void OnUnlink(XRGrabInteractable grabInteractable)
    {
        RestoreSecondHandVisual();
        if (linkedGrab == grabInteractable)
            linkedGrab = null;
        base.OnUnlink(grabInteractable);
    }

    public override void OnGrab(XRGrabInteractable grabInteractable)
    {
        base.OnGrab(grabInteractable);
        linkedGrab = grabInteractable;
        ForceNearAttach(grabInteractable);
    }

    public override void OnGrabCountChanged(XRGrabInteractable grabInteractable, Pose targetPose, Vector3 localScale)
    {
        base.OnGrabCountChanged(grabInteractable, targetPose, localScale);
        linkedGrab = grabInteractable;
        ForceNearAttach(grabInteractable);

        if (grabInteractable != null && grabInteractable.interactorsSelecting.Count >= 2)
        {
            lastTwoHandUp = grabInteractable.attachTransform != null
                ? grabInteractable.attachTransform.up
                : grabInteractable.transform.up;

            if (lockSecondHandVisualToForend)
                CacheSecondHandVisual(grabInteractable.interactorsSelecting[1]);
        }
        else
        {
            RestoreSecondHandVisual();
        }
    }

    public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
    {
        if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic &&
            updatePhase != XRInteractionUpdateOrder.UpdatePhase.OnBeforeRender)
        {
            return;
        }

        if (grabInteractable == null || grabInteractable.interactorsSelecting.Count == 0)
            return;

        ForceNearAttach(grabInteractable);

        Transform primaryAttach = grabInteractable.attachTransform != null
            ? grabInteractable.attachTransform
            : grabInteractable.transform;

        Vector3 localPrimaryPos = grabInteractable.transform.InverseTransformPoint(primaryAttach.position);
        Quaternion localPrimaryRot = Quaternion.Inverse(grabInteractable.transform.rotation) * primaryAttach.rotation;
        Vector3 scaledPrimaryPos = Vector3.Scale(localPrimaryPos, grabInteractable.transform.lossyScale);

        IXRSelectInteractor primaryInteractor = grabInteractable.interactorsSelecting[0];
        Transform primaryInteractorAttach = primaryInteractor.GetAttachTransform(grabInteractable);
        Pose primaryHandPose = new Pose(primaryInteractorAttach.position, primaryInteractorAttach.rotation);

        if (grabInteractable.interactorsSelecting.Count == 1)
        {
            ApplySingleHandPose(primaryHandPose, localPrimaryRot, scaledPrimaryPos, ref targetPose);
            return;
        }

        IXRSelectInteractor secondaryInteractor = grabInteractable.interactorsSelecting[1];
        Transform secondaryInteractorAttach = secondaryInteractor.GetAttachTransform(grabInteractable);
        Pose secondaryHandPose = new Pose(secondaryInteractorAttach.position, secondaryInteractorAttach.rotation);
        Transform secondaryAttach = grabInteractable.secondaryAttachTransform;

        Vector3 worldAim = secondaryHandPose.position - primaryHandPose.position;
        if (secondaryAttach == null || worldAim.sqrMagnitude < 0.0025f)
        {
            ApplySingleHandPose(primaryHandPose, localPrimaryRot, scaledPrimaryPos, ref targetPose);
            return;
        }

        Vector3 localSecondaryPos = grabInteractable.transform.InverseTransformPoint(secondaryAttach.position);
        Vector3 localAxis = localSecondaryPos - localPrimaryPos;
        if (localAxis.sqrMagnitude < 0.0001f)
            localAxis = localPrimaryRot * Vector3.forward;

        Vector3 localUp = localPrimaryRot * Vector3.up;
        Quaternion localGripFrame = Quaternion.LookRotation(localAxis.normalized, localUp);

        Vector3 aimDir = worldAim.normalized;
        Vector3 projUp = Vector3.ProjectOnPlane(primaryHandPose.up, aimDir);
        if (projUp.sqrMagnitude < 0.0004f)
            projUp = Vector3.Cross(aimDir, primaryHandPose.right);
        if (projUp.sqrMagnitude < 0.0004f)
            projUp = lastTwoHandUp;
        projUp.Normalize();
        lastTwoHandUp = projUp;

        Quaternion worldAimFrame = Quaternion.LookRotation(aimDir, projUp);
        Quaternion desiredRot = worldAimFrame * Quaternion.Inverse(localGripFrame);

        if (twoHandAimSmooth > 0f)
        {
            if (updatePhase == XRInteractionUpdateOrder.UpdatePhase.Dynamic)
            {
                float t = 1f - Mathf.Exp(-twoHandAimSmooth * Time.deltaTime);
                targetPose.rotation = Quaternion.Slerp(targetPose.rotation, desiredRot, t);
            }
        }
        else
        {
            targetPose.rotation = desiredRot;
        }

        targetPose.position = primaryHandPose.position - (targetPose.rotation * scaledPrimaryPos);
    }

    private static void ApplySingleHandPose(Pose handPose, Quaternion localPrimaryRot, Vector3 scaledPrimaryPos, ref Pose targetPose)
    {
        Quaternion desiredRot = handPose.rotation * Quaternion.Inverse(localPrimaryRot);
        targetPose.rotation = desiredRot;
        targetPose.position = handPose.position - (desiredRot * scaledPrimaryPos);
    }

    private static void ForceNearAttach(XRGrabInteractable grab)
    {
        if (grab == null) return;

        for (int i = 0; i < grab.interactorsSelecting.Count; i++)
        {
            if (grab.interactorsSelecting[i] is NearFarInteractor nf &&
                nf.interactionAttachController != null &&
                nf.interactionAttachController.hasOffset)
            {
                nf.interactionAttachController.ResetOffset();
            }
        }
    }

    private void CacheSecondHandVisual(IXRSelectInteractor interactor)
    {
        RestoreSecondHandVisual();
        if (interactor == null || interactor.transform == null) return;

        Transform controllerRoot = interactor.transform.parent != null
            ? interactor.transform.parent
            : interactor.transform;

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

    void LateUpdate()
    {
        if (linkedGrab == null || linkedGrab.interactorsSelecting.Count < 2)
        {
            if (secondHandVisual != null)
                RestoreSecondHandVisual();
            return;
        }

        if (secondHandVisual != null && linkedGrab.secondaryAttachTransform != null)
        {
            secondHandVisual.position = linkedGrab.secondaryAttachTransform.TransformPoint(savedVisualLocalPos);
            secondHandVisual.rotation = linkedGrab.secondaryAttachTransform.rotation * savedVisualLocalRot;
        }
    }

    void OnDisable()
    {
        RestoreSecondHandVisual();
    }

    protected override void OnDestroy()
    {
        RestoreSecondHandVisual();
        base.OnDestroy();
    }
}

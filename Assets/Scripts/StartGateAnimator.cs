using UnityEngine;

public class StartGateAnimator : MonoBehaviour
{
    [Header("Vantaux de la barrière")]
    public Transform leftGateLeaf;
    public Transform rightGateLeaf;
    public float openAngle = 85f;
    public float openSpeed = 2.2f;
    public Collider blockingCollider;

    private bool isOpen;
    private Quaternion leftClosedRot = Quaternion.identity;
    private Quaternion rightClosedRot = Quaternion.identity;
    private Quaternion leftOpenRot = Quaternion.identity;
    private Quaternion rightOpenRot = Quaternion.identity;

    void Awake()
    {
        if (leftGateLeaf != null)
        {
            leftClosedRot = leftGateLeaf.localRotation;
            leftOpenRot = leftClosedRot * Quaternion.Euler(0f, -openAngle, 0f);
        }

        if (rightGateLeaf != null)
        {
            rightClosedRot = rightGateLeaf.localRotation;
            rightOpenRot = rightClosedRot * Quaternion.Euler(0f, openAngle, 0f);
        }
    }

    void Update()
    {
        float step = openSpeed * Time.deltaTime;
        if (leftGateLeaf != null)
        {
            Quaternion target = isOpen ? leftOpenRot : leftClosedRot;
            leftGateLeaf.localRotation = Quaternion.Slerp(leftGateLeaf.localRotation, target, step);
        }

        if (rightGateLeaf != null)
        {
            Quaternion target = isOpen ? rightOpenRot : rightClosedRot;
            rightGateLeaf.localRotation = Quaternion.Slerp(rightGateLeaf.localRotation, target, step);
        }
    }

    public void OpenGate()
    {
        isOpen = true;
        if (blockingCollider != null)
            blockingCollider.enabled = false;
    }

    public void CloseGate()
    {
        isOpen = false;
        if (blockingCollider != null)
            blockingCollider.enabled = true;
    }
}


using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class MauserCartridge : MonoBehaviour
{
    public enum AmmoType { Mauser792, Shotgun12G, Winchester308 }

    [Header("Type & État de la cartouche")]
    public AmmoType ammoType = AmmoType.Mauser792;
    public bool isSpent = false;
    public bool isConsumed = false;

    public void MarkSpentAndEject(Vector3 velocity)
    {
        isSpent = true;
        isConsumed = true;

        XRGrabInteractable grab = GetComponent<XRGrabInteractable>();
        if (grab != null)
            grab.enabled = false;

        if (TryGetComponent<Rigidbody>(out Rigidbody rb))
        {
            rb.isKinematic = false;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
        }

        Destroy(gameObject, 12f);
    }
}

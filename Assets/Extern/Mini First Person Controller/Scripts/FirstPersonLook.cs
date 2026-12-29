using UnityEngine;
using UnityEngine.InputSystem;

public class FirstPersonLook : MonoBehaviour
{
    [SerializeField]
    Transform character;
    public float sensitivity = 0.15f;
    public float smoothing = 1.5f;

    Vector2 velocity;
    Vector2 frameVelocity;

    void Reset()
    {
        FirstPersonMovement movement = GetComponentInParent<FirstPersonMovement>();
        if (movement != null)
        {
            character = movement.transform;
        }
    }

    void Awake()
    {
        if (character == null)
        {
            FirstPersonMovement movement = GetComponentInParent<FirstPersonMovement>();
            if (movement != null)
            {
                character = movement.transform;
            }
        }
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
    }

    void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || character == null)
        {
            return;
        }

        // Mouse.delta is already per-frame delta in pixels (unlike old Input.GetAxisRaw).
        Vector2 mouseDelta = mouse.delta.ReadValue();
        Vector2 rawFrameVelocity = mouseDelta * sensitivity;
        frameVelocity = Vector2.Lerp(frameVelocity, rawFrameVelocity, 1f / Mathf.Max(0.01f, smoothing));
        velocity += frameVelocity;
        velocity.y = Mathf.Clamp(velocity.y, -90f, 90f);

        // Rotate camera up-down (X) and character left-right (Y).
        if (transform != character)
        {
            transform.localRotation = Quaternion.AngleAxis(-velocity.y, Vector3.right);
            character.localRotation = Quaternion.AngleAxis(velocity.x, Vector3.up);
        }
        else
        {
            transform.localRotation = Quaternion.Euler(-velocity.y, velocity.x, 0f);
        }
    }
}

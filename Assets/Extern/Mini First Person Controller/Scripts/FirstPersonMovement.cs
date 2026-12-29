using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class FirstPersonMovement : MonoBehaviour
{
    public float speed = 5f;

    [Header("Running")]
    public bool canRun = true;
    public bool IsRunning { get; private set; }
    public float runSpeed = 9f;
    public Key runningKey = Key.LeftShift;

    Rigidbody rigidbody;

    /// <summary> Functions to override movement speed. Will use the last added override. </summary>
    public List<System.Func<float>> speedOverrides = new List<System.Func<float>>();

    void Awake()
    {
        rigidbody = GetComponent<Rigidbody>();
        rigidbody.useGravity = true;
        rigidbody.freezeRotation = true;
    }

    void FixedUpdate()
    {
        Keyboard keyboard = Keyboard.current;

        // Update IsRunning from input.
        IsRunning = canRun && keyboard != null && keyboard[runningKey].isPressed;

        // Get targetMovingSpeed.
        float targetMovingSpeed = IsRunning ? runSpeed : speed;
        if (speedOverrides.Count > 0)
        {
            targetMovingSpeed = speedOverrides[speedOverrides.Count - 1]();
        }

        // Read horizontal movement from WASD / Arrow keys (gravity handles Y axis).
        Vector2 moveInput = Vector2.zero;
        if (keyboard != null)
        {
            float horizontal = 0f;
            float vertical = 0f;

            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) horizontal -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) horizontal += 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) vertical += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) vertical -= 1f;

            moveInput = new Vector2(horizontal, vertical);
            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }
        }

        Vector2 targetVelocity = moveInput * targetMovingSpeed;

        // Preserve vertical velocity driven by gravity / Jump.
        Vector3 worldHoriz = transform.rotation * new Vector3(targetVelocity.x, 0f, targetVelocity.y);
        rigidbody.linearVelocity = new Vector3(worldHoriz.x, rigidbody.linearVelocity.y, worldHoriz.z);
    }
}

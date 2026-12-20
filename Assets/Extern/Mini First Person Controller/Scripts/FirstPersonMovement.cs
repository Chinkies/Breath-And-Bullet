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

    [Header("Vertical / Fly Movement (Y Axis)")]
    public bool allowVerticalMovement = true;
    public bool flyMode = true;
    public float verticalSpeed = 12f;
    public Key flyToggleKey = Key.F;

    Rigidbody rigidbody;

    /// <summary> Functions to override movement speed. Will use the last added override. </summary>
    public List<System.Func<float>> speedOverrides = new List<System.Func<float>>();

    void Awake()
    {
        rigidbody = GetComponent<Rigidbody>();
        if (allowVerticalMovement && flyMode)
        {
            rigidbody.useGravity = false;
        }
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (allowVerticalMovement && keyboard != null && keyboard[flyToggleKey].wasPressedThisFrame)
        {
            flyMode = !flyMode;
            rigidbody.useGravity = !flyMode;
            if (flyMode)
            {
                Vector3 v = rigidbody.linearVelocity;
                rigidbody.linearVelocity = new Vector3(v.x, 0f, v.z);
            }
        }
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

        // Read horizontal & vertical movement from WASD / Arrow keys.
        Vector2 moveInput = Vector2.zero;
        float upDownInput = 0f;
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

            if (allowVerticalMovement)
            {
                if (keyboard.spaceKey.isPressed || keyboard.eKey.isPressed) upDownInput += 1f;
                if (keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed) upDownInput -= 1f;
            }
        }

        Vector2 targetVelocity = moveInput * targetMovingSpeed;
        float targetYVelocity = rigidbody.linearVelocity.y;

        if (allowVerticalMovement && (flyMode || Mathf.Abs(upDownInput) > 0.01f))
        {
            float ySpeed = IsRunning ? verticalSpeed * 1.8f : verticalSpeed;
            targetYVelocity = upDownInput * ySpeed;
            rigidbody.useGravity = !flyMode;
        }

        // Apply movement.
        Vector3 worldHoriz = transform.rotation * new Vector3(targetVelocity.x, 0f, targetVelocity.y);
        rigidbody.linearVelocity = new Vector3(worldHoriz.x, targetYVelocity, worldHoriz.z);
    }
}
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public sealed class ForestWalk : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 16f;
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float braking = 18f;
    [SerializeField] private Transform viewCamera;
    [SerializeField] private float mouseSensitivity = 0.1f;
    private float pitch;

    private CharacterController controller;
    private Vector3 horizontalVelocity;
    private float verticalSpeed;

    private bool uiInputBlocked;
    public bool UiInputBlocked
    {
        get => uiInputBlocked;
        set
        {
            if (value && !uiInputBlocked) horizontalVelocity = Vector3.zero;
            uiInputBlocked = value;
        }
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResetMotion(float cameraPitch = 0f)
    {
        horizontalVelocity = Vector3.zero;
        verticalSpeed = 0f;
        pitch = Mathf.Clamp(cameraPitch, -80f, 80f);
        if (viewCamera != null)
            viewCamera.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void UpdateLook(Keyboard keyboard)
    {
        if (UiInputBlocked) return;
        Mouse mouse = Mouse.current;
        if (mouse == null || viewCamera == null) return;

        // Esc, Free mouse cursor
        if (keyboard.escapeKey.wasPressedThisFrame && !TryGetComponent<ForestGraphicsSettings>(out _))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // Click to control camera
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (mouse.rightButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            return;
        }

        Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;

        // Left-right look: rotate the player
        transform.Rotate(0f, look.x, 0f);
        //Up-down look: rotate the camera
        pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
        viewCamera.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        UpdateLook(keyboard);

        float dt = Time.deltaTime;

        Vector2 input = UiInputBlocked ? Vector2.zero : new Vector2(
            keyboard.dKey.ReadValue() - keyboard.aKey.ReadValue(),
            keyboard.wKey.ReadValue() - keyboard.sKey.ReadValue()
        );
        input = Vector2.ClampMagnitude(input, 1f);

        Vector3 direction =
            transform.right * input.x + transform.forward * input.y;

        float targetSpeed = keyboard.leftShiftKey.isPressed
            ? sprintSpeed
            : walkSpeed;

        float changeRate = input.sqrMagnitude > 0f
            ? acceleration
            : braking;

        horizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity,
            direction * targetSpeed,
            changeRate * dt
        );

        if (controller.isGrounded && verticalSpeed < 0f)
            verticalSpeed = -2f;

        verticalSpeed -= 20f * dt;

        Vector3 movement =
            horizontalVelocity + Vector3.up * verticalSpeed;

        controller.Move(movement * dt);
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

public class VRCameraSimulator : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float sprintMultiplier = 2f;
    [SerializeField] private float smoothing = 10f;

    [Header("Look Settings")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float maxLookAngle = 90f;

    [Header("Controls Info")]
    [SerializeField] private bool showControls = true;

    private Mouse mouse;
    private Keyboard keyboard;
    private Vector2 currentMouseDelta;
    private float rotationX = 0f;
    private Vector3 currentVelocity;
    private bool isLooking = false;

    void Start()
    {
        mouse = Mouse.current;
        keyboard = Keyboard.current;

        // Set initial rotation
        Vector3 currentRotation = transform.eulerAngles;
        rotationX = currentRotation.x;

        if (showControls)
        {
            Debug.Log("═══════════════════════════════════════════");
            Debug.Log("VR CAMERA SIMULATOR - CONTROLS:");
            Debug.Log("═══════════════════════════════════════════");
            Debug.Log("MOUSE RIGHT CLICK + MOVE = Look around");
            Debug.Log("W/A/S/D = Move forward/left/back/right");
            Debug.Log("Q/E = Move down/up");
            Debug.Log("SHIFT = Sprint (faster movement)");
            Debug.Log("ESC = Release mouse cursor");
            Debug.Log("═══════════════════════════════════════════");
        }
    }

    void Update()
    {
        if (mouse == null || keyboard == null) return;

        HandleLook();
        HandleMovement();
    }

    void HandleLook()
    {
        // Right mouse button to look around (like VR headset)
        if (mouse.rightButton.isPressed)
        {
            if (!isLooking)
            {
                isLooking = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Vector2 mouseDelta = mouse.delta.ReadValue();
            currentMouseDelta = Vector2.Lerp(currentMouseDelta, mouseDelta, Time.deltaTime * smoothing);

            // Rotate camera based on mouse movement
            float mouseX = currentMouseDelta.x * mouseSensitivity;
            float mouseY = currentMouseDelta.y * mouseSensitivity;

            rotationX -= mouseY;
            rotationX = Mathf.Clamp(rotationX, -maxLookAngle, maxLookAngle);

            transform.localRotation = Quaternion.Euler(rotationX, transform.localEulerAngles.y + mouseX, 0f);
        }
        else if (isLooking)
        {
            isLooking = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // ESC to release cursor
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            isLooking = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    void HandleMovement()
    {
        Vector3 moveDirection = Vector3.zero;

        // WASD movement
        if (keyboard.wKey.isPressed)
            moveDirection += transform.forward;
        if (keyboard.sKey.isPressed)
            moveDirection -= transform.forward;
        if (keyboard.aKey.isPressed)
            moveDirection -= transform.right;
        if (keyboard.dKey.isPressed)
            moveDirection += transform.right;

        // Q/E for up/down (like flying in VR)
        if (keyboard.qKey.isPressed)
            moveDirection += Vector3.down;
        if (keyboard.eKey.isPressed)
            moveDirection += Vector3.up;

        // Normalize to prevent faster diagonal movement
        if (moveDirection.magnitude > 1f)
            moveDirection.Normalize();

        // Apply sprint
        float currentSpeed = moveSpeed;
        if (keyboard.leftShiftKey.isPressed)
            currentSpeed *= sprintMultiplier;

        // Smooth movement
        Vector3 targetVelocity = moveDirection * currentSpeed;
        currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, Time.deltaTime * smoothing);

        // Apply movement
        transform.position += currentVelocity * Time.deltaTime;
    }

    void OnGUI()
    {
        if (!showControls) return;

        // Display controls on screen
        GUIStyle style = new GUIStyle();
        style.fontSize = 14;
        style.normal.textColor = Color.white;
        style.padding = new RectOffset(10, 10, 10, 10);

        string controls = "VR CAMERA SIMULATOR\n" +
                         "Right Click + Move Mouse = Look Around\n" +
                         "W/A/S/D = Move | Q/E = Up/Down\n" +
                         "Shift = Sprint | ESC = Release Cursor";

        GUI.Box(new Rect(10, 10, 300, 80), controls, style);
    }
}

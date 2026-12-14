using UnityEngine;
using UnityEngine.InputSystem;

public class MouseDiceThrow : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DiceController diceController;
    [SerializeField] private Camera mainCamera;

    [Header("Throw Settings")]
    [SerializeField] private float throwPower = 5f;
    [SerializeField] private float maxDragDistance = 2f;

    private Vector3 dragStartPos;
    private bool isDragging = false;
    private LineRenderer trajectoryLine;
    private Mouse mouse;

    void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        mouse = Mouse.current;

        // Create trajectory line
        trajectoryLine = gameObject.AddComponent<LineRenderer>();
        trajectoryLine.startWidth = 0.05f;
        trajectoryLine.endWidth = 0.05f;
        trajectoryLine.positionCount = 0;
        // Shader.Find devuelve null en el build si el shader no está incluido (quedaba rosa o con error).
        Shader lineShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (lineShader == null) lineShader = Shader.Find("Sprites/Default");
        if (lineShader != null)
            trajectoryLine.material = new Material(lineShader);
        trajectoryLine.startColor = Color.yellow;
        trajectoryLine.endColor = Color.red;
    }

    void Update()
    {
        if (mouse == null) return;
        HandleMouseInput();
    }

    void HandleMouseInput()
    {
        // Start drag
        if (mouse.leftButton.wasPressedThisFrame)
        {
            Ray ray = mainCamera.ScreenPointToRay(mouse.position.ReadValue());
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit))
            {
                if (hit.collider.gameObject == diceController.gameObject)
                {
                    isDragging = true;
                    dragStartPos = hit.point;
                }
            }
        }

        // During drag - show trajectory
        if (isDragging && mouse.leftButton.isPressed)
        {
            Vector3 currentMouseWorld = GetMouseWorldPosition();
            Vector3 dragVector = dragStartPos - currentMouseWorld;
            dragVector = Vector3.ClampMagnitude(dragVector, maxDragDistance);

            ShowTrajectory(dragVector);
        }

        // Release - throw dice
        if (isDragging && mouse.leftButton.wasReleasedThisFrame)
        {
            Vector3 currentMouseWorld = GetMouseWorldPosition();
            Vector3 dragVector = dragStartPos - currentMouseWorld;
            dragVector = Vector3.ClampMagnitude(dragVector, maxDragDistance);

            ThrowDice(dragVector);
            isDragging = false;
            trajectoryLine.positionCount = 0;
        }
    }

    Vector3 GetMouseWorldPosition()
    {
        Ray ray = mainCamera.ScreenPointToRay(mouse.position.ReadValue());
        Plane groundPlane = new Plane(Vector3.up, diceController.transform.position);
        float distance;

        if (groundPlane.Raycast(ray, out distance))
        {
            return ray.GetPoint(distance);
        }

        return diceController.transform.position;
    }

    void ShowTrajectory(Vector3 dragVector)
    {
        Vector3 throwDirection = (dragVector * throwPower).normalized;
        float power = dragVector.magnitude;

        trajectoryLine.positionCount = 10;
        Vector3 startPos = diceController.transform.position;

        for (int i = 0; i < 10; i++)
        {
            float t = i * 0.1f;
            Vector3 point = startPos + throwDirection * power * t * 2f;
            point.y -= 0.5f * 9.81f * t * t;
            trajectoryLine.SetPosition(i, point);
        }
    }

    void ThrowDice(Vector3 dragVector)
    {
        Vector3 throwDirection = dragVector.normalized;
        float power = Mathf.Clamp01(dragVector.magnitude / maxDragDistance);

        // Reduce the force significantly
        Vector3 force = throwDirection * throwPower * power * 0.5f;
        force.y = power * 2f; // Gentle upward component

        Vector3 randomTorque = new Vector3(
            Random.Range(-0.5f, 0.5f),
            Random.Range(-0.5f, 0.5f),
            Random.Range(-0.5f, 0.5f)
        );

        diceController.ThrowDice(force, randomTorque);
    }
}

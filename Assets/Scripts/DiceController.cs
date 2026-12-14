using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class DiceController : MonoBehaviour
{
    [Header("Dice Settings")]
    [SerializeField] private float throwForce = 10f;
    [SerializeField] private float torqueForce = 5f;
    [SerializeField] private float resetHeight = -5f;
    [SerializeField] private bool repositionInFrontOfCamera = true;
    [SerializeField] private float distanceFromCamera = 3f;
    [SerializeField] private float heightOffset = 1f;

    [Header("Dice Faces")]
    [SerializeField] private Transform[] diceFaces; // 6 faces

    private Rigidbody rb;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool isThrown = false;
    private bool hasLanded = false;
    private float landCheckDelay = 2f;
    private float throwTime;
    private Camera mainCamera;

    public System.Action<int> OnDiceLanded;

    XRGrabInteractable grab;
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        startPosition = transform.position;
        startRotation = transform.rotation;
        mainCamera = Camera.main;

        grab = GetComponent<XRGrabInteractable>();

        if (grab != null)
        {
            grab.selectExited.AddListener(OnReleased);
        }
    }

    void OnReleased(SelectExitEventArgs args)
    {
        // XRGrabInteractable restaura el isKinematic que tenía al agarrarlo; si el dado venía de
        // ResetDice (kinematic) se quedaba congelado en el aire. Al soltarlo siempre debe caer.
        if (rb != null)
            rb.isKinematic = false;

        isThrown = true;
        hasLanded = false;
        throwTime = Time.time;
    }

    void Update()
    {
        if (transform.position.y < resetHeight)
        {
            ResetDice();
        }

        if (isThrown && !hasLanded && Time.time - throwTime > 1.5f)
        {
            if (rb.linearVelocity.magnitude < 0.1f && rb.angularVelocity.magnitude < 0.1f)
            {
                CheckDiceValue();
            }
        }
    }

    public void ThrowDice(Vector3 direction, Vector3 torque)
    {
        if (isThrown && !hasLanded) return;

        hasLanded = false;
        isThrown = true;
        throwTime = Time.time;

        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        rb.AddForce(direction * throwForce, ForceMode.Impulse);
        rb.AddTorque(torque * torqueForce, ForceMode.Impulse);
    }

    void CheckDiceValue()
    {
        hasLanded = true;
        int topFace = GetTopFace();
        OnDiceLanded?.Invoke(topFace);
    }

    int GetTopFace()
    {
        int topFaceIndex = 0;
        float highestY = float.MinValue;

        for (int i = 0; i < diceFaces.Length; i++)
        {
            float faceY = diceFaces[i].position.y;
            if (faceY > highestY)
            {
                highestY = faceY;
                topFaceIndex = i;
            }
        }

        return topFaceIndex + 1; // Return 1-6
    }

    public void ResetDice()
    {
        rb.isKinematic = true;

        // Reposition in front of camera if enabled
        if (repositionInFrontOfCamera && mainCamera != null)
        {
            Vector3 cameraForward = mainCamera.transform.forward;
            cameraForward.y = 0; // Keep it horizontal
            cameraForward.Normalize();

            Vector3 newPosition = mainCamera.transform.position + cameraForward * distanceFromCamera;
            newPosition.y = mainCamera.transform.position.y - heightOffset;

            transform.position = newPosition;
            transform.rotation = startRotation;

        }
        else
        {
            transform.position = startPosition;
            transform.rotation = startRotation;
        }

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        isThrown = false;
        hasLanded = false;

        // Antes se quedaba kinematic para siempre: no caía ni se podía lanzar después del reset.
        rb.isKinematic = false;
    }
}

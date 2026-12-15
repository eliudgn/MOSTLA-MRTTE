using Unity.Netcode;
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

    /// <summary>
    /// Multijugador (los asigna TriviaNetworkSync): si este visor no es el dueño del dado, el
    /// lanzamiento / reinicio se reenvía al dueño, que es quien simula la física.
    /// Deben devolver true si se encargaron.
    /// </summary>
    public System.Func<Vector3, Vector3, bool> RemoteThrowHandler;
    public System.Func<Vector3, Quaternion, bool> RemoteResetHandler;

    NetworkObject netObject;

    /// <summary>True si este visor simula el dado (sin red, o dueño del NetworkObject).</summary>
    public bool HasLocalAuthority => netObject == null || !netObject.IsSpawned || netObject.IsOwner;

    XRGrabInteractable grab;
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        netObject = GetComponent<NetworkObject>();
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
        // Solo el dueño recoloca el dado (los demás lo reciben por red).
        if (HasLocalAuthority && transform.position.y < resetHeight)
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
        if (!HasLocalAuthority && RemoteThrowHandler != null && RemoteThrowHandler(direction, torque))
            return;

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
        // La posición se calcula con la cámara de QUIEN pide el reinicio (aparece frente a él),
        // aunque la física la aplique el dueño del dado.
        Vector3 newPosition = startPosition;
        Quaternion newRotation = startRotation;

        if (mainCamera == null)
            mainCamera = Camera.main;

        // Reposition in front of camera if enabled
        if (repositionInFrontOfCamera && mainCamera != null)
        {
            Vector3 cameraForward = mainCamera.transform.forward;
            cameraForward.y = 0; // Keep it horizontal
            cameraForward.Normalize();

            newPosition = mainCamera.transform.position + cameraForward * distanceFromCamera;
            newPosition.y = mainCamera.transform.position.y - heightOffset;
        }

        if (!HasLocalAuthority && RemoteResetHandler != null && RemoteResetHandler(newPosition, newRotation))
            return;

        ResetDiceAt(newPosition, newRotation);
    }

    /// <summary>Recoloca el dado en la pose indicada (lo ejecuta el dueño).</summary>
    public void ResetDiceAt(Vector3 position, Quaternion rotation)
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();

        rb.isKinematic = true;

        transform.position = position;
        transform.rotation = rotation;

        isThrown = false;
        hasLanded = false;

        // Antes se quedaba kinematic para siempre: no caía ni se podía lanzar después del reset.
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }
}

using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Restricción al mover Battery / Breadboard con XR (control con Grip o mano con hand tracking).
///
/// - Altura FIJA: se conserva la altura local que tiene en la escena (sobre la mesa). Así los cables,
///   LEDs y resistencias nunca quedan atravesando la placa ni flotando.
/// - Solo gira sobre el eje vertical del circuito (no se puede voltear ni inclinar).
/// - No sale de la zona de trabajo (límites en unidades de circuito alrededor del centro).
/// - Escala fija (el agarre a dos manos no la cambia).
/// - Sigue siendo hijo de "Components" durante el agarre: XRGrabInteractable lo des-emparenta al
///   agarrarlo (SetParent(null)); aquí se vuelve a emparentar para que todo el cálculo local
///   (cables, red, límites) siga funcionando aunque la mesa del MRTT se mueva.
/// - Con red, envía la pose a los demás jugadores (10 veces por segundo mientras se mueve).
///
/// Se aplica en LateUpdate y en onBeforeRender porque XRGrabInteractable (Instantaneous) fija la
/// pose en ambos momentos.
/// </summary>
[DefaultExecutionOrder(100)]
public class XRTabletopLock : MonoBehaviour
{
    [Tooltip("Mitad del área permitida en X/Z (unidades de circuito, la breadboard mide 10 x 5.5).")]
    public Vector2 boundsHalfExtents = new Vector2(14f, 10f);

    [Tooltip("Envíos por segundo de la pose por red mientras se agarra.")]
    public float networkSendRate = 10f;

    XRGrabInteractable grab;
    Transform originalParent;
    float lockedLocalY;
    Vector3 lockedLocalScale;
    bool locking;

    float nextSendTime;
    Vector3 lastSentPosition;
    Quaternion lastSentRotation;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        originalParent = transform.parent;
        lockedLocalY = transform.localPosition.y;
        lockedLocalScale = transform.localScale;

        if (grab == null)
            return;

        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);
    }

    void OnDestroy()
    {
        if (grab == null)
            return;

        grab.selectEntered.RemoveListener(OnGrabbed);
        grab.selectExited.RemoveListener(OnReleased);
    }

    void OnEnable()
    {
        Application.onBeforeRender += ApplyLock;
    }

    void OnDisable()
    {
        Application.onBeforeRender -= ApplyLock;
        locking = false;
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        // XRGrabInteractable.Grab() acaba de hacer SetParent(null): volver a Components.
        if (originalParent != null && transform.parent != originalParent)
            transform.SetParent(originalParent, true);

        locking = true;
    }

    void OnReleased(SelectExitEventArgs args)
    {
        if (grab != null && grab.isSelected)
            return; // todavía lo sostiene otra mano

        ApplyLock();
        locking = false;
        SendPose(force: true);
    }

    void LateUpdate()
    {
        ApplyLock();

        if (locking)
            SendPose(force: false);
    }

    void ApplyLock()
    {
        if (!locking)
            return;

        if (originalParent != null && transform.parent != originalParent)
            transform.SetParent(originalParent, true);

        Vector3 pos = transform.localPosition;
        pos.y = lockedLocalY;
        pos.x = Mathf.Clamp(pos.x, -boundsHalfExtents.x, boundsHalfExtents.x);
        pos.z = Mathf.Clamp(pos.z, -boundsHalfExtents.y, boundsHalfExtents.y);
        transform.localPosition = pos;

        // Solo giro sobre el eje vertical (relativo a Components).
        transform.localRotation = Quaternion.Euler(0f, transform.localEulerAngles.y, 0f);
        transform.localScale = lockedLocalScale;
    }

    void SendPose(bool force)
    {
        if (!CircuitSync.ShouldSend)
            return;

        if (!force && Time.unscaledTime < nextSendTime)
            return;

        Vector3 p = transform.localPosition;
        Quaternion r = transform.localRotation;
        if (!force && (p - lastSentPosition).sqrMagnitude < 1e-6f && Quaternion.Angle(r, lastSentRotation) < 0.1f)
            return;

        string path = CircuitSpace.GetPath(transform);
        if (path == null)
            return;

        nextSendTime = Time.unscaledTime + 1f / Mathf.Max(1f, networkSendRate);
        lastSentPosition = p;
        lastSentRotation = r;
        CircuitSync.Target.SendComponentPose(path, p, r);
    }
}

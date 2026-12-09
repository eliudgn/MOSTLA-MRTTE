using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Mientras se agarra el objeto (Battery, Breadboard) mantiene su altura y lo deja solo girar
/// alrededor del eje vertical, para que se deslice sobre la mesa sin inclinarse.
///
/// ANTES: la clase se llamaba XRTabletopClamp dentro de XRTabletopLock.cs; Unity exige que el
/// nombre coincida con el archivo, así que el componente aparecía como script faltante y nunca
/// se ejecutaba. Además guardaba la altura en Awake (si la mesa MR se reubicaba, saltaba a la
/// altura vieja); ahora se toma al momento de agarrar.
///
/// Se aplica en LateUpdate y en onBeforeRender porque el XRGrabInteractable (movimiento
/// Instantaneous) fija la pose en ambos momentos; así esta restricción queda por encima.
/// </summary>
[DefaultExecutionOrder(100)]
public class XRTabletopLock : MonoBehaviour
{
    XRGrabInteractable grab;
    float lockedY;
    bool locking;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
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
        if (locking)
            return; // segunda mano: se mantiene la altura tomada con la primera

        lockedY = transform.localPosition.y;
        locking = true;
    }

    void OnReleased(SelectExitEventArgs args)
    {
        if (grab != null && grab.isSelected)
            return; // todavía lo sostiene otra mano

        ApplyLock();
        locking = false;
    }

    void LateUpdate()
    {
        ApplyLock();
    }

    void ApplyLock()
    {
        if (!locking)
            return;

        Vector3 pos = transform.localPosition;
        pos.y = lockedY;
        transform.localPosition = pos;

        // Solo giro sobre el eje vertical (relativo al padre).
        transform.localRotation = Quaternion.Euler(0f, transform.localEulerAngles.y, 0f);
    }
}

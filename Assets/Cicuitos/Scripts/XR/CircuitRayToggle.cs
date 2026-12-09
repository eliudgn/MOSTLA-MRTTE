using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Atajo de depuración en el editor: la tecla R muestra/oculta el ray del circuito.
/// En Meta Quest no hay teclado (Keyboard.current es null), así que no hace nada.
/// </summary>
public class CircuitRayToggle : MonoBehaviour
{
    public GameObject circuitRay;

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || circuitRay == null)
            return;

        if (keyboard.rKey.wasPressedThisFrame)
            circuitRay.SetActive(!circuitRay.activeSelf);
    }
}

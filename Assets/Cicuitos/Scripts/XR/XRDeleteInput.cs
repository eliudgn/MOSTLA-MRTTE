using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Botón de borrar/cancelar del circuito.
/// - Si hay un cable o LED/resistencia a medio crear: lo cancela.
/// - Si no: borra lo seleccionado (cables / items).
///
/// La referencia del Inspector apuntaba a una acción del "XR Interaction Simulator", que no existe
/// en el Quest y además nunca se habilitaba. Ahora se usa también una acción propia ligada al
/// botón B del control derecho, que funciona aunque la referencia falle.
/// (En el editor, Supr ya lo maneja MouseInteraction.)
/// </summary>
public class XRDeleteInput : MonoBehaviour
{
    [Tooltip("Opcional. Acción adicional para borrar (p. ej. del simulador en el editor).")]
    public InputActionReference deleteAction;

    InputAction fallbackDeleteAction;

    void OnEnable()
    {
        if (fallbackDeleteAction == null)
        {
            fallbackDeleteAction = new InputAction("Circuit Delete", InputActionType.Button);
            fallbackDeleteAction.AddBinding("<XRController>{RightHand}/{SecondaryButton}"); // B
        }
        fallbackDeleteAction.Enable();

        if (deleteAction != null && deleteAction.action != null)
            deleteAction.action.Enable();
    }

    void OnDisable()
    {
        fallbackDeleteAction?.Disable();
        // deleteAction no se deshabilita: puede pertenecer a un asset compartido con otros sistemas.
    }

    void OnDestroy()
    {
        fallbackDeleteAction?.Dispose();
    }

    void Update()
    {
        var pressed = fallbackDeleteAction != null && fallbackDeleteAction.WasPressedThisFrame();
        if (!pressed && deleteAction != null && deleteAction.action != null)
            pressed = deleteAction.action.WasPressedThisFrame();

        if (!pressed)
            return;

        if (Item.justCreated != null)
        {
            XRMetalInteractable.CancelItemInCreation();
            return;
        }

        if (Wire.justCreated != null)
        {
            XRMetalInteractable.CancelWireInCreation();
            return;
        }

        Selection.DeleteSelection();
    }
}

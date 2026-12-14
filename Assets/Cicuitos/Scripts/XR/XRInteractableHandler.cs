using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Reacción genérica al seleccionar un objeto del circuito con XR (ray, Near-Far o mano).
/// - Battery / Breadboard: muestra sus propiedades (además se agarran con XRGrabInteractable).
/// - MetalStrip: muestra su voltaje.
/// - Item (LED/resistencia): lo selecciona (otra vez = deseleccionar).
/// Metales y cables tienen su propio script (XRMetalInteractable / XRWireInteractable).
/// </summary>
public class XRInteractableHandler : MonoBehaviour
{
    private XRBaseInteractable interactable;

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        if (interactable != null)
            interactable.selectEntered.AddListener(OnSelect);
    }

    private void OnDestroy()
    {
        if (interactable != null)
            interactable.selectEntered.RemoveListener(OnSelect);
    }

    private void OnSelect(SelectEnterEventArgs args)
    {
        CircuitLog.Info("XR SELECT -> " + gameObject.name);

        if (CompareTag("Battery") || CompareTag("Breadboard"))
        {
            UIManager.DisplayComponentProperties(gameObject);
        }
        else if (CompareTag("MetalStrip"))
        {
            UIManager.DisplayMetalStripProperties(gameObject);
        }
        else if (CompareTag("Item"))
        {
            // Mientras se crea un cable/item, apuntar a otro item no debe cambiar la selección.
            if (CircuitActions.IsCreating) return;

            if (TryGetComponent(out Properties props) && props.item != null)
                CircuitActions.SelectItem(props.item, toggle: true);
        }
    }
}

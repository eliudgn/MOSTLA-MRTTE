using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Cable seleccionable con XR (ray, Near-Far o mano).
/// - Hover: resalta el cable.
/// - Select: lo selecciona / deselecciona. Si es la pata de un LED/resistencia, selecciona el item.
/// </summary>
public class XRWireInteractable : MonoBehaviour
{
    private XRBaseInteractable interactable;

    private Wire wire;

    // El estado de selección se lee de Selection (fuente única de verdad).
    private bool Selected => wire != null && Selection.IsWireSelected(wire);

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        if (interactable == null) return;

        interactable.hoverEntered.AddListener(OnHoverEntered);
        interactable.hoverExited.AddListener(OnHoverExited);
        interactable.selectEntered.AddListener(OnSelectEntered);

        wire = GetComponent<Properties>().wire;
    }

    private void OnDestroy()
    {
        if (interactable == null) return;
        interactable.hoverEntered.RemoveListener(OnHoverEntered);
        interactable.hoverExited.RemoveListener(OnHoverExited);
        interactable.selectEntered.RemoveListener(OnSelectEntered);
    }

    // ---------------- HOVER ----------------

    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (!CanHighlight()) return;
        wire.lineRenderer.material = ResourcesManager.highlightWireMaterial;
    }

    private void OnHoverExited(HoverExitEventArgs args)
    {
        if (!CanHighlight()) return;
        wire.lineRenderer.material = WireManager.electricityPathView && WireManager.connectedWires.Contains(wire)
            ? ResourcesManager.yellow
            : wire.wireColor;
    }

    bool CanHighlight()
    {
        // El cable que se está creando no se resalta, y los seleccionados ya lo están.
        return wire != null && wire.lineRenderer != null && !Selected && wire != Wire.justCreated
               && (wire.parentItem == null || wire.parentItem != Item.justCreated);
    }

    // ---------------- SELECT ----------------

    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        if (wire == null) return;

        // Mientras se crea un cable o item, el cable apuntado no se selecciona (el clic es para un metal).
        if (CircuitActions.IsCreating) return;

        CircuitActions.SelectWireOrItsItem(wire, toggle: true);
    }
}

using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class XRWireInteractable : MonoBehaviour
{
    private XRBaseInteractable interactable;

    private Wire wire;

    // El estado de selección se lee de Selection (fuente única de verdad). Antes había un flag
    // local que se desincronizaba al borrar/deseleccionar desde otro sitio.
    private bool Selected => wire != null && Selection.IsWireSelected(wire);

    private void OnDestroy()
    {
        if (interactable == null) return;
        interactable.hoverEntered.RemoveListener(OnHoverEntered);
        interactable.hoverExited.RemoveListener(OnHoverExited);
        interactable.selectEntered.RemoveListener(OnSelectEntered);
    }

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();

        interactable.hoverEntered.AddListener(OnHoverEntered);
        interactable.hoverExited.AddListener(OnHoverExited);

        interactable.selectEntered.AddListener(OnSelectEntered);

        wire = GetComponent<Properties>().wire;
    }

    // ---------------- HOVER ----------------

    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (wire == null || Selected) return;

        wire.lineRenderer.material =
            ResourcesManager.highlightWireMaterial;
    }

    private void OnHoverExited(HoverExitEventArgs args)
    {
        if (wire == null || Selected) return;

        wire.lineRenderer.material =
            wire.wireColor;
    }

    // ---------------- SELECT ----------------

    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        if (wire == null) return;

        if (!Selected)
        {
            // Quitar el resaltado de hover antes de que Selection guarde el material "original";
            // si no, al deseleccionar el cable se quedaba resaltado para siempre.
            wire.lineRenderer.material = wire.wireColor;
            new Selection(wire);

            Debug.Log("WIRE SELECTED");
        }
        else
        {
            Selection.UnselectSelection();

            Debug.Log("WIRE UNSELECTED");
        }
    }
}
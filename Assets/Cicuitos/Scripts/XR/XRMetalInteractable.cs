using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Comportamiento XR de un terminal metálico (metales de la breadboard, mn y mp de la batería).
/// - Hover: resalta el metal y al salir restaura SU material original (no uno fijo).
/// - Select: inicia o termina un cable (o termina un LED/resistencia en creación).
/// - Al activarse, reclama su collider en el XRInteractionManager (ver XRColliderOwnership),
///   que es lo que impedía que el ray detectara "mp".
/// </summary>
public class XRMetalInteractable : MonoBehaviour
{
    XRBaseInteractable interactable;
    Renderer metalRenderer;

    Material materialBeforeHover;

    /// <summary>Material real del metal mientras está resaltado por hover (null si no hay hover).</summary>
    public Material MaterialBeforeHover => appliedHoverMaterial != null ? materialBeforeHover : null;
    Material appliedHoverMaterial;
    int hoverCount;

    bool clicked;

    // ---------------- SETUP ----------------

    void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();
        if (interactable == null)
        {
            Debug.LogWarning($"[XRMetalInteractable] '{name}' no tiene XR Simple Interactable.", this);
            enabled = false;
            return;
        }

        // El renderer puede no estar en este mismo objeto: se busca también en los hijos.
        metalRenderer = GetComponent<Renderer>();
        if (metalRenderer == null)
            metalRenderer = GetComponentInChildren<Renderer>();

        interactable.hoverEntered.AddListener(OnHoverEntered);
        interactable.hoverExited.AddListener(OnHoverExited);
        interactable.selectEntered.AddListener(OnSelectEntered);
    }

    void OnEnable()
    {
        if (interactable == null)
            return;

        // Un frame después, cuando la batería/breadboard ya registraron sus colliders.
        StartCoroutine(XRColliderOwnership.EnsureOwnCollidersNextFrame(interactable));
    }

    void OnDisable()
    {
        RestoreHoverMaterial();
        hoverCount = 0;
    }

    void OnDestroy()
    {
        if (interactable == null)
            return;

        interactable.hoverEntered.RemoveListener(OnHoverEntered);
        interactable.hoverExited.RemoveListener(OnHoverExited);
        interactable.selectEntered.RemoveListener(OnSelectEntered);
    }

    // ---------------- HOVER ----------------

    void OnHoverEntered(HoverEnterEventArgs args)
    {
        hoverCount++;
        if (hoverCount > 1 || metalRenderer == null)
            return;

        var highlight = ResourcesManager.highlightWireMaterial;
        if (highlight == null)
            return;

        materialBeforeHover = metalRenderer.sharedMaterial;
        appliedHoverMaterial = highlight;
        metalRenderer.sharedMaterial = highlight;
    }

    void OnHoverExited(HoverExitEventArgs args)
    {
        hoverCount = Mathf.Max(0, hoverCount - 1);
        if (hoverCount == 0)
            RestoreHoverMaterial();
    }

    void RestoreHoverMaterial()
    {
        if (metalRenderer == null || appliedHoverMaterial == null)
            return;

        // Solo se restaura si nadie más (p. ej. Selection) cambió el material mientras tanto.
        if (metalRenderer.sharedMaterial == appliedHoverMaterial && materialBeforeHover != null)
            metalRenderer.sharedMaterial = materialBeforeHover;

        appliedHoverMaterial = null;
        materialBeforeHover = null;
    }

    // ---------------- SELECT ----------------

    void OnSelectEntered(SelectEnterEventArgs args)
    {
        if (clicked)
            return;

        clicked = true;
        Invoke(nameof(ResetClick), 0.2f);

        HandleMetalClick(args);
    }

    void ResetClick()
    {
        clicked = false;
    }

    void HandleMetalClick(SelectEnterEventArgs args)
    {
        bool wasCreating = CircuitActions.IsCreating;

        // Toda la lógica (cable / LED / resistencia, terminar, cancelar, seleccionar) está en
        // CircuitActions, compartida con el ratón, el panel y la red.
        CircuitActions.OnMetalClicked(gameObject);

        // El extremo libre del cable/item nuevo sigue al interactor que lo empezó
        // (ray del control derecho, Near-Far de cualquier control o la mano).
        if (!wasCreating && CircuitActions.IsCreating)
            XRWireFollow.SetActiveInteractor(args.interactorObject);
    }

    /// <summary>Cancela el cable que se está creando (compatibilidad).</summary>
    public static void CancelWireInCreation()
    {
        if (Wire.justCreated != null && Item.justCreated == null)
            CircuitActions.CancelCreation();
    }

    /// <summary>Cancela el LED/resistencia que se está creando (compatibilidad).</summary>
    public static void CancelItemInCreation()
    {
        if (Item.justCreated != null)
            CircuitActions.CancelCreation();
    }
}

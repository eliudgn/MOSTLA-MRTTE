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

        HandleMetalClick();
    }

    void ResetClick()
    {
        clicked = false;
    }

    void HandleMetalClick()
    {
        // ---------- LED / RESISTENCIA EN CREACIÓN (iniciada con el ratón/teclado) ----------
        if (Item.justCreated != null)
        {
            FinishOrCancelItem(Item.justCreated);
            return;
        }

        // ---------------- PRIMER METAL ----------------
        if (Wire.justCreated == null)
        {
            new Wire(gameObject);
            return;
        }

        // ---------- MISMO METAL OTRA VEZ: cancelar el cable ----------
        var wire = Wire.justCreated;
        if (wire.startObject == gameObject)
        {
            CancelWireInCreation();
            return;
        }

        // ---------------- SEGUNDO METAL ----------------
        wire.endObject = gameObject;
        wire.FinishWireCreation();
        Wire.justCreated = null;

        if (WireManager.electricityPathView)
            WireManager.UpdateElectricityParameters();
    }

    void FinishOrCancelItem(Item item)
    {
        if (item.startObject == gameObject)
        {
            CancelItemInCreation();
            return;
        }

        // Misma secuencia que MouseInteraction al terminar un item.
        item.endObject = gameObject;
        item.wire2.endObject = gameObject;
        item.wire1.FinishWireCreation();
        item.wire2.FinishWireCreation();

        Item._registry.Add(item);
        item.UpdateItem();

        Item.justCreated = null;
        Wire.justCreated = null;

        if (WireManager.electricityPathView)
            WireManager.UpdateElectricityParameters();
    }

    /// <summary>Cancela el cable que se está creando (también lo usa el botón B).</summary>
    public static void CancelWireInCreation()
    {
        if (Wire.justCreated == null)
            return;

        if (Wire.justCreated.lineObject != null)
            Destroy(Wire.justCreated.lineObject);

        Wire.justCreated = null;
    }

    /// <summary>Cancela el LED/resistencia que se está creando.</summary>
    public static void CancelItemInCreation()
    {
        var item = Item.justCreated;
        if (item == null)
            return;

        if (item.itemObject != null) Destroy(item.itemObject);
        if (item.wire1 != null && item.wire1.lineObject != null) Destroy(item.wire1.lineObject);
        if (item.wire2 != null && item.wire2.lineObject != null) Destroy(item.wire2.lineObject);

        Item.justCreated = null;
        Wire.justCreated = null;
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Configura la interacción XR mientras el modo del circuito está activo y la restaura al salir.
///
/// CONTROLES (Meta Quest):
///   Trigger derecho (ray) .. crear cable / LED / resistencia, seleccionar cables e items
///   Grip (cualquier mano) .. agarrar y mover batería o breadboard
///   A ...................... cambiar herramienta: Cable -> LED -> Resistencia
///   B ...................... cancelar lo que se está creando / borrar lo seleccionado (XRDeleteInput)
///   X ...................... cambiar color del LED (nuevos y seleccionados)
///   Y ...................... mostrar/ocultar el recorrido de la corriente
/// MANOS (hand tracking):
///   Pellizco apuntando ..... igual que el trigger (metales, cables, items)
///   Pellizco/agarre cerca .. mover batería o breadboard
///   Panel flotante ......... herramientas, color, borrar, alturas, etc. (tocar o pellizcar)
/// </summary>
public class CircuitXRMode : MonoBehaviour
{
    public GameObject rightRayInteractor;

    [Tooltip("Si está activo, el ray derecho selecciona con el Trigger mientras el circuito está activo.")]
    public bool selectWithTrigger = true;

    [Tooltip("Botones A / X / Y del control para herramientas, color y ruta de corriente.")]
    public bool enableControllerShortcuts = true;

    [Tooltip("Permite que las manos (hand tracking) apunten a metales/cables y agarren componentes.")]
    public bool enableHandInteraction = true;

    XRRayInteractor ray;
    XRInputButtonReader originalSelectInput;
    XRInputButtonReader triggerSelectInput;

    InputAction toolAction;      // A
    InputAction colorAction;     // X
    InputAction pathViewAction;  // Y

    // Capas de interacción originales de los interactores que se modificaron
    readonly Dictionary<XRBaseInteractor, InteractionLayerMask> originalLayers = new();

    void OnEnable()
    {
        if (rightRayInteractor == null)
            Debug.LogWarning("[CircuitXRMode] Falta asignar 'Right Ray Interactor'.", this);
        else
        {
            rightRayInteractor.SetActive(true);
            if (selectWithTrigger)
                UseTriggerForSelect();
        }

        if (enableControllerShortcuts)
            EnableShortcuts();

        if (enableHandInteraction)
            ExtendInteractorLayers();
    }

    void OnDisable()
    {
        RestoreSelectInput();
        DisableShortcuts();
        RestoreInteractorLayers();

        // Al salir del modo no debe quedar nada a medio crear ni seleccionado.
        CircuitActions.CancelCreation();
        Selection.UnselectSelection();

        if (rightRayInteractor != null)
            rightRayInteractor.SetActive(false);
    }

    void OnDestroy()
    {
        toolAction?.Dispose();
        colorAction?.Dispose();
        pathViewAction?.Dispose();
    }

    void Update()
    {
        if (toolAction != null && toolAction.WasPressedThisFrame())
            CircuitActions.CycleTool();

        if (colorAction != null && colorAction.WasPressedThisFrame())
            CircuitActions.CycleLedColor();

        if (pathViewAction != null && pathViewAction.WasPressedThisFrame())
            CircuitActions.TogglePathView();
    }

    // ---------------- BOTONES ----------------

    void EnableShortcuts()
    {
        toolAction ??= CreateButton("Circuit Tool", "<XRController>{RightHand}/{PrimaryButton}");
        colorAction ??= CreateButton("Circuit LED Color", "<XRController>{LeftHand}/{PrimaryButton}");
        pathViewAction ??= CreateButton("Circuit Path View", "<XRController>{LeftHand}/{SecondaryButton}");

        toolAction.Enable();
        colorAction.Enable();
        pathViewAction.Enable();
    }

    void DisableShortcuts()
    {
        toolAction?.Disable();
        colorAction?.Disable();
        pathViewAction?.Disable();
    }

    static InputAction CreateButton(string name, string binding)
    {
        var action = new InputAction(name, InputActionType.Button);
        action.AddBinding(binding);
        return action;
    }

    // ---------------- TRIGGER PARA SELECCIONAR ----------------

    void UseTriggerForSelect()
    {
        if (ray == null)
            ray = rightRayInteractor.GetComponent<XRRayInteractor>();
        if (ray == null)
            return;

        if (triggerSelectInput == null)
        {
            // Acciones propias embebidas (no dependen de referencias del Inspector).
            triggerSelectInput = new XRInputButtonReader("Circuit Ray Select", null, false,
                XRInputButtonReader.InputSourceMode.InputAction);
            triggerSelectInput.inputActionPerformed.AddBinding("<XRController>{RightHand}/{TriggerButton}");
            triggerSelectInput.inputActionValue.AddBinding("<XRController>{RightHand}/{Trigger}");
        }

        if (ray.selectInput == triggerSelectInput)
            return;

        originalSelectInput = ray.selectInput;
        // El setter de XRI habilita/deshabilita las acciones embebidas automáticamente.
        ray.selectInput = triggerSelectInput;
    }

    void RestoreSelectInput()
    {
        if (ray == null || originalSelectInput == null)
            return;

        if (ray.selectInput == triggerSelectInput)
            ray.selectInput = originalSelectInput;

        originalSelectInput = null;
    }

    // ---------------- MANOS Y NEAR-FAR ----------------

    /// <summary>
    /// - Todos los Near-Far (controles y manos) incluyen la capa "Near" para agarrar batería/breadboard.
    /// - Los interactores de las MANOS incluyen además "Ray" para apuntar a metales, cables e items
    ///   con el pellizco (los controles no: para eso está el ray derecho y no habría dos rayos).
    /// Se restaura todo al salir del modo.
    /// </summary>
    void ExtendInteractorLayers()
    {
        InteractionLayerMask near = XRSetupUtility.GetLayerMask(XRSetupUtility.NearLayerName);
        InteractionLayerMask rayLayer = XRSetupUtility.GetLayerMask(XRSetupUtility.RayLayerName);
        InteractionLayerMask nearAndRay = near.value | rayLayer.value;

        var handRoots = new List<Transform>();
        var modality = FindFirstObjectByType<XRInputModalityManager>(FindObjectsInactive.Include);
        if (modality != null)
        {
            if (modality.leftHand != null) handRoots.Add(modality.leftHand.transform);
            if (modality.rightHand != null) handRoots.Add(modality.rightHand.transform);
        }

        foreach (var nearFar in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool isHand = IsUnderAny(nearFar.transform, handRoots);
            AddLayers(nearFar, isHand ? nearAndRay : near);
        }

        // Otros interactores de las manos (p. ej. Direct/Ray de manos en otros rigs)
        foreach (var root in handRoots)
            foreach (var interactor in root.GetComponentsInChildren<XRBaseInteractor>(true))
                if (interactor is XRDirectInteractor || interactor is XRRayInteractor)
                    AddLayers(interactor, nearAndRay);
    }

    void AddLayers(XRBaseInteractor interactor, InteractionLayerMask extra)
    {
        if (interactor == null || originalLayers.ContainsKey(interactor))
            return;

        originalLayers[interactor] = interactor.interactionLayers;
        interactor.interactionLayers = interactor.interactionLayers.value | extra.value;
    }

    void RestoreInteractorLayers()
    {
        foreach (var pair in originalLayers)
            if (pair.Key != null)
                pair.Key.interactionLayers = pair.Value;
        originalLayers.Clear();
    }

    static bool IsUnderAny(Transform t, List<Transform> roots)
    {
        foreach (var root in roots)
            if (root != null && t.IsChildOf(root))
                return true;
        return false;
    }
}

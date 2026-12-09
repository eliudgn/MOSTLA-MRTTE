using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Activa el Ray derecho solo mientras el modo de juego del circuito está activo.
///
/// Además, mientras el circuito está activo el ray SELECCIONA CON EL TRIGGER (gatillo).
/// En "XRI Default Input Actions", la acción "Select" está ligada al Grip; por eso antes los
/// cables solo se creaban con el Grip. El Near-Far Interactor no se toca: sigue agarrando con Grip.
/// Al salir del modo se restaura la entrada original del ray.
/// </summary>
public class CircuitXRMode : MonoBehaviour
{
    public GameObject rightRayInteractor;

    [Tooltip("Si está activo, el ray derecho selecciona con el Trigger mientras el circuito está activo.")]
    public bool selectWithTrigger = true;

    XRRayInteractor ray;
    XRInputButtonReader originalSelectInput;
    XRInputButtonReader triggerSelectInput;

    void OnEnable()
    {
        if (rightRayInteractor == null)
        {
            Debug.LogWarning("[CircuitXRMode] Falta asignar 'Right Ray Interactor'.", this);
            return;
        }

        rightRayInteractor.SetActive(true);

        if (selectWithTrigger)
            UseTriggerForSelect();
    }

    void OnDisable()
    {
        RestoreSelectInput();

        if (rightRayInteractor != null)
            rightRayInteractor.SetActive(false);
    }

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
}

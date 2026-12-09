using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Configura objetos del circuito para XR (en editor con SetupAllMetalsXR o en ejecución para
/// cables, LEDs, resistencias, etc.).
///
/// Interaction Layers usadas (Project Settings > XR Interaction Toolkit > Interaction Layers):
///  - "Near": objetos que se agarran con el Near-Far Interactor (Battery, Breadboard).
///  - "Ray" : objetos que se apuntan con el Ray derecho (metales, cables, items).
/// Si alguna capa no existe se usa "Default" para no dejar el objeto inaccesible.
/// </summary>
public static class XRSetupUtility
{
    public const string NearLayerName = "Near";
    public const string RayLayerName = "Ray";

    public static void MakeXRInteractable(GameObject obj)
    {
        if (obj == null)
            return;

        // Evitar duplicados
        if (obj.GetComponent<XRBaseInteractable>() != null)
            return;

        // 1) El collider SIEMPRE antes que el interactuable: XRBaseInteractable recoge sus
        //    colliders en Awake, que se ejecuta dentro de AddComponent.
        if (obj.GetComponent<Collider>() == null)
        {
            BoxCollider box = obj.AddComponent<BoxCollider>();
            box.isTrigger = false;
        }

        // BATTERY / BREADBOARD → se agarran con el Near-Far
        if (obj.CompareTag("Battery") || obj.CompareTag("Breadboard"))
        {
            Rigidbody rb = obj.GetComponent<Rigidbody>();
            if (rb == null)
                rb = obj.AddComponent<Rigidbody>();

            rb.useGravity = false;
            rb.isKinematic = true; // igual que la Battery de la escena: no sale empujada por colisiones
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            XRGrabInteractable grab = obj.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;
            grab.snapToColliderVolume = false;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.interactionLayers = GetLayerMask(NearLayerName);
        }
        // METALES, CABLES, ITEMS → se apuntan con el Ray
        else
        {
            XRSimpleInteractable simple = obj.AddComponent<XRSimpleInteractable>();
            // Ray + Default: el ray derecho los detecta y se conserva la compatibilidad
            // con interactores que usen Default.
            simple.interactionLayers = GetLayerMask(RayLayerName) | InteractionLayerMask.GetMask("Default");
        }

        obj.AddComponent<XRInteractableHandler>();

        // 2) Que cada collider quede registrado con el interactuable que le corresponde.
        //    (En modo edición no hay registro en el manager; no hace falta.)
        if (Application.isPlaying)
            XRColliderOwnership.ResolveHierarchy(obj);
    }

    /// <summary>Máscara de una Interaction Layer por nombre, con "Default" como respaldo.</summary>
    public static InteractionLayerMask GetLayerMask(string layerName)
    {
        int mask = InteractionLayerMask.GetMask(layerName);
        if (mask == 0)
            mask = InteractionLayerMask.GetMask("Default");
        return mask;
    }
}

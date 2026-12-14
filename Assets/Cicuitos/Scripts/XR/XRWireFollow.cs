using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

/// <summary>
/// Mueve el extremo libre del cable (o LED/resistencia) que se está creando hacia donde apunta
/// el interactor que lo empezó:
///  - XRRayInteractor (control derecho): punto de impacto del ray.
///  - NearFarInteractor (controles o MANOS con hand tracking): final de la curva de selección;
///    si la mano está "cerca" (sin curva), la posición de su attach point.
/// Si nadie lo empezó por XR (ratón), usa el ray asignado en el Inspector.
/// </summary>
public class XRWireFollow : MonoBehaviour
{
    [Tooltip("Ray por defecto (el del control derecho).")]
    public XRRayInteractor rayInteractor;

    static IXRInteractor activeInteractor;

    /// <summary>true mientras el ratón (editor/PC) controla el cable en creación.</summary>
    public static bool mouseControlled;

    /// <summary>Lo llama XRMetalInteractable al empezar un cable/item.</summary>
    public static void SetActiveInteractor(IXRInteractor interactor)
    {
        activeInteractor = interactor;
        mouseControlled = false;
    }

    void Update()
    {
        if (!CircuitActions.IsCreating)
        {
            activeInteractor = null;
            mouseControlled = false;
            return;
        }

        if (mouseControlled)
            return;

        Wire wire = Wire.justCreated;
        if (wire == null || wire.lineRenderer == null) return;

        if (TryGetPoint(out Vector3 point))
        {
            wire.SetFreeEndPosition(point);
            Item.justCreated?.UpdateItem();
        }
    }

    bool TryGetPoint(out Vector3 point)
    {
        point = default;
        var interactor = activeInteractor;

        // Interactor destruido o desactivado (p. ej. la mano dejó de rastrearse)
        if (interactor is Object unityObject && (unityObject == null || !((Behaviour)unityObject).isActiveAndEnabled))
            interactor = null;

        if (interactor == null)
            interactor = rayInteractor;

        if (interactor is XRRayInteractor ray)
        {
            if (ray.TryGetCurrent3DRaycastHit(out RaycastHit hit))
            {
                point = hit.point;
                return true;
            }
            return false;
        }

        if (interactor is ICurveInteractionDataProvider curve)
        {
            var type = curve.TryGetCurveEndPoint(out point);
            if (type == EndPointType.EmptyCastHit || type == EndPointType.ValidCastHit)
                return true;
        }

        if (interactor != null)
        {
            // Mano/control en modo cercano: seguir la punta del interactor.
            point = interactor.GetAttachTransform(null).position;
            return true;
        }

        return false;
    }
}

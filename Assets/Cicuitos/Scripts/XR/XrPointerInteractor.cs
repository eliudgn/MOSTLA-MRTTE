using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Depuración: escribe en consola el objeto que toca el ray (solo con CIRCUIT_DEBUG).
/// La clase se llamaba XRPointerInteractor pero el archivo XrPointerInteractor.cs: Unity no la
/// encontraba ("missing script"). Ahora coinciden.
/// </summary>
public class XrPointerInteractor : MonoBehaviour
{
    private XRRayInteractor rayInteractor;

    private GameObject lastHitObject;

    private void Awake()
    {
        rayInteractor = GetComponent<XRRayInteractor>();
    }

#if CIRCUIT_DEBUG
    void Update()
    {
        if (rayInteractor == null) return;

        if (rayInteractor.TryGetCurrent3DRaycastHit(out RaycastHit hit))
        {
            GameObject hitObject = hit.collider.gameObject;

            if (hitObject != lastHitObject)
            {
                lastHitObject = hitObject;
                Debug.Log("XR Hit: " + hitObject.name);
            }
        }
        else
        {
            lastHitObject = null;
        }
    }
#endif
}

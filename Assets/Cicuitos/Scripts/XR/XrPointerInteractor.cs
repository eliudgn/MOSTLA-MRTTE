using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class XRPointerInteractor : MonoBehaviour
{
    private XRRayInteractor rayInteractor;

    private GameObject lastHitObject;

    private void Awake()
    {
        rayInteractor = GetComponent<XRRayInteractor>();
    }

    void Update()
    {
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
}
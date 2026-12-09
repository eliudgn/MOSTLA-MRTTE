using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class XRWireFollow : MonoBehaviour
{
    public XRRayInteractor rayInteractor;

    void Update()
    {
        if (Wire.justCreated == null) return;
        if (rayInteractor == null) return;

        if (rayInteractor.TryGetCurrent3DRaycastHit(out RaycastHit hit))
        {
            Wire wire = Wire.justCreated;

            wire.lineRenderer.SetPosition(
                wire.verticesAmount - 1,
                hit.point
            );

            wire.UpdatePointsOfWire();
        }
    }
}
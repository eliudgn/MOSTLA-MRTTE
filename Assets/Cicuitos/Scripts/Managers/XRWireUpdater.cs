using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Mantiene los cables (y LEDs/resistencias) pegados a un componente mientras se mueve con XR.
/// Al soltarlo, re-hornea los MeshCollider de los cables para que el ray los siga detectando
/// en su nueva posición (antes se quedaban en la posición vieja).
/// </summary>
[DefaultExecutionOrder(110)] // después de XRTabletopLock (100), que corrige la pose del agarre
public class XRWireUpdater : MonoBehaviour
{
    private XRGrabInteractable grab;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        if (grab != null)
            grab.selectExited.AddListener(OnReleased);
    }

    void OnDestroy()
    {
        if (grab != null)
            grab.selectExited.RemoveListener(OnReleased);
    }

    void LateUpdate()
    {
        if (grab != null && grab.isSelected)
        {
            Wire.UpdateWirePositionComponent(gameObject);
            Item.UpdateItemAll(gameObject);
        }
    }

    void OnReleased(SelectExitEventArgs args)
    {
        Wire.UpdateWirePositionComponent(gameObject);
        Item.UpdateItemAll(gameObject);

        foreach (Wire wire in Wire._registry)
        {
            if (wire.startObject == null || wire.endObject == null)
                continue;

            if (wire.startObject.transform.IsChildOf(transform) || wire.endObject.transform.IsChildOf(transform)
                || (wire.parentItem != null && wire.parentItem.startObject != null && wire.parentItem.startObject.transform.IsChildOf(transform)))
                wire.UpdateMeshOfWire();
        }
    }
}

using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class NoReparentOnGrab : MonoBehaviour
{
    private Transform originalParent;
    private XRGrabInteractable grab;
    private NetworkObject netObj;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        netObj = GetComponent<NetworkObject>();

        originalParent = transform.parent;

        grab.selectEntered.AddListener(OnGrab);
        grab.selectExited.AddListener(OnRelease);
    }

    void OnDestroy()
    {
        grab.selectEntered.RemoveListener(OnGrab);
        grab.selectExited.RemoveListener(OnRelease);
    }

    void OnGrab(SelectEnterEventArgs args)
    {
        // No dejamos que XR lo reparenté
        transform.SetParent(originalParent);
    }

    void OnRelease(SelectExitEventArgs args)
    {
        // ⚠️ IMPORTANTE: No tocar el parent si es NetworkObject
        if (netObj != null && netObj.IsSpawned)
            return;

        transform.SetParent(originalParent);
    }
}

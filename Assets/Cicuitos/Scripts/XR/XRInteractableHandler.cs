using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class XRInteractableHandler : MonoBehaviour
{
    private XRBaseInteractable interactable;

    private void Awake()
    {
        interactable = GetComponent<XRBaseInteractable>();

        interactable.selectEntered.AddListener(OnSelect);
    }

    private void OnDestroy()
    {
        interactable.selectEntered.RemoveListener(OnSelect);
    }

    private void OnSelect(SelectEnterEventArgs args)
    {
        Debug.Log("XR SELECT -> " + gameObject.name);

        // COMPONENTS

        if (CompareTag("Battery") || CompareTag("Breadboard"))
        {
            UIManager.DisplayComponentProperties(gameObject);
        }

        // METAL STRIP

        else if (CompareTag("MetalStrip"))
        {
            UIManager.DisplayMetalStripProperties(gameObject);
        }

        // METALS

        else if (CompareTag("Metal"))
        {
            Debug.Log("METAL CLICKED");
        }

        // ITEMS

        else if (CompareTag("Item"))
        {
            Debug.Log("ITEM CLICKED");
        }

        // WIRES

        else if (CompareTag("Wire"))
        {
            Debug.Log("WIRE CLICKED");
        }
    }
}
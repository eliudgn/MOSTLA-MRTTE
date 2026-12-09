using UnityEngine;
using UnityEditor;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class AddXRInteractables
{
    [MenuItem("Tools/Add XR Simple Interactable To Metals")]
    static void AddInteractables()
    {
        GameObject[] allObjects = Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);

        int count = 0;

        foreach (GameObject obj in allObjects)
        {
            if (obj.CompareTag("Metal"))
            {
                if (obj.GetComponent<XRSimpleInteractable>() == null)
                {
                    obj.AddComponent<XRSimpleInteractable>();
                    count++;
                }
            }
        }

        Debug.Log("Added XRSimpleInteractable to " + count + " Metal objects.");
    }
}
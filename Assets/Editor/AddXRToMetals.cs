using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class AddXRToMetals
{
    [MenuItem("Tools/Add XR To Metals")]
    static void AddXR()
    {
        GameObject[] metals =
            GameObject.FindGameObjectsWithTag("Metal");

        foreach (GameObject metal in metals)
        {
            if (metal.GetComponent<XRSimpleInteractable>() == null)
            {
                metal.AddComponent<XRSimpleInteractable>();
            }

            if (metal.GetComponent<XRMetalInteractable>() == null)
            {
                metal.AddComponent<XRMetalInteractable>();
            }
        }

        Debug.Log("XR added to metals!");
    }
}
using UnityEngine;

public class SetupAllMetalsXR : MonoBehaviour
{
    [ContextMenu("Setup XR Metals")]
    public void SetupXRMetals()
    {
        GameObject[] metals = GameObject.FindGameObjectsWithTag("Metal");

        foreach (GameObject metal in metals)
        {
            XRSetupUtility.MakeXRInteractable(metal);
        }

        Debug.Log("XR setup complete for metals: " + metals.Length);
    }
}
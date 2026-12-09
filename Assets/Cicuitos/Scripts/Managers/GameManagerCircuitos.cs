using UnityEngine;

public class GameManagerCircuitos : MonoBehaviour
{
    public static Camera cam;
    public static int tabItem = 0;
    public static float mapLimit = 12f;

    private void Awake()
    {
        cam = GameObject.FindGameObjectWithTag("MainCamera").GetComponent<Camera>();
        ResourcesManager.LoadResources();
        ComponentsManager.CreateAllObjects();
    }

    void Start()
    {
        InvokeRepeating(nameof(UpdateElectricity), 1f, 1f);
    }

    void UpdateElectricity()
    {
        WireManager.UpdateElectricityParameters();
        NodeManager.CalculateNodes();
    }
}

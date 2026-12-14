using UnityEngine;

public class GameManagerCircuitos : MonoBehaviour
{
    public static Camera cam;
    public static int tabItem = 0;
    public static float mapLimit = 12f;

    [Tooltip("Crea el panel flotante (uGUI en mundo) para usar el circuito en Meta Quest.")]
    public bool createFloatingPanel = true;

    private void Awake()
    {
        FindCamera();
        ResourcesManager.LoadResources();
        ComponentsManager.CreateAllObjects();
    }

    /// <summary>Busca la cámara principal (en el MRTT la del XR Origin puede activarse después).</summary>
    public static void FindCamera()
    {
        if (cam != null) return;
        cam = Camera.main;
        if (cam == null)
        {
            var camObject = GameObject.FindGameObjectWithTag("MainCamera");
            if (camObject != null) cam = camObject.GetComponent<Camera>();
        }
    }

    void Start()
    {
        if (createFloatingPanel)
            CircuitPanel.Create(transform);

        InvokeRepeating(nameof(UpdateElectricity), 1f, 1f);
    }

    void OnDisable()
    {
        // Al ocultar el modo (o salir) no deben quedar acciones a medias.
        CircuitActions.CancelCreation();
    }

    void OnDestroy()
    {
        // Las listas estáticas (cables, items, nodos, selección) guardaban referencias a objetos
        // destruidos al cambiar de escena. Se limpian aquí y al iniciar el juego.
        CircuitActions.ResetStatics();
        cam = null;
    }

    void UpdateElectricity()
    {
        WireManager.UpdateElectricityParameters();
        NodeManager.CalculateNodes();
    }
}

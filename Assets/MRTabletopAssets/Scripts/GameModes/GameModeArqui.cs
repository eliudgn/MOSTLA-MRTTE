using UnityEngine;
using Unity.Netcode;
using XRMultiplayer;
using UnityEngine.XR.Templates.MRTTabletopAssets;

public class GameModeArqui : MonoBehaviour, IGameMode
{
    public int gameModeID => m_GameModeID;

    [SerializeField] int m_GameModeID = 6;
    [SerializeField] GameObject modelToView;

    Rigidbody[] bodies;
    Vector3[] startPos;
    Quaternion[] startRot;

    void Awake()
    {
        // Antes esto se hacía en Start DESPUÉS de ocultar el modelo, y GetComponentsInChildren
        // ignora objetos inactivos: la lista quedaba vacía y el reset no hacía nada. Además
        // ShowGameMode puede llamarse (al conectarse la red) antes de Start -> NullReference.
        CachePieces();
    }

    private void Start()
    {
        HideGameMode();
    }

    void CachePieces()
    {
        if (bodies != null || modelToView == null) return;

        bodies = modelToView.GetComponentsInChildren<Rigidbody>(true);

        startPos = new Vector3[bodies.Length];
        startRot = new Quaternion[bodies.Length];

        // Poses LOCALES: si la mesa del MRTT se mueve, el reset sigue siendo correcto.
        for (int i = 0; i < bodies.Length; i++)
        {
            startPos[i] = bodies[i].transform.localPosition;
            startRot[i] = bodies[i].transform.localRotation;
        }
    }

    public void HideGameMode()
    {
        modelToView.SetActive(false);
    }

    public void OnGameModeEnd()
    {
    }

    public void OnGameModeStart()
    {
        ShowGameMode();
    }

    public void ShowGameMode()
    {
        modelToView.SetActive(true);
        ResetAllPieces();
    }

    void ResetAllPieces()
    {
        CachePieces();
        if (bodies == null) return;

        for (int i = 0; i < bodies.Length; i++)
        {
            Rigidbody rb = bodies[i];
            if (rb == null) continue;

            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            // pequeño offset para evitar atravesar la mesa
            rb.transform.localPosition = startPos[i];
            rb.transform.localRotation = startRot[i];
            rb.transform.position += Vector3.up * 0.002f;

            rb.Sleep();
        }
    }

    // 🔥 AQUÍ VA EL UPDATE (afuera de todas las funciones)
    void Update()
    {
        // Solo checa si el modo está activo
        if (modelToView == null || !modelToView.activeSelf || bodies == null) return;

        foreach (var rb in bodies)
        {
            if (rb != null && rb.transform.position.y < -1f)
            {
                ResetAllPieces();
                break;
            }
        }
    }
}
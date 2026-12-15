using UnityEngine;
using Unity.Netcode;
using XRMultiplayer;
using UnityEngine.XR.Templates.MRTTabletopAssets;

public class GameModeHumanidades : MonoBehaviour, IGameMode
{
    public int gameModeID => m_GameModeID;

    [SerializeField] int m_GameModeID = 2;
    [SerializeField] GameObject modelToView;

    Rigidbody[] bodies;
    NetworkObject[] netObjects;
    Vector3[] startPos;
    Quaternion[] startRot;

    // Multijugador: si el contenido tiene NetworkObjects se oculta sin desactivarlo (ver
    // ModeContentVisibility); si no, se sigue usando SetActive como antes.
    ModeContentVisibility m_Visibility;
    bool m_VisibilityReady;

    void Awake()
    {
        // Antes esto se hacía en Start DESPUÉS de ocultar el modelo, y GetComponentsInChildren
        // ignora objetos inactivos: la lista quedaba vacía y el reset no hacía nada. Además
        // ShowGameMode puede llamarse (al conectarse la red) antes de Start -> NullReference.
        CachePieces();
        EnsureVisibility();
    }

    void EnsureVisibility()
    {
        if (m_VisibilityReady) return;
        m_VisibilityReady = true;
        m_Visibility = ModeContentVisibility.Setup(modelToView);
    }

    private void Start()
    {
        HideGameMode();
    }

    void CachePieces()
    {
        if (bodies != null || modelToView == null) return;

        bodies = modelToView.GetComponentsInChildren<Rigidbody>(true);

        netObjects = new NetworkObject[bodies.Length];
        startPos = new Vector3[bodies.Length];
        startRot = new Quaternion[bodies.Length];

        // Poses LOCALES: si la mesa del MRTT se mueve, el reset sigue siendo correcto.
        for (int i = 0; i < bodies.Length; i++)
        {
            netObjects[i] = bodies[i].GetComponent<NetworkObject>();
            startPos[i] = bodies[i].transform.localPosition;
            startRot[i] = bodies[i].transform.localRotation;
        }
    }

    public void HideGameMode()
    {
        EnsureVisibility();
        ModeContentVisibility.Apply(modelToView, m_Visibility, false);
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
        EnsureVisibility();
        ModeContentVisibility.Apply(modelToView, m_Visibility, true);
        ResetAllPieces();
    }

    /// <summary>
    /// En red solo el DUEÑO de cada pieza la recoloca; su NetworkTransform lo replica a los demás.
    /// Si todos la movieran a la vez, quien no es dueño vería un salto hasta la siguiente actualización.
    /// </summary>
    bool CanMove(int i)
    {
        var no = netObjects != null ? netObjects[i] : null;
        return no == null || !no.IsSpawned || no.IsOwner;
    }

    void ResetAllPieces()
    {
        CachePieces();
        if (bodies == null) return;

        for (int i = 0; i < bodies.Length; i++)
        {
            Rigidbody rb = bodies[i];
            if (rb == null || !CanMove(i)) continue;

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

    void Update()
    {
        // Solo checa si el modo está activo
        if (bodies == null || !ModeContentVisibility.IsShown(modelToView, m_Visibility)) return;

        for (int i = 0; i < bodies.Length; i++)
        {
            var rb = bodies[i];
            if (rb != null && CanMove(i) && rb.transform.position.y < -1f)
            {
                ResetAllPieces();
                break;
            }
        }
    }
}

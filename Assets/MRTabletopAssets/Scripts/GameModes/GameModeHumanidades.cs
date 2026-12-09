using Chess.Game;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Templates.MRTTabletopAssets;
using XRMultiplayer;

public class GameModeHumanidades : MonoBehaviour, IGameMode
{
    public int gameModeID => m_GameModeID;

    [SerializeField] int m_GameModeID = 2;
    [SerializeField] GameObject modelToView;

    Rigidbody[] bodies;
    Vector3[] startPos;
    Quaternion[] startRot;

    private void Start()
    {
        HideGameMode();

        bodies = modelToView.GetComponentsInChildren<Rigidbody>();

        startPos = new Vector3[bodies.Length];
        startRot = new Quaternion[bodies.Length];

        for (int i = 0; i < bodies.Length; i++)
        {
            startPos[i] = bodies[i].transform.position;
            startRot[i] = bodies[i].transform.rotation;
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

        // 🔥 Forzar reinicio del GameManager
        var gm = modelToView.GetComponentInChildren<GameManager>();
        if (gm != null)
        {
            gm.enabled = false;
            gm.enabled = true;
        }
    }

    void ResetAllPieces()
    {
        for (int i = 0; i < bodies.Length; i++)
        {
            Rigidbody rb = bodies[i];

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            // 🔥 pequeño offset para evitar atravesar la mesa
            rb.transform.position = startPos[i] + Vector3.up * 0.002f;
            rb.transform.rotation = startRot[i];

            rb.Sleep();
        }
    }

    // 🔥 AQUÍ VA EL UPDATE (afuera de todas las funciones)
    void Update()
    {
        // Solo checa si el modo está activo
        if (!modelToView.activeSelf) return;

        foreach (var rb in bodies)
        {
            if (rb.transform.position.y < -1f)
            {
                ResetAllPieces();
                break;
            }
        }
    }
}
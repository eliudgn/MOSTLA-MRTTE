using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// Modo de juego "Ingeniería" (simulador de circuitos), ahora en red.
///
/// RED (Netcode for GameObjects):
///  - Es un NetworkBehaviour: necesita un NetworkObject en este objeto o en un padre.
///    Menú de Unity: Tools > Circuitos > Configurar red del modo Ingeniería (lo agrega si falta).
///  - Este script solo TRANSPORTA mensajes de texto entre jugadores; no conoce el simulador
///    (vive en otro ensamblado). El simulador (CircuitNetworkBridge, en Assets/Cicuitos) se
///    suscribe a los eventos estáticos de aquí y convierte sus acciones en mensajes.
///  - Cada jugador aplica sus acciones al instante y las envía a los demás (SendTo.NotMe).
///  - Quien entra tarde pide el estado completo al dueño del objeto (SendTo.Owner).
///  - Sin red (o sin NetworkObject) todo funciona en local como antes.
/// </summary>
public class GameModeIngeniería : NetworkBehaviour, IGameMode
{
    public int gameModeID => m_GameModeID;

    [SerializeField] int m_GameModeID = 4;
    [SerializeField] GameObject modelToView;

    public static GameModeIngeniería Instance { get; private set; }

    // ---------- Eventos para el simulador (Assembly-CSharp) ----------
    /// <summary>Mensaje de otro jugador.</summary>
    public static event Action<string> MessageReceived;
    /// <summary>true al conectarse (spawn), false al desconectarse.</summary>
    public static event Action<bool> NetworkStateChanged;
    /// <summary>Lo pide el dueño para enviar el estado completo a quien entra tarde (lista de mensajes).</summary>
    public static Func<List<string>> StateProvider;
    /// <summary>Inicio de una sincronización completa (el receptor debe limpiar su circuito).</summary>
    public static event Action StateSyncStarted;

    bool hasNetworkObject;

    /// <summary>Conectado y con NetworkObject spawneado.</summary>
    public bool IsNetworked => hasNetworkObject && IsSpawned;

    /// <summary>Id del cliente local (para generar ids únicos).</summary>
    public ulong LocalClientId => NetworkManager != null ? NetworkManager.LocalClientId : 0;

    void Awake()
    {
        Instance = this;
        hasNetworkObject = GetComponentInParent<NetworkObject>(true) != null;
        if (!hasNetworkObject)
            Debug.LogWarning("[GameModeIngeniería] No hay NetworkObject: el circuito funcionará solo en local. " +
                             "Usa Tools > Circuitos > Configurar red del modo Ingeniería.", this);
    }

    private void Start()
    {
        HideGameMode();
    }

    public override void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        base.OnDestroy();
    }

    // ---------------- IGameMode ----------------

    public void HideGameMode()
    {
        if (modelToView != null)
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
        // El circuito NO se reinicia al mostrarse: los cables y componentes se conservan (y se
        // sincronizan por red). Antes se intentaba resetear rigidbodies (copiado del ajedrez), pero
        // la lista estaba vacía porque se llenaba con el modelo ya oculto.
        if (modelToView != null)
            modelToView.SetActive(true);
    }

    // ---------------- RED ----------------

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        NetworkStateChanged?.Invoke(true);

        // Quien entra después pide el circuito actual.
        if (!IsOwner)
            RequestStateRpc();
    }

    public override void OnNetworkDespawn()
    {
        NetworkStateChanged?.Invoke(false);
        base.OnNetworkDespawn();
    }

    /// <summary>Envía un mensaje del simulador a los demás jugadores.</summary>
    public void SendCircuitMessage(string message, bool reliable = true)
    {
        if (!IsNetworked || string.IsNullOrEmpty(message))
            return;

        if (reliable) CircuitMessageRpc(message);
        else CircuitPoseRpc(message);
    }

    [Rpc(SendTo.NotMe)]
    void CircuitMessageRpc(string message)
    {
        MessageReceived?.Invoke(message);
    }

    [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable)]
    void CircuitPoseRpc(string message)
    {
        MessageReceived?.Invoke(message);
    }

    [Rpc(SendTo.Owner)]
    void RequestStateRpc(RpcParams rpcParams = default)
    {
        ulong requester = rpcParams.Receive.SenderClientId;
        List<string> state = StateProvider?.Invoke() ?? new List<string>();

        // Mensajes en bloques pequeños (el transporte limita el tamaño de cada paquete).
        var target = RpcTarget.Single(requester, RpcTargetUse.Persistent);
        StateChunkRpc(string.Empty, true, target);

        var chunk = new System.Text.StringBuilder();
        foreach (var line in state)
        {
            if (chunk.Length > 0 && chunk.Length + line.Length > 3000)
            {
                StateChunkRpc(chunk.ToString(), false, target);
                chunk.Clear();
            }
            if (chunk.Length > 0) chunk.Append('\n');
            chunk.Append(line);
        }
        if (chunk.Length > 0)
            StateChunkRpc(chunk.ToString(), false, target);

        target.Dispose();
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void StateChunkRpc(string chunk, bool begin, RpcParams rpcParams = default)
    {
        if (begin)
        {
            StateSyncStarted?.Invoke();
            return;
        }

        foreach (var line in chunk.Split('\n'))
            if (line.Length > 0)
                MessageReceived?.Invoke(line);
    }
}

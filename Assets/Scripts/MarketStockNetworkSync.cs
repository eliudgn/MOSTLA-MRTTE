using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Sincroniza la bolsa de Negocios: SOLO el anfitrión simula los precios (antes cada visor tenía su
/// propio Random y los 4 jugadores veían precios distintos) y los envía a los demás en cada tick.
/// Quien entra tarde pide el historial completo para que sus gráficas coincidan.
///
/// El portafolio (dinero y acciones) sigue siendo PERSONAL de cada jugador, como en una bolsa real:
/// todos compran y venden a los mismos precios.
///
/// Va en el objeto que tiene <see cref="MarketStock"/> (ya tiene NetworkObject). Lo añade el menú
/// "Tools/Multijugador/Configurar modos para multijugador".
/// </summary>
[DisallowMultipleComponent]
public class MarketStockNetworkSync : NetworkBehaviour
{
    [SerializeField] MarketStock m_Market;

    System.Func<bool> m_Gate;
    System.Action<float[]> m_OnTick;

    void Awake()
    {
        if (m_Market == null)
            m_Market = GetComponent<MarketStock>();
        m_Gate = IsSimulationAuthority;
        m_OnTick = OnLocalTick;
    }

    bool IsSimulationAuthority()
    {
        return !IsSpawned || IsServer;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (m_Market == null) return;

        m_Market.SimulationGate = m_Gate;

        if (IsServer)
            m_Market.PricesTicked += m_OnTick;
        else
            RequestSnapshotRpc();
    }

    public override void OnNetworkDespawn()
    {
        if (m_Market != null)
        {
            m_Market.PricesTicked -= m_OnTick;
            if (m_Market.SimulationGate == m_Gate)
                m_Market.SimulationGate = null; // sin sala, cada visor vuelve a simular en local
        }
        base.OnNetworkDespawn();
    }

    void OnLocalTick(float[] prices)
    {
        if (IsSpawned && IsServer)
            PricesRpc(prices);
    }

    [Rpc(SendTo.NotServer)]
    void PricesRpc(float[] prices)
    {
        if (m_Market != null)
            m_Market.ApplyRemotePrices(prices);
    }

    [Rpc(SendTo.Server)]
    void RequestSnapshotRpc(RpcParams rpcParams = default)
    {
        if (m_Market == null) return;
        var sender = rpcParams.Receive.SenderClientId;
        SnapshotRpc(m_Market.BuildSnapshot(), RpcTarget.Single(sender, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void SnapshotRpc(float[] data, RpcParams rpcParams = default)
    {
        if (m_Market != null)
            m_Market.ApplySnapshot(data);
    }
}

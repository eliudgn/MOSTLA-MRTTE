using UnityEngine;

/// <summary>
/// Prefijo para los ids de cables/items. Con red, cada cliente usa su ClientId para que dos
/// personas nunca generen el mismo id. Sin red: "L".
/// </summary>
public static class CircuitNetworkIds
{
    public static string Prefix = "L";
}

/// <summary>
/// Destino de las acciones que deben replicarse por red. Lo implementa GameModeIngeniería
/// (NetworkBehaviour). Si no hay red (o no está spawneado) "Target" es null y todo es local.
/// </summary>
public interface ICircuitSyncTarget
{
    void SendWireCreated(string id, string startPath, string endPath, float arc, bool flat);
    void SendItemCreated(string id, string type, string color, string startPath, string endPath, float height);
    void SendDelete(string id);
    void SendWireShape(string id, float arc, bool flat);
    void SendItemHeight(string id, float height);
    void SendLedColor(string id, string color);
    void SendComponentPose(string path, Vector3 localPosition, Quaternion localRotation);
    void SendClear();
}

/// <summary>
/// Punto único por el que CircuitActions avisa a la red. Mientras se aplica un cambio que llegó
/// de la red, "applyingRemote" evita reenviarlo (bucles).
/// </summary>
public static class CircuitSync
{
    public static ICircuitSyncTarget Target;
    static int applyingRemote;

    public static bool ShouldSend => Target != null && applyingRemote == 0;

    public static void BeginRemote() => applyingRemote++;
    public static void EndRemote() => applyingRemote = Mathf.Max(0, applyingRemote - 1);

    public static string PathOf(GameObject obj) => obj != null ? CircuitSpace.GetPath(obj.transform) : null;
}

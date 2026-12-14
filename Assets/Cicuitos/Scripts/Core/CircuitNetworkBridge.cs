using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Conecta el simulador con la red a través de GameModeIngeniería (NetworkBehaviour).
///
/// Convierte cada acción (crear/borrar cable o item, cambiar altura, color, plano, mover
/// batería/breadboard, limpiar) en un mensaje de texto corto y aplica los que llegan de otros
/// jugadores con CircuitActions.ApplyRemote*. También arma el estado completo para quien entra tarde.
///
/// Los metales se identifican por su ruta dentro de "Components" (CircuitSpace.GetPath), que es
/// igual en todos los clientes; los cables e items por su id único (prefijo del cliente + contador).
/// </summary>
public class CircuitNetworkBridge : ICircuitSyncTarget
{
    const char Sep = '\u001f';
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static CircuitNetworkBridge instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        instance ??= new CircuitNetworkBridge();

        // Evitar suscripciones dobles (Enter Play Mode sin Domain Reload)
        GameModeIngeniería.NetworkStateChanged -= OnNetworkStateChanged;
        GameModeIngeniería.MessageReceived -= OnMessage;
        GameModeIngeniería.StateSyncStarted -= OnStateSyncStarted;

        GameModeIngeniería.NetworkStateChanged += OnNetworkStateChanged;
        GameModeIngeniería.MessageReceived += OnMessage;
        GameModeIngeniería.StateSyncStarted += OnStateSyncStarted;
        GameModeIngeniería.StateProvider = BuildState;

        // Si la red ya estaba conectada antes de cargar esto
        if (GameModeIngeniería.Instance != null && GameModeIngeniería.Instance.IsNetworked)
            OnNetworkStateChanged(true);
    }

    static void OnNetworkStateChanged(bool connected)
    {
        if (connected && GameModeIngeniería.Instance != null)
        {
            CircuitSync.Target = instance;
            CircuitNetworkIds.Prefix = "c" + GameModeIngeniería.Instance.LocalClientId + "_";
        }
        else
        {
            CircuitSync.Target = null;
            CircuitNetworkIds.Prefix = "L";
        }
    }

    static void OnStateSyncStarted()
    {
        // Llega el circuito del anfitrión: borrar el local SIN reenviarlo.
        CircuitActions.ApplyRemoteClear();
    }

    // ---------------- ENVIAR ----------------

    static void Send(bool reliable, params string[] fields)
    {
        var mode = GameModeIngeniería.Instance;
        if (mode == null || !mode.IsNetworked) return;
        mode.SendCircuitMessage(string.Join(Sep.ToString(), fields), reliable);
    }

    static string F(float v) => v.ToString("R", Inv);
    static string B(bool v) => v ? "1" : "0";

    public void SendWireCreated(string id, string startPath, string endPath, float arc, bool flat) =>
        Send(true, WireMessage(id, startPath, endPath, arc, flat));

    public void SendItemCreated(string id, string type, string color, string startPath, string endPath, float height) =>
        Send(true, ItemMessage(id, type, color, startPath, endPath, height));

    public void SendDelete(string id) => Send(true, "D", id);
    public void SendWireShape(string id, float arc, bool flat) => Send(true, "S", id, F(arc), B(flat));
    public void SendItemHeight(string id, float height) => Send(true, "H", id, F(height));
    public void SendLedColor(string id, string color) => Send(true, "C", id, color);
    public void SendClear() => Send(true, "X");

    public void SendComponentPose(string path, Vector3 p, Quaternion r) =>
        Send(false, PoseMessage(path, p, r));

    static string[] WireMessage(string id, string startPath, string endPath, float arc, bool flat) =>
        new[] { "W", id, startPath, endPath, F(arc), B(flat) };

    static string[] ItemMessage(string id, string type, string color, string startPath, string endPath, float height) =>
        new[] { "I", id, type, color ?? "", startPath, endPath, F(height) };

    static string[] PoseMessage(string path, Vector3 p, Quaternion r) =>
        new[] { "P", path, F(p.x), F(p.y), F(p.z), F(r.x), F(r.y), F(r.z), F(r.w) };

    // ---------------- ESTADO COMPLETO (para quien entra tarde) ----------------

    static List<string> BuildState()
    {
        var lines = new List<string>();
        string sep = Sep.ToString();
        var root = CircuitSpace.Root;

        // 1) Posición de batería / breadboard
        if (root != null)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (!child.CompareTag("Battery") && !child.CompareTag("Breadboard")) continue;
                string path = CircuitSpace.GetPath(child);
                if (path != null)
                    lines.Add(string.Join(sep, PoseMessage(path, child.localPosition, child.localRotation)));
            }
        }

        // 2) Cables sueltos (las patas de los items van con su item)
        foreach (var wire in Wire._registry)
        {
            if (wire.parentItem != null || wire.startObject == null || wire.endObject == null) continue;
            string a = CircuitSync.PathOf(wire.startObject), b = CircuitSync.PathOf(wire.endObject);
            if (a == null || b == null) continue;
            lines.Add(string.Join(sep, WireMessage(wire.id, a, b, wire.middlePointHeight, wire.flat)));
        }

        // 3) LEDs y resistencias
        foreach (var item in Item._registry)
        {
            if (item.startObject == null || item.endObject == null) continue;
            string a = CircuitSync.PathOf(item.startObject), b = CircuitSync.PathOf(item.endObject);
            if (a == null || b == null) continue;
            lines.Add(string.Join(sep, ItemMessage(item.id, item.type, item.color, a, b, item.heightAboveBoard)));
        }

        // Cables conectados a pines de items deben ir después de los items: reordenar.
        lines.Sort((x, y) => Order(x).CompareTo(Order(y)));
        return lines;
    }

    static int Order(string line)
    {
        if (line.StartsWith("P")) return 0;
        if (line.StartsWith("I")) return 1;
        return 2;
    }

    // ---------------- RECIBIR ----------------

    static void OnMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        var f = message.Split(Sep);

        try
        {
            switch (f[0])
            {
                case "W": CircuitActions.ApplyRemoteWire(f[1], f[2], f[3], P(f[4]), f[5] == "1"); break;
                case "I": CircuitActions.ApplyRemoteItem(f[1], f[2], f[3], f[4], f[5], P(f[6])); break;
                case "D": CircuitActions.ApplyRemoteDelete(f[1]); break;
                case "S": CircuitActions.ApplyRemoteWireShape(f[1], P(f[2]), f[3] == "1"); break;
                case "H": CircuitActions.ApplyRemoteItemHeight(f[1], P(f[2])); break;
                case "C": CircuitActions.ApplyRemoteLedColor(f[1], f[2]); break;
                case "X": CircuitActions.ApplyRemoteClear(); break;
                case "P":
                    CircuitActions.ApplyRemoteComponentPose(f[1],
                        new Vector3(P(f[2]), P(f[3]), P(f[4])),
                        new Quaternion(P(f[5]), P(f[6]), P(f[7]), P(f[8])));
                    break;
            }
        }
        catch (System.Exception e)
        {
            CircuitLog.Warning($"[CircuitNetworkBridge] Mensaje inválido '{f[0]}': {e.Message}");
        }
    }

    static float P(string s) => float.Parse(s, NumberStyles.Float, Inv);
}

using System.Diagnostics;

/// <summary>
/// Logs del simulador. Los mensajes de depuración (cada segundo / cada hover) solo se compilan si
/// existe el símbolo CIRCUIT_DEBUG (Project Settings > Player > Scripting Define Symbols).
/// En el Quest no se compilan: Debug.Log en Android es caro (logcat) y llenaba el log.
/// Las advertencias reales sí se muestran siempre.
/// </summary>
public static class CircuitLog
{
    [Conditional("CIRCUIT_DEBUG")]
    public static void Info(string message)
    {
        UnityEngine.Debug.Log(message);
    }

    public static void Warning(string message)
    {
        UnityEngine.Debug.LogWarning(message);
    }
}

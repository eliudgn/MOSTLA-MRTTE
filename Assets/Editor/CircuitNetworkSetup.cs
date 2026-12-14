using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menú: Tools > Circuitos > Configurar red del modo Ingeniería
///
/// GameModeIngeniería ahora es un NetworkBehaviour y necesita un NetworkObject en su objeto o en
/// un padre. Esta herramienta lo agrega (solo si falta) al objeto "Game Mode Ingeniería" de la
/// escena abierta, como objeto de red colocado en escena (no hace falta registrarlo como prefab).
/// Después hay que GUARDAR la escena.
/// </summary>
public static class CircuitNetworkSetup
{
    [MenuItem("Tools/Circuitos/Configurar red del modo Ingeniería")]
    static void Setup()
    {
        var modes = Object.FindObjectsByType<GameModeIngeniería>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (modes.Length == 0)
        {
            EditorUtility.DisplayDialog("Circuitos", "No se encontró ningún 'GameModeIngeniería' en la escena abierta.", "OK");
            return;
        }

        var report = new System.Text.StringBuilder();
        foreach (var mode in modes)
        {
            var existing = mode.GetComponentInParent<NetworkObject>(true);
            if (existing != null)
            {
                report.AppendLine($"'{mode.name}': ya usa el NetworkObject de '{existing.name}'. Nada que hacer.");
                continue;
            }

            if (PrefabUtility.IsPartOfPrefabAsset(mode.gameObject))
            {
                report.AppendLine($"'{mode.name}' es un prefab asset: ábrelo en la escena.");
                continue;
            }

            var networkObject = Undo.AddComponent<NetworkObject>(mode.gameObject);
            EditorUtility.SetDirty(networkObject);
            EditorSceneManager.MarkSceneDirty(mode.gameObject.scene);
            report.AppendLine($"'{mode.name}': NetworkObject agregado. Guarda la escena (Ctrl+S).");
        }

        Debug.Log("[Circuitos] " + report);
        EditorUtility.DisplayDialog("Circuitos - Red", report.ToString(), "OK");
    }

    [MenuItem("Tools/Circuitos/Activar logs de depuración del circuito")]
    static void ToggleDebugLogs()
    {
        var target = UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
        string defines = PlayerSettings.GetScriptingDefineSymbols(target);
        bool enabled = defines.Contains("CIRCUIT_DEBUG");

        defines = enabled
            ? string.Join(";", System.Array.FindAll(defines.Split(';'), d => d != "CIRCUIT_DEBUG"))
            : (string.IsNullOrEmpty(defines) ? "CIRCUIT_DEBUG" : defines + ";CIRCUIT_DEBUG");

        PlayerSettings.SetScriptingDefineSymbols(target, defines);
        EditorUtility.DisplayDialog("Circuitos", enabled
            ? "Logs de depuración DESACTIVADOS para " + target.TargetName
            : "Logs de depuración ACTIVADOS para " + target.TargetName + " (no los dejes activos en el build del Quest).", "OK");
    }
}

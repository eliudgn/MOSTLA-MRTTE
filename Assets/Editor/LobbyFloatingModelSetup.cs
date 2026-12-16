using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// Tools > Estética > Agregar RAM flotante en la mesa
///
/// Crea, como hijo de la mesa (TableTop), el objeto "RAM Flotante (Lobby)" con
/// <see cref="LobbyFloatingModel"/> y una instancia de Assets/RAM.fbx. Si ya existe, solo actualiza
/// sus referencias. Se puede deshacer con Ctrl+Z.
/// </summary>
public static class LobbyFloatingModelSetup
{
    const string k_HolderName = "RAM Flotante (Lobby)";
    const string k_ModelPath = "Assets/RAM.fbx";

    [MenuItem("Tools/Estética/Agregar RAM flotante en la mesa")]
    static void Add()
    {
        var table = Object.FindFirstObjectByType<TableTop>(FindObjectsInactive.Include);
        if (table == null)
        {
            EditorUtility.DisplayDialog("RAM flotante",
                "No se encontró la mesa (componente TableTop). Abre la escena principal.", "OK");
            return;
        }

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(k_ModelPath);
        if (modelAsset == null)
        {
            EditorUtility.DisplayDialog("RAM flotante",
                $"No se encontró {k_ModelPath}. Si moviste el modelo, arrástralo como hijo de '{k_HolderName}'.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Agregar RAM flotante");
        var group = Undo.GetCurrentGroup();

        var holderTransform = table.transform.Find(k_HolderName);
        GameObject holder;
        if (holderTransform == null)
        {
            holder = new GameObject(k_HolderName);
            Undo.RegisterCreatedObjectUndo(holder, "Crear RAM flotante");
            Undo.SetTransformParent(holder.transform, table.transform, "Crear RAM flotante");
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;
        }
        else
        {
            holder = holderTransform.gameObject;
        }

        Transform model = holder.transform.childCount > 0 ? holder.transform.GetChild(0) : null;
        if (model == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, holder.scene);
            Undo.RegisterCreatedObjectUndo(instance, "Crear RAM flotante");
            Undo.SetTransformParent(instance.transform, holder.transform, "Crear RAM flotante");
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            model = instance.transform;
        }

        var floating = holder.GetComponent<LobbyFloatingModel>();
        if (floating == null)
            floating = Undo.AddComponent<LobbyFloatingModel>(holder);

        var so = new SerializedObject(floating);
        so.FindProperty("m_Model").objectReferenceValue = model;
        so.FindProperty("m_TableSurface").objectReferenceValue = FindTableSurface(table.transform);
        so.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(holder.scene);
        UnityEditor.Selection.activeGameObject = holder;

        EditorUtility.DisplayDialog("RAM flotante",
            $"Listo: '{k_HolderName}' está dentro de '{table.name}'.\n" +
            "Ajusta tamaño, altura y velocidad en el componente LobbyFloatingModel.\nGuarda la escena (Ctrl+S).",
            "OK");
    }

    /// <summary>La superficie es el renderer llamado "Table" o, si no existe, el más ancho de la mesa.</summary>
    static Renderer FindTableSurface(Transform table)
    {
        Renderer best = null;
        var bestArea = 0f;
        foreach (var r in table.GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponentInParent<LobbyFloatingModel>(true) != null) continue;
            if (r.name == "Table") return r;
            var area = r.bounds.size.x * r.bounds.size.z;
            if (area > bestArea)
            {
                bestArea = area;
                best = r;
            }
        }
        return best;
    }
}

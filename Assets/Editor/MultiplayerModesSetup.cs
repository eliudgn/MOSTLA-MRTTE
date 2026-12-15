using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Templates.MRTTabletopAssets;
using XRMultiplayer;

/// <summary>
/// Tools > Multijugador > Configurar modos para multijugador
///
/// Deja los objetos de los modos (Prueba, Medicina, Arte y Diseño, Humanidades, Negocios) con la MISMA
/// configuración de red que usan los objetos agarrables de la plantilla (Toy_Domino_Networked):
///   - ClientNetworkTransform (autoridad del dueño) en lugar de NetworkTransform de servidor: con el
///     de servidor, lo que movía un cliente lo sobrescribía el anfitrión.
///   - NetworkPhysicsInteractable: pide la propiedad al agarrar y bloquea a los demás mientras alguien
///     la sostiene (dos jugadores no pueden pelear por la misma pieza).
///   - NetworkObject.AutoObjectParentSync = false + NoReparentOnGrab: XR Interaction Toolkit saca la
///     pieza de su padre al agarrarla; con la sincronización de padres activa Netcode la desprendía del
///     modelo en todos los visores (o daba errores de "parenting").
///   - Piezas sincronizadas en espacio MUNDO (como la plantilla, compatible con las zonas de reinicio);
///     solo en espacio local si su modelo padre también se puede agarrar.
///   - Colliders de los "3DModel" que envuelven piezas agarrables: cada collider pertenece al
///     interactuable más cercano (si no, al agarrar un hueso se agarraba el esqueleto entero o al revés).
///   - Dado → TriviaNetworkSync, Bolsa → MarketStockNetworkSync, Canvas sin billboard → SnapBillboard.
///
/// Es idempotente (se puede ejecutar varias veces) y todo se puede deshacer con Ctrl+Z.
/// Solo toca modos cuyo contenido tiene NetworkObjects; Ingeniería (circuitos) no se modifica.
/// </summary>
public static class MultiplayerModesSetup
{
    [MenuItem("Tools/Multijugador/Configurar modos para multijugador")]
    static void Configure()
    {
        var log = new StringBuilder();
        int modes = 0;

        Undo.SetCurrentGroupName("Configurar modos para multijugador");
        int undoGroup = Undo.GetCurrentGroup();

        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            var scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!(behaviour is IGameMode)) continue;

                    var so = new SerializedObject(behaviour);
                    var prop = so.FindProperty("modelToView");
                    if (prop == null || prop.propertyType != SerializedPropertyType.ObjectReference) continue;

                    var content = prop.objectReferenceValue as GameObject;
                    if (content == null) continue;

                    // Se revisa TODO el modo: en Prueba/Medicina/Arte el "3DModel" (con su NetworkObject y
                    // su agarre) es el PADRE de modelToView, no un hijo.
                    var modeRoot = behaviour.gameObject;
                    if (!HasNetworkContent(modeRoot, content))
                    {
                        log.AppendLine($"• {modeRoot.name}: sin objetos agarrables de red, no se modifica.");
                        continue;
                    }

                    modes++;
                    log.AppendLine($"• {modeRoot.name} ({content.name}):");
                    ConfigureContent(modeRoot, log);
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        var summary = modes == 0
            ? "No se encontró ningún modo con objetos de red. ¿Está abierta la escena principal?"
            : log.ToString();
        Debug.Log("[Multijugador] Configuración de modos:\n" + summary);
        EditorUtility.DisplayDialog("Multijugador",
            modes == 0 ? summary : $"Se configuraron {modes} modos. Detalle en la Consola.\nGuarda la escena (Ctrl+S).",
            "OK");
    }

    static bool HasNetworkContent(GameObject modeRoot, GameObject content)
    {
        // Mismo criterio que ModeContentVisibility en ejecución...
        if (content.GetComponentInChildren<NetworkObject>(true) != null)
            return true;
        // ...o algún objeto agarrable de red en el modo (el "3DModel" del RAM).
        foreach (var grab in modeRoot.GetComponentsInChildren<XRGrabInteractable>(true))
        {
            if (grab.GetComponent<NetworkObject>() != null)
                return true;
        }
        return false;
    }

    static void ConfigureContent(GameObject content, StringBuilder log)
    {
        int pieces = 0, kinematicFix = 0, parentFix = 0, colliderFix = 0, disabledGrabs = 0, billboards = 0;

        // 1) Piezas agarrables con NetworkObject.
        foreach (var grab in content.GetComponentsInChildren<XRGrabInteractable>(true))
        {
            var no = grab.GetComponent<NetworkObject>();
            if (no == null) continue;

            if (grab.GetComponent<NetworkPhysicsInteractable>() == null)
            {
                ConvertToNetworkPiece(grab.gameObject);
                pieces++;
            }

            // Objetos kinematic por diseño (modelos 3D, huesos): NetworkPhysicsInteractable los vuelve
            // dinámicos al soltarlos si throwOnDetach está activo; sin gravedad se iban flotando.
            var body = grab.GetComponent<Rigidbody>();
            if (body != null && body.isKinematic &&
                (grab.throwOnDetach || grab.movementType == XRBaseInteractable.MovementType.VelocityTracking))
            {
                Undo.RecordObject(grab, "Objeto kinematic sin lanzamiento");
                grab.throwOnDetach = false;
                if (grab.movementType == XRBaseInteractable.MovementType.VelocityTracking)
                    grab.movementType = XRBaseInteractable.MovementType.Kinematic;
                kinematicFix++;
            }

            // Padres: válido también para los "3DModel" ya configurados por la plantilla.
            if (grab.transform.parent != null)
            {
                var noSo = new SerializedObject(no);
                var autoParent = noSo.FindProperty("AutoObjectParentSync");
                var dontDestroy = noSo.FindProperty("DontDestroyWithOwner");
                var changed = false;
                if (autoParent != null && autoParent.boolValue) { autoParent.boolValue = false; changed = true; }
                if (dontDestroy != null && !dontDestroy.boolValue) { dontDestroy.boolValue = true; changed = true; }
                if (changed) { noSo.ApplyModifiedProperties(); parentFix++; }

                if (grab.GetComponent<NoReparentOnGrab>() == null)
                {
                    Undo.AddComponent<NoReparentOnGrab>(grab.gameObject);
                    parentFix++;
                }
            }
        }

        // 2) Propiedad de colliders entre interactuables anidados.
        foreach (var interactable in content.GetComponentsInChildren<XRBaseInteractable>(true))
        {
            var iso = new SerializedObject(interactable);
            var cols = iso.FindProperty("m_Colliders");
            if (cols == null || !cols.isArray || cols.arraySize > 0) continue; // ya tiene lista explícita

            var all = interactable.GetComponentsInChildren<Collider>(true);
            var owned = new List<Collider>();
            var hasForeign = false;
            foreach (var col in all)
            {
                if (col.isTrigger) continue;
                if (NearestInteractable(col.transform) == interactable) owned.Add(col);
                else hasForeign = true;
            }

            if (!hasForeign) continue; // sin hijos interactuables: el comportamiento por defecto es correcto

            if (owned.Count > 0)
            {
                Undo.RecordObject(interactable, "Colliders propios");
                cols.arraySize = owned.Count;
                for (int i = 0; i < owned.Count; i++)
                    cols.GetArrayElementAtIndex(i).objectReferenceValue = owned[i];
                iso.ApplyModifiedProperties();
                colliderFix++;
            }
            else if (interactable.enabled)
            {
                // Con la lista vacía XRI reclamaría en Awake los colliders de TODAS las piezas hijas.
                // No tiene colliders propios, así que no se puede agarrar sin robar los de las piezas.
                Undo.RecordObject(interactable, "Desactivar agarre del contenedor");
                interactable.enabled = false;
                disabledGrabs++;
                log.AppendLine($"    - '{interactable.name}': agarre del contenedor desactivado (no tiene collider propio; se agarran las piezas).");
            }
        }

        // 3) Espacio de sincronización de las piezas. Por defecto MUNDO, como la plantilla: así
        //    ObjectReset (zonas de reinicio de la mesa) las teletransporta al punto correcto. Solo si
        //    la pieza está dentro de un modelo de red que SÍ se puede agarrar y mover se usa espacio
        //    local, para que mover el modelo no provoque doble movimiento.
        foreach (var cnt in content.GetComponentsInChildren<ClientNetworkTransform>(true))
        {
            if (cnt.GetComponent<NetworkPhysicsInteractable>() == null) continue;
            var parentNo = cnt.transform.parent != null
                ? cnt.transform.parent.GetComponentInParent<NetworkObject>(true)
                : null;
            var parentGrab = parentNo != null ? parentNo.GetComponent<XRGrabInteractable>() : null;
            var local = parentGrab != null && parentGrab.enabled;

            var cso = new SerializedObject(cnt);
            var p = cso.FindProperty("InLocalSpace");
            if (p != null && p.boolValue != local)
            {
                p.boolValue = local;
                cso.ApplyModifiedProperties();
            }
        }

        // 4) Dado de la trivia.
        foreach (var dice in content.GetComponentsInChildren<DiceController>(true))
        {
            if (dice.GetComponent<NetworkObject>() == null) continue;
            var sync = dice.GetComponent<TriviaNetworkSync>();
            if (sync == null) sync = Undo.AddComponent<TriviaNetworkSync>(dice.gameObject);
            var sso = new SerializedObject(sync);
            sso.FindProperty("m_Dice").objectReferenceValue = dice;
            sso.FindProperty("m_Trivia").objectReferenceValue = content.GetComponentInChildren<TriviaManager>(true);
            sso.FindProperty("m_UI").objectReferenceValue = content.GetComponentInChildren<TriviaUI>(true);
            sso.ApplyModifiedProperties();
            log.AppendLine("    - Trivia sincronizada (TriviaNetworkSync en el dado).");
        }

        // 5) Bolsa de valores.
        foreach (var market in content.GetComponentsInChildren<MarketStock>(true))
        {
            if (market.GetComponent<NetworkObject>() == null)
            {
                Undo.AddComponent<NetworkObject>(market.gameObject);
                log.AppendLine("    - NetworkObject añadido a MarketStock.");
            }
            var sync = market.GetComponent<MarketStockNetworkSync>();
            if (sync == null) sync = Undo.AddComponent<MarketStockNetworkSync>(market.gameObject);
            var mso = new SerializedObject(sync);
            mso.FindProperty("m_Market").objectReferenceValue = market;
            mso.ApplyModifiedProperties();
            log.AppendLine("    - Precios sincronizados (MarketStockNetworkSync).");
        }

        // 6) Canvas world-space sin billboard: los jugadores del otro lado de la mesa lo veían al revés.
        foreach (var canvas in content.GetComponentsInChildren<Canvas>(true))
        {
            if (canvas.transform.parent != null &&
                canvas.transform.parent.GetComponentInParent<Canvas>(true) != null) continue; // canvas anidado
            if (canvas.renderMode != RenderMode.WorldSpace) continue;
            if (canvas.GetComponentInParent<SnapBillboard>(true) != null) continue;
            if (canvas.GetComponentInParent<LookAtCamera>(true) != null) continue;

            Undo.AddComponent<SnapBillboard>(canvas.gameObject);
            billboards++;
        }

        log.AppendLine($"    piezas de red convertidas: {pieces}, kinematic sin lanzamiento: {kinematicFix}, ajustes de padre: {parentFix}, " +
                       $"listas de colliders: {colliderFix}, contenedores sin agarre: {disabledGrabs}, billboards: {billboards}");
    }

    static XRBaseInteractable NearestInteractable(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            var i = t.GetComponent<XRBaseInteractable>();
            if (i != null) return i;
        }
        return null;
    }

    /// <summary>Replica la configuración de Toy_Domino_Networked de la plantilla.</summary>
    static void ConvertToNetworkPiece(GameObject go)
    {
        if (go.GetComponent<Rigidbody>() == null)
        {
            var rb = Undo.AddComponent<Rigidbody>(go);
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        // NetworkTransform de servidor → ClientNetworkTransform (conservando ejes/umbrales).
        var cnt = go.GetComponent<ClientNetworkTransform>();
        if (cnt == null)
        {
            List<KeyValuePair<string, object>> oldSettings = null;
            foreach (var nt in go.GetComponents<NetworkTransform>())
            {
                if (nt is ClientNetworkTransform) continue;
                oldSettings = CaptureSimpleProperties(new SerializedObject(nt));
                Undo.DestroyObjectImmediate(nt);
                break;
            }

            cnt = Undo.AddComponent<ClientNetworkTransform>(go);
            if (oldSettings != null)
                ApplySimpleProperties(oldSettings, cnt);
        }

        var cso = new SerializedObject(cnt);
        SetBool(cso, "Interpolate", true);
        SetBool(cso, "UseUnreliableDeltas", true);
        SetBool(cso, "isServerAuthoritative", false);
        var mode = cso.FindProperty("AuthorityMode");
        if (mode != null) mode.enumValueIndex = (int)NetworkTransform.AuthorityModes.Owner;
        cso.ApplyModifiedProperties();

        var npi = go.GetComponent<NetworkPhysicsInteractable>();
        if (npi == null) npi = Undo.AddComponent<NetworkPhysicsInteractable>(go);
        var nso = new SerializedObject(npi);
        SetBool(nso, "m_ResetObjectOnDisconnect", true);
        SetBool(nso, "m_RelinquishOwnershipAfterTime", false);
        SetBool(nso, "m_SyncSelect", true);
        SetBool(nso, "m_AllowCollisionOwnershipExchange", false);
        // spawnLocked congelaría la torre de Jenga hasta tocar cada bloque.
        SetBool(nso, "spawnLocked", false);
        nso.ApplyModifiedProperties();
    }

    /// <summary>Guarda los valores simples (bool/int/float/enum) para copiarlos tras borrar el componente.</summary>
    static List<KeyValuePair<string, object>> CaptureSimpleProperties(SerializedObject source)
    {
        var values = new List<KeyValuePair<string, object>>();
        var it = source.GetIterator();
        var enterChildren = true;
        while (it.NextVisible(enterChildren))
        {
            enterChildren = false;
            switch (it.propertyType)
            {
                case SerializedPropertyType.Boolean: values.Add(new KeyValuePair<string, object>(it.propertyPath, it.boolValue)); break;
                case SerializedPropertyType.Float: values.Add(new KeyValuePair<string, object>(it.propertyPath, it.floatValue)); break;
                case SerializedPropertyType.Integer: values.Add(new KeyValuePair<string, object>(it.propertyPath, it.intValue)); break;
                case SerializedPropertyType.Enum: values.Add(new KeyValuePair<string, object>(it.propertyPath, it.enumValueIndex)); break;
            }
        }
        return values;
    }

    static void ApplySimpleProperties(List<KeyValuePair<string, object>> values, Object target)
    {
        var dst = new SerializedObject(target);
        foreach (var kv in values)
        {
            var p = dst.FindProperty(kv.Key);
            if (p == null) continue;
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: if (kv.Value is bool b) p.boolValue = b; break;
                case SerializedPropertyType.Float: if (kv.Value is float f) p.floatValue = f; break;
                case SerializedPropertyType.Integer: if (kv.Value is int n) p.intValue = n; break;
                case SerializedPropertyType.Enum: if (kv.Value is int e) p.enumValueIndex = e; break;
            }
        }
        dst.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetBool(SerializedObject so, string name, bool value)
    {
        var p = so.FindProperty(name);
        if (p != null && p.propertyType == SerializedPropertyType.Boolean)
            p.boolValue = value;
    }
}

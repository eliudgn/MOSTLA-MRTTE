using System;
using System.Collections.Generic;
using UnityEngine;

public enum CircuitTool { Wire = 0, LED = 1, Resistor = 2 }

/// <summary>
/// Lógica ÚNICA de las acciones del circuito. La usan:
///  - XR (controles y manos): XRMetalInteractable, XRWireInteractable, XRInteractableHandler, CircuitXRMode
///  - el panel flotante (CircuitPanel)
///  - el ratón/teclado (MouseInteraction)
///  - la red (GameModeIngeniería aplica aquí lo que llega de otros jugadores)
/// Antes cada entrada tenía su propia copia y cada una dejaba cosas distintas sin limpiar
/// (p. ej. borrar un LED dejaba sus dos patas registradas en la breadboard).
/// </summary>
public static class CircuitActions
{
    // ---------------- ESTADO DE HERRAMIENTAS ----------------

    public static CircuitTool CurrentTool
    {
        get => (CircuitTool)Mathf.Clamp(GameManagerCircuitos.tabItem, 0, 2);
        private set => GameManagerCircuitos.tabItem = (int)value;
    }

    public static string CurrentLedColor { get; private set; } = "red";

    /// <summary>Se dispara cuando cambia algo que el panel debe mostrar.</summary>
    public static event Action StateChanged;

    public static void NotifyStateChanged() => StateChanged?.Invoke();

    // Pasos para ajustar alturas (unidades de circuito)
    public const float HeightStep = 0.25f;

    /// <summary>Limpia TODO el estado estático. Se llama al cargar el juego (también sin
    /// "Domain Reload" en el editor) y al destruir el circuito.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetStatics()
    {
        Wire._registry.Clear();
        Wire.justCreated = null;
        Wire.ResetIdCounter();
        Item._registry.Clear();
        Item.justCreated = null;
        Item.moveItemUpDown = false;
        Selection.ClearWithoutRestoring();
        WireManager.connectedWires.Clear();
        WireManager.electricityPathView = false;
        NodeManager.ClearAllNodes();
        MouseInteraction.changeMiddlePoint = false;
        GameManagerCircuitos.tabItem = 0;
        CurrentLedColor = "red";
        CircuitSync.Target = null;
        CircuitNetworkIds.Prefix = "L";
        StateChanged = null;
    }

    public static void SetTool(CircuitTool tool)
    {
        if (CurrentTool == tool) return;
        CancelCreation(); // cambiar de herramienta a medio crear dejaba objetos huérfanos
        CurrentTool = tool;
        NotifyStateChanged();
    }

    public static void CycleTool()
    {
        SetTool((CircuitTool)(((int)CurrentTool + 1) % 3));
    }

    /// <summary>Color para los LEDs nuevos; también se aplica a los LEDs seleccionados.</summary>
    public static void SetLedColor(string color)
    {
        CurrentLedColor = color;

        foreach (var selection in Selection.currentlySelectedItems.ToArray())
        {
            var item = selection.item;
            if (item == null || item.type != "LED") continue;
            item.SetLedColor(color);
            if (CircuitSync.ShouldSend) CircuitSync.Target.SendLedColor(item.id, color);
            UIManager.DisplayItemProperties(item);
        }

        if (Item.justCreated != null && Item.justCreated.type == "LED")
            Item.justCreated.SetLedColor(color);

        NotifyStateChanged();
    }

    public static void CycleLedColor()
    {
        int index = Array.IndexOf(Item.LedColors, CurrentLedColor);
        SetLedColor(Item.LedColors[(index + 1) % Item.LedColors.Length]);
    }

    // ---------------- CLIC EN UN METAL (inicio/fin de cable o item) ----------------

    /// <summary>Lo que pasa al seleccionar un metal (ray, mano o ratón).</summary>
    public static void OnMetalClicked(GameObject metal)
    {
        if (metal == null) return;

        // LED/resistencia a medio crear: terminarlo (o cancelarlo si es el mismo metal)
        if (Item.justCreated != null)
        {
            if (metal == Item.justCreated.startObject) CancelCreation();
            else FinishItem(Item.justCreated, metal);
            return;
        }

        // Cable a medio crear
        if (Wire.justCreated != null)
        {
            if (metal == Wire.justCreated.startObject) CancelCreation();
            else FinishWire(Wire.justCreated, metal);
            return;
        }

        // El metal ya tiene un cable: seleccionarlo (o su LED/resistencia)
        Wire existing = WireManager.GetWireInMetal(metal);
        if (existing != null)
        {
            SelectWireOrItsItem(existing, toggle: false);
            return;
        }

        if (!Selection.multiSelectionEnabled)
            Selection.UnselectSelection();

        // Empezar según la herramienta
        switch (CurrentTool)
        {
            case CircuitTool.Wire:
                new Wire(metal);
                break;
            case CircuitTool.LED:
                new Item(metal, "LED", CurrentLedColor);
                break;
            case CircuitTool.Resistor:
                new Item(metal, "Resistor");
                break;
        }

        if (metal.transform.parent != null)
            UIManager.DisplayMetalStripProperties(metal.transform.parent.gameObject);
        NotifyStateChanged();
    }

    public static bool IsCreating => Wire.justCreated != null || Item.justCreated != null;

    static void FinishWire(Wire wire, GameObject endMetal)
    {
        wire.endObject = endMetal;
        wire.lineRenderer.SetPosition(wire.verticesAmount - 1, endMetal.transform.position);
        wire.FinishWireCreation();
        Wire.justCreated = null;

        if (CircuitSync.ShouldSend)
            CircuitSync.Target.SendWireCreated(wire.id, CircuitSync.PathOf(wire.startObject), CircuitSync.PathOf(endMetal), wire.middlePointHeight, wire.flat);

        UIManager.DisplayWireProperties(wire);
        AfterTopologyChange();
    }

    static void FinishItem(Item item, GameObject endMetal)
    {
        item.endObject = endMetal;
        item.wire2.endObject = endMetal;
        item.wire1.FinishWireCreation();
        item.wire2.FinishWireCreation();

        if (!Item._registry.Contains(item))
            Item._registry.Add(item);
        item.UpdateItem();
        item.UpdateMeshes();

        Item.justCreated = null;
        Wire.justCreated = null;

        if (CircuitSync.ShouldSend)
            CircuitSync.Target.SendItemCreated(item.id, item.type, item.color, CircuitSync.PathOf(item.startObject), CircuitSync.PathOf(endMetal), item.heightAboveBoard);

        UIManager.DisplayItemProperties(item);
        AfterTopologyChange();
    }

    /// <summary>Cancela el cable o LED/resistencia que se está creando. Devuelve true si había algo.</summary>
    public static bool CancelCreation()
    {
        if (Item.justCreated != null)
        {
            var item = Item.justCreated;
            Item.justCreated = null;
            Wire.justCreated = null;
            DestroyItemObjects(item);
            NotifyStateChanged();
            return true;
        }

        if (Wire.justCreated != null)
        {
            var wire = Wire.justCreated;
            Wire.justCreated = null;
            if (wire.lineObject != null) UnityEngine.Object.Destroy(wire.lineObject);
            NotifyStateChanged();
            return true;
        }

        return false;
    }

    // ---------------- SELECCIÓN ----------------

    /// <summary>Selecciona un cable; si es pata de un LED/resistencia selecciona el item completo.</summary>
    public static void SelectWireOrItsItem(Wire wire, bool toggle)
    {
        if (wire == null) return;

        Item item = WireManager.GetItemAttachedToWire(wire) ?? wire.parentItem;
        bool touchesBattery = IsBatteryTerminal(wire.startObject) || IsBatteryTerminal(wire.endObject);
        if (item != null && !touchesBattery)
        {
            SelectItem(item, toggle);
            return;
        }

        if (toggle && Selection.IsWireSelected(wire))
        {
            Selection.Forget(wire);
            UIManager.SetAllValuesToDefault();
            NotifyStateChanged();
            return;
        }

        if (!Selection.multiSelectionEnabled)
            Selection.UnselectSelection();

        // Quitar resaltado de hover antes de que Selection guarde el material original.
        if (wire.lineRenderer != null) wire.lineRenderer.material = wire.wireColor;
        new Selection(wire);
        UIManager.DisplayWireProperties(wire);
        NotifyStateChanged();
    }

    public static void SelectItem(Item item, bool toggle)
    {
        if (item == null || item.itemObject == null) return;

        if (toggle && Selection.IsItemSelected(item))
        {
            Selection.Forget(item);
            foreach (var w in item.wiresOfItem) Selection.Forget(w);
            UIManager.SetAllValuesToDefault();
            NotifyStateChanged();
            return;
        }

        if (!Selection.multiSelectionEnabled)
            Selection.UnselectSelection();

        new Selection(null, item);
        foreach (Wire itemWire in item.wiresOfItem)
            new Selection(itemWire);

        UIManager.DisplayItemProperties(item);
        NotifyStateChanged();
    }

    public static void ClearSelection()
    {
        Selection.UnselectSelection();
        UIManager.SetAllValuesToDefault();
        NotifyStateChanged();
    }

    public static void SetMultiSelect(bool enabled)
    {
        Selection.multiSelectionEnabled = enabled;
        NotifyStateChanged();
    }

    static bool IsBatteryTerminal(GameObject obj) => obj != null && (obj.name == "mn" || obj.name == "mp");

    // ---------------- BORRAR ----------------

    /// <summary>Botón borrar: cancela lo que se está creando o borra lo seleccionado.</summary>
    public static void DeleteOrCancel()
    {
        if (CancelCreation()) return;
        DeleteSelection();
    }

    public static void DeleteSelection()
    {
        var items = new List<Item>();
        foreach (var s in Selection.currentlySelectedItems) if (s.item != null) items.Add(s.item);
        var wires = new List<Wire>();
        foreach (var s in Selection.currentlySelectedWires) if (s.wire != null) wires.Add(s.wire);

        // Primero restaurar materiales y vaciar la selección, luego borrar.
        Selection.UnselectSelection();

        foreach (var item in items) DeleteItem(item);
        foreach (var wire in wires)
            if (wire.parentItem == null || !items.Contains(wire.parentItem))
                DeleteWire(wire);

        UIManager.SetAllValuesToDefault();
        AfterTopologyChange();
    }

    /// <summary>Borra un cable limpiando registro, listas de los metales y la ruta eléctrica.</summary>
    public static void DeleteWire(Wire wire)
    {
        if (wire == null) return;

        // La pata de un item no se borra sola: se borra el item completo.
        if (wire.parentItem != null && wire.parentItem.itemObject != null)
        {
            DeleteItem(wire.parentItem);
            return;
        }

        Selection.Forget(wire);
        RemoveWireReferences(wire);
        if (wire.lineObject != null) UnityEngine.Object.Destroy(wire.lineObject);

        if (CircuitSync.ShouldSend) CircuitSync.Target.SendDelete(wire.id);
        AfterTopologyChange();
    }

    /// <summary>Borra un LED/resistencia con sus dos patas y todas sus referencias.</summary>
    public static void DeleteItem(Item item)
    {
        if (item == null) return;

        Selection.Forget(item);
        foreach (var w in item.wiresOfItem) Selection.Forget(w);

        Item._registry.Remove(item);
        if (Item.justCreated == item) { Item.justCreated = null; Wire.justCreated = null; }
        DestroyItemObjects(item);

        if (CircuitSync.ShouldSend) CircuitSync.Target.SendDelete(item.id);
        AfterTopologyChange();
    }

    static void RemoveWireReferences(Wire wire)
    {
        wire.DetachFromParents();
        Wire._registry.Remove(wire);
        WireManager.connectedWires.Remove(wire);
        if (Wire.justCreated == wire) Wire.justCreated = null;
    }

    static void DestroyItemObjects(Item item)
    {
        foreach (var w in item.wiresOfItem)
        {
            RemoveWireReferences(w);
            if (w.lineObject != null) UnityEngine.Object.Destroy(w.lineObject);
        }
        if (item.itemObject != null) UnityEngine.Object.Destroy(item.itemObject);
    }

    /// <summary>Borra todos los cables y componentes creados (botón "Limpiar").</summary>
    public static void ClearCircuit()
    {
        CancelCreation();
        Selection.UnselectSelection();

        foreach (var item in Item._registry.ToArray()) DestroyItemObjects(item);
        Item._registry.Clear();
        foreach (var wire in Wire._registry.ToArray())
        {
            RemoveWireReferences(wire);
            if (wire.lineObject != null) UnityEngine.Object.Destroy(wire.lineObject);
        }
        Wire._registry.Clear();
        WireManager.connectedWires.Clear();

        if (CircuitSync.ShouldSend) CircuitSync.Target.SendClear();
        UIManager.SetAllValuesToDefault();
        AfterTopologyChange();
    }

    // ---------------- EDICIÓN DE LO SELECCIONADO ----------------

    /// <summary>Sube/baja el arco de los cables y la altura de los items seleccionados.</summary>
    public static void AdjustSelectedHeight(float delta)
    {
        foreach (var s in Selection.currentlySelectedItems.ToArray())
        {
            if (s.item == null) continue;
            s.item.AdjustHeight(delta);
            s.item.UpdateMeshes();
            if (CircuitSync.ShouldSend) CircuitSync.Target.SendItemHeight(s.item.id, s.item.heightAboveBoard);
        }

        foreach (var s in Selection.currentlySelectedWires.ToArray())
        {
            if (s.wire == null || s.wire.parentItem != null) continue;
            s.wire.AdjustArcHeight(delta);
            s.wire.UpdateMeshOfWire();
            if (CircuitSync.ShouldSend) CircuitSync.Target.SendWireShape(s.wire.id, s.wire.middlePointHeight, s.wire.flat);
        }
    }

    /// <summary>Alterna plano/curvo en los cables seleccionados (antes: tecla F).</summary>
    public static void ToggleFlatSelected()
    {
        foreach (var s in Selection.currentlySelectedWires.ToArray())
        {
            if (s.wire == null || s.wire.parentItem != null) continue;
            s.wire.SetFlat(!s.wire.flat);
            if (CircuitSync.ShouldSend) CircuitSync.Target.SendWireShape(s.wire.id, s.wire.middlePointHeight, s.wire.flat);
        }
    }

    /// <summary>Muestra/oculta el recorrido de la corriente (antes: Shift izquierdo).</summary>
    public static void TogglePathView()
    {
        WireManager.electricityPathView = !WireManager.electricityPathView;
        WireManager.UpdateElectricityParameters();
        foreach (Wire wire in WireManager.connectedWires)
        {
            if (Selection.IsWireSelected(wire)) continue;
            wire.lineRenderer.material = WireManager.electricityPathView ? ResourcesManager.yellow : wire.wireColor;
        }
        NotifyStateChanged();
    }

    /// <summary>Recalcula la electricidad ahora (antes: barra espaciadora).</summary>
    public static void RecalculateNow()
    {
        WireManager.UpdateElectricityParameters();
        NodeManager.CalculateNodes();
    }

    static void AfterTopologyChange()
    {
        if (WireManager.electricityPathView)
            WireManager.UpdateElectricityParameters();
        NotifyStateChanged();
    }

    // ---------------- APLICAR CAMBIOS QUE LLEGAN POR RED ----------------

    public static Wire FindWire(string id)
    {
        foreach (var w in Wire._registry) if (w.id == id) return w;
        return null;
    }

    public static Item FindItem(string id)
    {
        foreach (var i in Item._registry) if (i.id == id) return i;
        return null;
    }

    static GameObject Resolve(string path)
    {
        var t = CircuitSpace.FromPath(path);
        return t != null ? t.gameObject : null;
    }

    public static void ApplyRemoteWire(string id, string startPath, string endPath, float arc, bool flat)
    {
        if (FindWire(id) != null) return;
        var start = Resolve(startPath);
        var end = Resolve(endPath);
        if (start == null || end == null)
        {
            CircuitLog.Warning($"[Red] No se encontró el metal del cable {id} ({startPath} -> {endPath}).");
            return;
        }

        CircuitSync.BeginRemote();
        try
        {
            var wire = new Wire(start, end, arc, null, id);
            wire.FinishWireCreation();
            if (flat) wire.SetFlat(true);
            AfterTopologyChange();
        }
        finally { CircuitSync.EndRemote(); }
    }

    public static void ApplyRemoteItem(string id, string type, string color, string startPath, string endPath, float height)
    {
        if (FindItem(id) != null) return;
        var start = Resolve(startPath);
        var end = Resolve(endPath);
        if (start == null || end == null)
        {
            CircuitLog.Warning($"[Red] No se encontró el metal del item {id} ({startPath} -> {endPath}).");
            return;
        }

        // Crear un Item pisa Wire/Item.justCreated: guardar lo que este jugador esté creando.
        var localWire = Wire.justCreated;
        var localItem = Item.justCreated;

        CircuitSync.BeginRemote();
        try
        {
            var item = new Item(start, type, color, id);
            item.heightAboveBoard = Mathf.Clamp(height, item.minHeight, item.maxHeight);
            item.endObject = end;
            item.wire2.endObject = end;
            item.wire1.FinishWireCreation();
            item.wire2.FinishWireCreation();
            Item._registry.Add(item);
            item.UpdateItem();
            item.UpdateMeshes();
            AfterTopologyChange();
        }
        finally
        {
            Wire.justCreated = localWire;
            Item.justCreated = localItem;
            CircuitSync.EndRemote();
        }
    }

    public static void ApplyRemoteDelete(string id)
    {
        CircuitSync.BeginRemote();
        try
        {
            var item = FindItem(id);
            if (item != null) { DeleteItem(item); return; }
            var wire = FindWire(id);
            if (wire != null) DeleteWire(wire);
        }
        finally { CircuitSync.EndRemote(); }
    }

    public static void ApplyRemoteWireShape(string id, float arc, bool flat)
    {
        var wire = FindWire(id);
        if (wire == null) return;
        wire.middlePointHeight = arc;
        if (wire.flat != flat) wire.SetFlat(flat);
        else wire.UpdatePointsOfWire();
        wire.UpdateMeshOfWire();
    }

    public static void ApplyRemoteItemHeight(string id, float height)
    {
        var item = FindItem(id);
        if (item == null) return;
        item.SetHeight(height);
        item.UpdateMeshes();
    }

    public static void ApplyRemoteLedColor(string id, string color)
    {
        var item = FindItem(id);
        if (item == null) return;
        item.SetLedColor(color);
    }

    public static void ApplyRemoteClear()
    {
        CircuitSync.BeginRemote();
        try { ClearCircuit(); }
        finally { CircuitSync.EndRemote(); }
    }

    /// <summary>Coloca un componente (batería/breadboard) movido por otro jugador.</summary>
    public static void ApplyRemoteComponentPose(string path, Vector3 localPosition, Quaternion localRotation)
    {
        var t = CircuitSpace.FromPath(path);
        if (t == null) return;
        t.localPosition = localPosition;
        t.localRotation = localRotation;
        Wire.UpdateWirePositionComponent(t.gameObject);
        Item.UpdateItemAll(t.gameObject);
    }
}

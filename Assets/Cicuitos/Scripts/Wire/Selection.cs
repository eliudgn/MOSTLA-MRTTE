using System.Collections.Generic;
using UnityEngine;

public class Selection
{
    public static bool multiSelectionEnabled = false;
    public Material previousMaterial;

    //Wire selection
    public Wire wire;
    public Material previousStartMetalMaterial;
    public Material previousEndMetalMaterial;
    public static bool oneWireIsSelected = false;
    public static List<Selection> currentlySelectedWires = new List<Selection>();

    //Item selection
    public Item item;
    public static bool oneItemIsSelected = false;
    public static List<Selection> currentlySelectedItems = new List<Selection>();

    public Selection(Wire _wire=null, Item _item=null)
    {
        wire = _wire;
        item = _item;

        if (_wire != null)
        {
            if (IsWireSelected(_wire)) return; // evitar doble selección (guardaría el resaltado como "original")
            SaveCurrentWireMaterials();
            SetNewWireMaterial();
            currentlySelectedWires.Add(this);
            oneWireIsSelected = true;
        }
        else if (_item != null)
        {
            if (IsItemSelected(_item)) return;
            SaveCurrentItemMaterial();
            SetNewItemMaterial();
            currentlySelectedItems.Add(this);
            oneItemIsSelected = true;
        }
    }

    public static bool IsWireSelected(Wire wire)
    {
        foreach (Selection current in currentlySelectedWires)
            if (current.wire == wire)
                return true;
        return false;
    }

    public static bool IsItemSelected(Item item)
    {
        foreach (Selection current in currentlySelectedItems)
            if (current.item == item)
                return true;
        return false;
    }

    /// <summary>Si el item está seleccionado, cambia el material que se restaurará al deseleccionar.</summary>
    public static void ReplaceStoredItemMaterial(Item item, Material material)
    {
        foreach (Selection current in currentlySelectedItems)
            if (current.item == item)
                current.previousMaterial = material;
    }

    public static void UnselectSelection()
    {
        if (oneWireIsSelected) UnselectAllWires();
        if (oneItemIsSelected) UnselectAllItems();
    }

    /// <summary>Borra todo lo seleccionado (cables e items) limpiando TODAS las referencias.</summary>
    public static void DeleteSelection()
    {
        CircuitActions.DeleteSelection();
    }

    /// <summary>Quita un cable de la selección (restaurando materiales si aún existen).</summary>
    public static void Forget(Wire wire)
    {
        for (int i = currentlySelectedWires.Count - 1; i >= 0; i--)
        {
            if (currentlySelectedWires[i].wire != wire) continue;
            ResetWireMaterial(currentlySelectedWires[i]);
            ResetMetalsMaterial(currentlySelectedWires[i]);
            currentlySelectedWires.RemoveAt(i);
        }
        oneWireIsSelected = currentlySelectedWires.Count > 0;
    }

    /// <summary>Quita un item de la selección.</summary>
    public static void Forget(Item item)
    {
        for (int i = currentlySelectedItems.Count - 1; i >= 0; i--)
        {
            if (currentlySelectedItems[i].item != item) continue;
            ResetItemMaterial(currentlySelectedItems[i]);
            currentlySelectedItems.RemoveAt(i);
        }
        oneItemIsSelected = currentlySelectedItems.Count > 0;
    }

    /// <summary>Vacía la selección sin tocar materiales (al reiniciar/limpiar el circuito).</summary>
    public static void ClearWithoutRestoring()
    {
        currentlySelectedWires.Clear();
        currentlySelectedItems.Clear();
        oneWireIsSelected = false;
        oneItemIsSelected = false;
        multiSelectionEnabled = false;
    }

    private static void UnselectAllWires()
    {
        foreach (Selection current in currentlySelectedWires)
        {
            ResetWireMaterial(current);
            ResetMetalsMaterial(current);
        }
        currentlySelectedWires.Clear();
        oneWireIsSelected = false;
    }

    private static void UnselectAllItems()
    {
        foreach (Selection current in currentlySelectedItems)
        {
            ResetItemMaterial(current);
        }
        currentlySelectedItems.Clear();
        oneItemIsSelected = false;
    }

    private static void ResetItemMaterial(Selection current)
    {
        if (current.item == null || current.item.itemObject == null) return;
        var renderer = current.item.itemObject.GetComponent<MeshRenderer>();
        if (renderer != null && current.previousMaterial != null)
            renderer.material = current.previousMaterial;
    }

    private static void ResetWireMaterial(Selection current)
    {
        if (current.wire == null || current.wire.lineRenderer == null) return;
        current.wire.lineRenderer.material = current.previousMaterial != null ? current.previousMaterial : current.wire.wireColor;
    }

    private static void ResetMetalsMaterial(Selection current)
    {
        if (current.wire == null) return;
        SetMaterial(current.wire.startObject, current.previousStartMetalMaterial);
        SetMaterial(current.wire.endObject, current.previousEndMetalMaterial);
    }

    private static void SetMaterial(GameObject obj, Material material)
    {
        if (obj == null || material == null) return;
        var renderer = obj.GetComponent<MeshRenderer>();
        if (renderer != null)
            renderer.sharedMaterial = material; // sharedMaterial: no crea copias de material en cada clic
    }

    private static Material GetMaterial(GameObject obj)
    {
        if (obj == null) return null;
        // Si el metal está resaltado por el hover XR, guardar el material de antes del hover.
        if (obj.TryGetComponent(out XRMetalInteractable metal) && metal.MaterialBeforeHover != null)
            return metal.MaterialBeforeHover;
        var renderer = obj.GetComponent<MeshRenderer>();
        return renderer != null ? renderer.sharedMaterial : null;
    }

    private void SetNewItemMaterial()
    {
        SetMaterial(item.itemObject, ResourcesManager.highlightItemMaterial);
    }

    private void SaveCurrentItemMaterial()
    {
        // El material "real" del LED (no una copia resaltada), para restaurarlo bien.
        previousMaterial = item.itemMaterial != null ? item.itemMaterial : GetMaterial(item.itemObject);
    }

    private void SetNewWireMaterial()
    {
        wire.lineRenderer.material = ResourcesManager.highlightWireMaterial;
        SetMaterial(wire.startObject, ResourcesManager.highlightWireMaterial);
        SetMaterial(wire.endObject, ResourcesManager.highlightWireMaterial);
    }

    private void SaveCurrentWireMaterials()
    {
        previousMaterial = wire.wireColor != null ? wire.wireColor : wire.lineRenderer.material;
        previousStartMetalMaterial = GetMaterial(wire.startObject);
        previousEndMetalMaterial = GetMaterial(wire.endObject);
    }
}

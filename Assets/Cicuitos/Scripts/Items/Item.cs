using System.Collections.Generic;
using UnityEngine;

public class Item
{
    public GameObject itemObject;
    public string type;
    public string color = "red";
    public static Item justCreated = null;
    public static bool moveItemUpDown = false;

    // ---------------- ALTURA (UNIDADES DE CIRCUITO, POR INSTANCIA) ----------------
    // Antes eran alturas absolutas de mundo y min/max eran static, así que crear un LED cambiaba
    // los límites de TODAS las resistencias (y viceversa): por eso salían a distintas alturas.
    // Ahora cada item guarda su altura sobre el extremo más alto de sus patas.
    public float heightAboveBoard;
    public float minHeight;
    public float maxHeight;

    public static readonly string[] LedColors = { "red", "green", "yellow", "blue" };

    // Tamaños en unidades de circuito (los mismos que se veían en el proyecto, ya sin depender del mundo).
    public static Vector3 ledScale = new Vector3(0.55f, 0.8f, 0.35f);
    public static Vector3 resistorScale = new Vector3(1.2f, 0.225f, 0.225f);
    public static float legThickness = 0.05f;

    public Material wireColor;
    /// <summary>Grosor de las patas en unidades de circuito.</summary>
    public float wireThickness;
    public Wire wire1;
    public Wire wire2;

    private GameObject m1obj;
    private GameObject m2obj;

    public GameObject startObject;
    public GameObject endObject;

    public Material itemMaterial;

    public List<Wire> wiresOfItem = new List<Wire>();

    public static List<Item> _registry = new List<Item>();

    /// <summary>Id único (también por red). Se usa en el nombre del objeto.</summary>
    public string id;

    public Item(GameObject collideObject, string _type, string _color = "red", string _id = null)
    {
        startObject = collideObject;
        type = _type;
        id = string.IsNullOrEmpty(_id) ? Wire.NewId() : _id;

        if (_type == "Battery")
        {
            itemObject = collideObject;
            return;
        }

        Transform root = CircuitSpace.Root;

        if (_type == "LED")
        {
            heightAboveBoard = CircuitHeights.LedDefault;
            minHeight = CircuitHeights.LedMin;
            maxHeight = CircuitHeights.LedMax;
            itemObject = Object.Instantiate(ResourcesManager.prefabLED, root);
            itemObject.transform.localScale = ledScale;
            wireColor = ResourcesManager.grey;
            wireThickness = legThickness;
            itemObject.GetComponent<Properties>().requiredCurrent = 20;
            itemObject.GetComponent<Properties>().minCurrent = 2;
            itemObject.GetComponent<Properties>().maxCurrent = 30;
            SetLedColor(_color);
        }
        else if (_type == "Resistor")
        {
            heightAboveBoard = CircuitHeights.ResistorDefault;
            minHeight = CircuitHeights.ResistorMin;
            maxHeight = CircuitHeights.ResistorMax;
            itemObject = Object.Instantiate(ResourcesManager.prefabResistor, root);
            itemObject.transform.localScale = resistorScale;
            wireColor = ResourcesManager.grey;
            wireThickness = legThickness;
            itemObject.GetComponent<Properties>().resistance = 0.5;
        }

        itemObject.name = $"{_type}_{id}";
        itemObject.transform.localRotation = Quaternion.identity;
        itemObject.transform.position = startObject.transform.position;

        XRSetupUtility.MakeXRInteractable(itemObject);
        itemObject.GetComponent<Properties>().item = this;

        m1obj = itemObject.transform.Find("m0").gameObject;
        m2obj = itemObject.transform.Find("m1").gameObject;

        wire1 = new Wire(startObject, m1obj, -1f, this, id + "a");
        wire2 = new Wire(m2obj, null, -1f, this, id + "b");

        if (_type == "LED")
        {
            //set poles for wires, where the first wire is positive and the last one negative
            wire1.lineObject.GetComponent<Properties>().polarity = 0;
            wire2.lineObject.GetComponent<Properties>().polarity = 1;
        }

        wiresOfItem.Add(wire1);
        wiresOfItem.Add(wire2);

        wire1.lineRenderer.material = wireColor;
        wire2.lineRenderer.material = wireColor;

        justCreated = this;
        UpdateItem();
    }

    /// <summary>Cambia el color (y la caída de tensión) de un LED.</summary>
    public void SetLedColor(string newColor)
    {
        if (type != "LED" || itemObject == null) return;

        var props = itemObject.GetComponent<Properties>();
        color = string.IsNullOrEmpty(newColor) ? "red" : newColor;

        switch (color)
        {
            case "green":
                itemMaterial = ResourcesManager.LED_green;
                props.voltageDrop = 3;
                break;
            case "yellow":
                itemMaterial = ResourcesManager.LED_yellow;
                props.voltageDrop = 2.3;
                break;
            case "blue":
                itemMaterial = ResourcesManager.LED_blue;
                props.voltageDrop = 3.4;
                break;
            default:
                color = "red";
                itemMaterial = ResourcesManager.LED_red;
                props.voltageDrop = 1.9;
                break;
        }

        // Si está seleccionado, Selection restaurará este material al deseleccionar.
        Selection.ReplaceStoredItemMaterial(this, itemMaterial);
        if (!Selection.IsItemSelected(this))
            itemObject.GetComponent<MeshRenderer>().material = itemMaterial;
    }

    public static void UpdateItemAll(GameObject obj)
    {
        foreach (Item item in Item._registry)
        {
            if (item.startObject == null || item.endObject == null) continue;
            if (item.startObject.transform.IsChildOf(obj.transform) || item.endObject.transform.IsChildOf(obj.transform))
                item.UpdateItem();
        }
    }

    /// <summary>Recalcula todos los items (tras sincronizar por red, reubicar la mesa...).</summary>
    public static void UpdateAll()
    {
        foreach (Item item in Item._registry)
            if (item.itemObject != null && item.startObject != null)
                item.UpdateItem();
    }

    public void UpdateItem()
    {
        if (itemObject == null || wire1 == null || wire2 == null) return;

        UpdateItemPositionAndRotation();

        wire1.lineRenderer.SetPosition(wire1.verticesAmount - 1, m1obj.transform.position);
        wire2.lineRenderer.SetPosition(0, m2obj.transform.position);
        if (endObject != null)
            wire2.lineRenderer.SetPosition(wire2.verticesAmount - 1, endObject.transform.position);

        wire1.UpdatePointsOfWire();
        wire2.UpdatePointsOfWire();
    }

    /// <summary>Extremo final del item en mundo (el metal destino, o el puntero mientras se crea).</summary>
    Vector3 EndWorldPosition =>
        endObject != null ? endObject.transform.position : wire2.lineRenderer.GetPosition(wire2.verticesAmount - 1);

    public void UpdateItemPositionAndRotation()
    {
        // Todo en el espacio local de Components: no depende de la altura de la mesa ni de su escala.
        Vector3 a = CircuitSpace.ToLocal(startObject.transform.position);
        Vector3 b = CircuitSpace.ToLocal(EndWorldPosition);

        Vector3 middle = (a + b) / 2f;
        middle.y = Mathf.Max(a.y, b.y) + heightAboveBoard;
        itemObject.transform.localPosition = itemObject.transform.parent == CircuitSpace.Root
            ? middle
            : itemObject.transform.parent.InverseTransformPoint(CircuitSpace.ToWorld(middle));

        //rotation = angle between p1 and p2 (alrededor del "arriba" del circuito)
        float angle = Functions.GetYRotationBetween2Points(a, b);
        itemObject.transform.rotation = CircuitSpace.ToWorldRotation(Quaternion.AngleAxis(-angle, Vector3.up));
    }

    /// <summary>Sube/baja el item (unidades de circuito).</summary>
    public void AdjustHeight(float delta)
    {
        SetHeight(heightAboveBoard + delta);
    }

    public void SetHeight(float height)
    {
        heightAboveBoard = Mathf.Clamp(height, minHeight, maxHeight);
        UpdateItem();
    }

    public void UpdateMeshes()
    {
        wire1?.UpdateMeshOfWire();
        wire2?.UpdateMeshOfWire();
    }
}

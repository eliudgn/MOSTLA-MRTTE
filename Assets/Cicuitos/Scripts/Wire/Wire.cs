using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Wire
{
    public static List<Wire> _registry = new();
    public static int defaultVerticesAmount = 20;
    public int verticesAmount = defaultVerticesAmount;

    // ---------------- GEOMETRÍA (en UNIDADES DE CIRCUITO, no metros) ----------------
    // Antes eran alturas absolutas de mundo (0.15, 1.23...), por eso los cables quedaban flotando
    // o se iban hacia arriba al escalar el circuito. Ahora todo es relativo al punto más alto de los
    // dos extremos del cable y se convierte con la escala real de "Components" (ver CircuitSpace).

    /// <summary>Altura del arco sobre el extremo más alto. Negativo = automática según la longitud.</summary>
    public float middlePointHeight = -1f;
    public static float minMiddlePointHeight => CircuitHeights.WireArcMin;
    public static float maxMiddlePointHeight => CircuitHeights.WireArcMax;

    /// <summary>Altura de un cable plano sobre el extremo más alto.</summary>
    public static float flatHeight => CircuitHeights.WireFlat;

    /// <summary>Grosor por defecto de un cable (unidades de circuito; 0.09 = 3.6 mm con escala 0.04).</summary>
    public static float defaultWireThickness = 0.09f;

    public GameObject startObject;
    public GameObject endObject;
    public GameObject lineObject;
    public LineRenderer lineRenderer;
    public static Wire justCreated;

    public Material wireColor;
    /// <summary>Grosor en unidades de circuito.</summary>
    public float wireThickness;

    public Item parentItem = null;

    MeshCollider meshCollider;
    Mesh mesh;

    //for updateElectricityParameters() to check if wire has been visited
    public bool updated = false;

    public bool flat = false;

    /// <summary>Id único (también por red). Se usa en el nombre del objeto.</summary>
    public string id;
    static int localIdCounter;

    public Wire(GameObject obj1, GameObject obj2 = null, float _middlePointHeight = -1f, Item _item = null, string _id = null)
    {
        parentItem = _item;
        startObject = obj1;
        endObject = obj2;
        id = string.IsNullOrEmpty(_id) ? NewId() : _id;

        if (_middlePointHeight > 0f)
            middlePointHeight = _middlePointHeight;
        if (obj2 == null)
            justCreated = this;

        if (_item != null)
        {
            wireThickness = _item.wireThickness;
            wireColor = _item.wireColor;
        }
        else
        {
            wireThickness = defaultWireThickness;
            wireColor = ResourcesManager.wireMaterial;
        }

        CreateLineObject();
        UpdatePointsOfWire();

        // El MeshCollider debe existir ANTES del interactuable XR: XRBaseInteractable recoge sus
        // colliders en Awake (dentro de AddComponent).
        mesh = new Mesh();
        meshCollider = lineObject.AddComponent<MeshCollider>();
        XRSetupUtility.MakeXRInteractable(lineObject);
        lineObject.AddComponent<XRWireInteractable>();
    }

    /// <summary>Id local único: prefijo del cliente de red + contador.</summary>
    public static string NewId()
    {
        localIdCounter++;
        return CircuitNetworkIds.Prefix + localIdCounter;
    }

    public static void ResetIdCounter() => localIdCounter = 0;

    public void WireFollowMouse(Wire wire)
    {
        if (Mouse.current == null) return;
        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Vector3 targetPosition = MouseInteraction.GetNewPosition(mousePosition, Vector2.zero, wire.lineRenderer.GetPosition(justCreated.verticesAmount - 1));

        wire.lineRenderer.SetPosition(verticesAmount - 1, targetPosition);
        UpdatePointsOfWire();
    }

    /// <summary>Mueve el extremo libre del cable en creación a un punto de mundo (ray, mano, ratón).</summary>
    public void SetFreeEndPosition(Vector3 worldPoint)
    {
        if (lineRenderer == null) return;
        lineRenderer.SetPosition(verticesAmount - 1, worldPoint);
        UpdatePointsOfWire();
    }

    private void CreateLineObject()
    {
        lineObject = new GameObject($"wire_{id}")
        {
            tag = "Wire"
        };

        GameObject parent = ComponentsManager.components;

        if (parent != null)
        {
            lineObject.transform.SetParent(parent.transform, false);
        }

        lineObject.AddComponent<Properties>();
        lineObject.GetComponent<Properties>().wire = this;

        lineRenderer = lineObject.AddComponent<LineRenderer>();
        lineRenderer.useWorldSpace = true;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.material = wireColor;
        lineRenderer.positionCount = verticesAmount;
        RefreshWidth();

        //set all positions of line renderer
        Vector3[] positions = new Vector3[verticesAmount];
        Vector3 initPosition;

        //get initial position for all points
        if (parentItem != null) initPosition = parentItem.startObject.transform.position;
        else initPosition = startObject.transform.position;

        //set position of all points to initial position
        for (int i = 0; i < verticesAmount; i++)
            positions[i] = initPosition;

        lineRenderer.SetPositions(positions);
        lineRenderer.numCapVertices = 4;
    }

    /// <summary>Convierte el grosor (unidades de circuito) a metros con la escala actual.</summary>
    public void RefreshWidth()
    {
        if (lineRenderer != null)
            lineRenderer.widthMultiplier = wireThickness * CircuitSpace.UnitToWorld;
    }

    public static void UpdateWirePositionComponent(GameObject obj)
    {
        //this method updates the wire positions when a component is being moved
        foreach (Wire wire in Wire._registry)
        {
            if (wire.startObject == null || wire.endObject == null) continue;
            if (wire.startObject.transform.IsChildOf(obj.transform) || wire.endObject.transform.IsChildOf(obj.transform))
                wire.UpdateWirePosition();
        }
    }

    /// <summary>Recalcula todos los cables (p. ej. tras sincronizar por red o reubicar la mesa).</summary>
    public static void UpdateAllPositions()
    {
        foreach (Wire wire in Wire._registry)
        {
            if (wire.startObject == null || wire.endObject == null) continue;
            wire.RefreshWidth();
            wire.UpdateWirePosition();
        }
    }

    public void UpdateWirePosition()
    {
        if (startObject == null || endObject == null || lineRenderer == null) return;
        this.lineRenderer.SetPosition(0, this.startObject.transform.position);
        this.lineRenderer.SetPosition(this.verticesAmount - 1, this.endObject.transform.position);
        this.UpdatePointsOfWire();
    }

    /// <summary>Altura de arco efectiva (unidades de circuito).</summary>
    public float EffectiveArcHeight(Vector3 localA, Vector3 localB)
    {
        if (middlePointHeight > 0f)
            return middlePointHeight;

        // Automática: cables cortos casi pegados a la placa, largos con más curva.
        Vector2 flatDelta = new Vector2(localB.x - localA.x, localB.z - localA.z);
        return Mathf.Clamp(CircuitHeights.WireArcBase + flatDelta.magnitude * CircuitHeights.WireArcPerUnit,
            CircuitHeights.WireArcAutoMin, CircuitHeights.WireArcAutoMax);
    }

    /// <summary>Cambia la altura del arco (unidades de circuito) partiendo de la actual.</summary>
    public void AdjustArcHeight(float delta)
    {
        if (lineRenderer == null || flat || parentItem != null) return;
        Vector3 a = CircuitSpace.ToLocal(lineRenderer.GetPosition(0));
        Vector3 b = CircuitSpace.ToLocal(lineRenderer.GetPosition(verticesAmount - 1));
        float current = EffectiveArcHeight(a, b);
        middlePointHeight = Mathf.Clamp(current + delta, minMiddlePointHeight, maxMiddlePointHeight);
        UpdatePointsOfWire();
    }

    public void UpdatePointsOfWire()
    {
        if (lineRenderer == null) return;

        Vector3 pos1 = lineRenderer.GetPosition(0);
        Vector3 pos2 = lineRenderer.GetPosition(verticesAmount - 1);
        Vector3 local1 = CircuitSpace.ToLocal(pos1);
        Vector3 local2 = CircuitSpace.ToLocal(pos2);

        if (flat)
        {
            float y = Mathf.Max(local1.y, local2.y) + flatHeight;
            lineRenderer.SetPosition(1, CircuitSpace.ToWorld(new Vector3(local1.x, y, local1.z)));
            lineRenderer.SetPosition(verticesAmount - 2, CircuitSpace.ToWorld(new Vector3(local2.x, y, local2.z)));
            return;
        }

        if (pos2 == pos1) return;

        Vector3 middleLocal;
        if (parentItem != null && parentItem.itemObject != null)
        {
            // Pata de LED/resistencia: sale horizontal del pin y baja recta al agujero,
            // como una pata doblada real (antes hacía un arco por encima del componente).
            bool pinIsStart = startObject != null && startObject.transform.IsChildOf(parentItem.itemObject.transform);
            Vector3 pin = pinIsStart ? local1 : local2;
            Vector3 hole = pinIsStart ? local2 : local1;
            middleLocal = new Vector3(hole.x, pin.y, hole.z);
        }
        else
        {
            middleLocal = (local1 + local2) / 2f;
            // Bézier cuadrática: el punto más alto de la curva queda a la MITAD de la altura del punto de
            // control. Se duplica para que el arco alcance realmente la altura pedida.
            middleLocal.y = Mathf.Max(local1.y, local2.y) + 2f * EffectiveArcHeight(local1, local2);
        }

        Vector3[] positions = CalculateVertices(pos1, CircuitSpace.ToWorld(middleLocal), pos2, verticesAmount);
        positions[0] = pos1;
        positions[verticesAmount - 1] = pos2;
        lineRenderer.SetPositions(positions);
    }

    static Vector3[] CalculateVertices(Vector3 from, Vector3 middle, Vector3 to, int vertices)
    {
        Vector3[] result = new Vector3[vertices];

        for (int i = 0; i < vertices; i++)
        {
            // (vertices - 1) para que el último punto caiga exactamente en "to"
            float t = i / (float)(vertices - 1);
            result[i] = CalculateQuadraticBezierPoint(t, from, middle, to);
        }
        return result;
    }

    static Vector3 CalculateQuadraticBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
    {
        // B(t) = (1-t)^2*p0 + 2*(1-t)*t*p1 + t^2*p2 , 0 < t < 1
        Vector3 result = ((1 - t) * (1 - t)) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
        return result;
    }

    public void UpdateMeshOfWire()
    {
        if (lineRenderer == null || meshCollider == null) return;
        if (GameManagerCircuitos.cam == null) GameManagerCircuitos.FindCamera();
        if (GameManagerCircuitos.cam == null) return;

        lineRenderer.BakeMesh(mesh, GameManagerCircuitos.cam);
        meshCollider.sharedMesh = null; // fuerza a PhysX a recalcular el collider
        meshCollider.sharedMesh = mesh;
    }

    public static void UpdateAllMeshes()
    {
        foreach (Wire wire in Wire._registry)
        {
            wire.UpdateMeshOfWire();
        }
    }

    public void MakeWireFlat()
    {
        Vector3 start = lineRenderer.GetPosition(0);
        Vector3 end = lineRenderer.GetPosition(verticesAmount - 1);
        verticesAmount = 4;
        lineRenderer.positionCount = 4;
        lineRenderer.SetPosition(0, start);
        lineRenderer.SetPosition(3, end);
        flat = true;
        UpdatePointsOfWire();
        UpdateMeshOfWire();
    }

    public void MakeWireCurve()
    {
        Vector3 startPos = lineRenderer.GetPosition(0);
        Vector3 endPos = lineRenderer.GetPosition(verticesAmount - 1);

        flat = false;
        verticesAmount = defaultVerticesAmount;
        lineRenderer.positionCount = 0;
        lineRenderer.positionCount = defaultVerticesAmount;
        lineRenderer.SetPosition(0, startPos);
        lineRenderer.SetPosition(verticesAmount - 1, endPos);
        UpdatePointsOfWire();
        UpdateMeshOfWire();
    }

    public void SetFlat(bool value)
    {
        if (value == flat || parentItem != null) return;
        if (value) MakeWireFlat();
        else MakeWireCurve();
    }

    public void AttachToParent()
    {
        AddTo(startObject);
        AddTo(endObject);
    }

    void AddTo(GameObject metal)
    {
        if (metal == null || metal.transform.parent == null) return;
        var props = metal.transform.parent.GetComponent<Properties>();
        if (props != null && !props.attachedWires.Contains(this))
            props.attachedWires.Add(this);
    }

    /// <summary>Quita este cable de las listas de sus dos extremos (antes de destruirlo).</summary>
    public void DetachFromParents()
    {
        RemoveFrom(startObject);
        RemoveFrom(endObject);
    }

    void RemoveFrom(GameObject metal)
    {
        if (metal == null || metal.transform.parent == null) return;
        var props = metal.transform.parent.GetComponent<Properties>();
        if (props != null)
            props.attachedWires.Remove(this);
    }

    public void FinishWireCreation()
    {
        AttachToParent();
        UpdateWirePosition();
        UpdateMeshOfWire();
        if (!_registry.Contains(this))
            _registry.Add(this);
    }

    public void FlipStartEndOfWire()
    {
        Vector3 temp = lineRenderer.GetPosition(0);
        lineRenderer.SetPosition(0, lineRenderer.GetPosition(verticesAmount - 1));
        lineRenderer.SetPosition(verticesAmount - 1, temp);
    }

    public double HasCurrent()
    {
        if (this.startObject.transform.parent.GetComponent<Properties>().current != 0f)
            return this.startObject.transform.parent.GetComponent<Properties>().current;
        if (this.endObject.transform.parent.GetComponent<Properties>().current != 0f)
            return this.endObject.transform.parent.GetComponent<Properties>().current;

        return 0f;
    }

    public void SetCurrent(GameObject obj, float current)
    {
        obj.transform.parent.GetComponent<Properties>().current = current;
    }
}

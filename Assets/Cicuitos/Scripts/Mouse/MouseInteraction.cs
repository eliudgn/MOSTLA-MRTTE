using UnityEngine;
using UnityEngine.InputSystem;
using static WireManager;

/// <summary>
/// Interacción con ratón y teclado (editor / PC). Usa la MISMA lógica que XR (CircuitActions).
///
///   Clic izq. en agujero ... empezar / terminar cable, LED o resistencia
///   Clic izq. en cable ..... seleccionar (arrastrar arriba/abajo = altura del arco)
///   Clic izq. en LED/resis . seleccionar (arrastrar arriba/abajo = altura)
///   Arrastrar batería/placa  mover (altura fija)
///   Clic derecho ........... cancelar lo que se crea / girar 90° el componente arrastrado
///   Tab .................... herramienta (Cable / LED / Resistencia)
///   C ...................... color del LED
///   F ...................... cable plano / curvo
///   Supr ................... borrar lo seleccionado
///   Espacio ................ recalcular
///   Shift izq. ............. ruta de la corriente
///   Ctrl ................... multiselección (mantener)
/// </summary>
public class MouseInteraction : MonoBehaviour
{
    public GameObject selectedObject;
    private Vector2 offsetOnScreen;
    public readonly float speed = 100;

    private Vector2 previousPosition = Vector2.zero;

    public static bool changeMiddlePoint = false;
    // Unidades de circuito por píxel de ratón
    public readonly static float changeMiddlePointSpeed = 0.01f;
    public readonly static float changeItemYSpeed = 0.01f;

    void Update()
    {
        // En Meta Quest no hay ratón ni teclado: Mouse.current / Keyboard.current son null.
        if (Mouse.current == null || Keyboard.current == null)
            return;

        // El cable/item que empezó el ratón sigue al ratón
        if (XRWireFollow.mouseControlled && Wire.justCreated != null)
        {
            Wire.justCreated.WireFollowMouse(Wire.justCreated);
            Item.justCreated?.UpdateItem();
        }
        else if (selectedObject != null)
        {
            Cursor.visible = false;
            if (MoveObjectToPosition(selectedObject))
            {
                Wire.UpdateWirePositionComponent(selectedObject);
                Item.UpdateItemAll(selectedObject);
            }
        }
        else if (changeMiddlePoint || Item.moveItemUpDown)
        {
            Vector2 mousePos = Mouse.current.position.ReadValue();
            if (mousePos != previousPosition)
            {
                float delta = (mousePos.y - previousPosition.y) * (changeMiddlePoint ? changeMiddlePointSpeed : changeItemYSpeed);
                previousPosition = mousePos;
                CircuitActions.AdjustSelectedHeight(delta);
            }
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
            OnLeftPressed();
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
            OnLeftReleased();

        if (Mouse.current.rightButton.wasPressedThisFrame)
            OnRightPressed();
        else if (Mouse.current.middleButton.wasReleasedThisFrame)
            Wire.UpdateAllMeshes();

        HandleKeyboard();
    }

    void OnLeftPressed()
    {
        RaycastHit hit = CastRay();
        if (hit.collider == null) return;

        GameObject clicked = hit.collider.gameObject;

        if (IsMetal(clicked))
        {
            bool wasCreating = CircuitActions.IsCreating;
            CircuitActions.OnMetalClicked(clicked);
            if (!wasCreating && CircuitActions.IsCreating)
                XRWireFollow.mouseControlled = true;
            return;
        }

        // Mientras se crea algo, los clics que no son en un metal se ignoran.
        if (CircuitActions.IsCreating) return;

        if (clicked.CompareTag("MetalStrip"))
        {
            UIManager.DisplayMetalStripProperties(clicked);
        }
        else if (IsWire(hit.collider))
        {
            Wire wire = clicked.GetComponent<Properties>().wire;
            CircuitActions.SelectWireOrItsItem(wire, toggle: false);
            changeMiddlePoint = Selection.IsWireSelected(wire) && wire.parentItem == null;
            Item.moveItemUpDown = !changeMiddlePoint && Selection.oneItemIsSelected;
            previousPosition = Mouse.current.position.ReadValue();
        }
        else if (IsItem(clicked))
        {
            CircuitActions.SelectItem(clicked.GetComponent<Properties>().item, toggle: false);
            Item.moveItemUpDown = true;
            previousPosition = Mouse.current.position.ReadValue();
        }
        else if (clicked.CompareTag("Battery") || clicked.CompareTag("Breadboard"))
        {
            selectedObject = clicked;
            offsetOnScreen = GetOffsetOfObject(selectedObject);
            previousPosition = Mouse.current.position.ReadValue();
            UIManager.DisplayComponentProperties(clicked);
        }
        else if (!Selection.multiSelectionEnabled)
        {
            CircuitActions.ClearSelection();
        }
    }

    void OnLeftReleased()
    {
        if (Item.moveItemUpDown || changeMiddlePoint)
        {
            foreach (Selection current in Selection.currentlySelectedItems)
                current.item?.UpdateMeshes();
            foreach (Selection current in Selection.currentlySelectedWires)
                current.wire?.UpdateMeshOfWire();
        }
        Item.moveItemUpDown = false;
        changeMiddlePoint = false;

        if (selectedObject != null)
        {
            SendPose(selectedObject);
            selectedObject = null;
            Cursor.visible = true;
            Wire.UpdateAllMeshes();
        }
    }

    void OnRightPressed()
    {
        if (CircuitActions.CancelCreation())
            return;

        if (selectedObject != null)
        {
            //rotation on right click (solo alrededor del eje vertical del circuito)
            selectedObject.transform.localRotation = Quaternion.Euler(0f, selectedObject.transform.localEulerAngles.y + 90f, 0f);
            Wire.UpdateWirePositionComponent(selectedObject);
            Item.UpdateItemAll(selectedObject);
            SendPose(selectedObject);
        }
    }

    void HandleKeyboard()
    {
        var kb = Keyboard.current;

        if (kb.deleteKey.wasPressedThisFrame) CircuitActions.DeleteOrCancel();
        else if (kb.fKey.wasPressedThisFrame) CircuitActions.ToggleFlatSelected();
        else if (kb.tabKey.wasPressedThisFrame) CircuitActions.CycleTool();
        else if (kb.cKey.wasPressedThisFrame) CircuitActions.CycleLedColor();
        else if (kb.spaceKey.wasPressedThisFrame) CircuitActions.RecalculateNow();
        else if (kb.leftShiftKey.wasPressedThisFrame) CircuitActions.TogglePathView();

        if (kb.ctrlKey.wasPressedThisFrame) CircuitActions.SetMultiSelect(true);
        else if (kb.ctrlKey.wasReleasedThisFrame) CircuitActions.SetMultiSelect(false);
    }

    static void SendPose(GameObject obj)
    {
        if (!CircuitSync.ShouldSend || obj == null) return;
        string path = CircuitSpace.GetPath(obj.transform);
        if (path != null)
            CircuitSync.Target.SendComponentPose(path, obj.transform.localPosition, obj.transform.localRotation);
    }

    public bool MoveObjectToPosition(GameObject obj)
    {
        //avoid unnecessary calculations if the mouse positions remains the same
        Vector2 mousePosition = Mouse.current.position.ReadValue();
        if (mousePosition == previousPosition) return false;

        previousPosition = mousePosition;
        Vector3 targetPosition = GetNewPosition(mousePosition, offsetOnScreen, obj.transform.position);

        // Mover en el plano del circuito, con la altura local fija y dentro de la zona de trabajo.
        float lockedY = obj.transform.localPosition.y;
        obj.transform.position = Vector3.Lerp(obj.transform.position, targetPosition, speed * Time.deltaTime);
        Vector3 local = obj.transform.localPosition;
        Vector2 bounds = obj.TryGetComponent(out XRTabletopLock tabletopLock)
            ? tabletopLock.boundsHalfExtents
            : new Vector2(GameManagerCircuitos.mapLimit + 2, GameManagerCircuitos.mapLimit);
        local.x = Mathf.Clamp(local.x, -bounds.x, bounds.x);
        local.z = Mathf.Clamp(local.z, -bounds.y, bounds.y);
        local.y = lockedY;
        obj.transform.localPosition = local;

        return true;
    }

    public static Vector3 GetOffsetOfObject(GameObject obj)
    {
        //calculate the offset of the position where the mouse is clicked and
        //the actual screen position of the object
        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Vector2 screenPoint = GameManagerCircuitos.cam.WorldToScreenPoint(obj.transform.position);
        return mousePosition - screenPoint;
    }

    public static Vector3 GetNewPosition(Vector2 mousePosition, Vector2 offset, Vector3 toUpdatePosition)
    {
        // Intersección del rayo del ratón con el plano horizontal del circuito que pasa por el punto.
        Ray ray = GameManagerCircuitos.cam.ScreenPointToRay(mousePosition - offset);
        Plane plane = new Plane(CircuitSpace.Up, toUpdatePosition);
        if (plane.Raycast(ray, out float distance))
            return ray.GetPoint(distance);

        return toUpdatePosition;
    }

    public static RaycastHit CastRay()
    {
        GameManagerCircuitos.FindCamera();
        Ray ray = GameManagerCircuitos.cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        Physics.Raycast(ray, out RaycastHit hit);
        return hit;
    }
}

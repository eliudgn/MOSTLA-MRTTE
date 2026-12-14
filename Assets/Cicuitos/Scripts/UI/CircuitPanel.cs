using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Panel flotante en el mundo (uGUI) para usar el circuito en Meta Quest.
/// Se crea en tiempo de ejecución (no hay que armar nada en el editor) desde GameManagerCircuitos,
/// como hijo del circuito: se oculta junto con el modo de juego.
///
/// Se usa con el ray del control (trigger), con el Near-Far, con POKE (tocar con el dedo) o
/// pellizco de las manos (TrackedDeviceGraphicRaycaster + XR UI Input Module del MRTT).
/// En el editor también funciona con el ratón (GraphicRaycaster).
///
/// Muestra: herramienta actual, color de LED, acciones sobre lo seleccionado (borrar, subir/bajar,
/// plano/curvo, multiselección), ruta de corriente, propiedades del objeto y avisos del circuito.
/// Se coloca a un lado del circuito mirando al jugador y lo sigue con suavidad (se puede fijar).
/// </summary>
public class CircuitPanel : MonoBehaviour
{
    // Tamaño del canvas en "píxeles" y escala a metros (640 x 600 px -> 0.32 x 0.30 m)
    const float Width = 640f;
    const float Height = 600f;
    const float PixelToMeter = 0.0005f;

    [Tooltip("Distancia lateral al centro del circuito (m).")]
    public float sideOffset = 0.34f;
    [Tooltip("Altura sobre el circuito (m).")]
    public float heightOffset = 0.14f;
    [Tooltip("Cuánto se acerca hacia el jugador (m).")]
    public float towardPlayerOffset = 0.06f;
    [Tooltip("El panel se recoloca cuando la cabeza se mueve más que esto (m).")]
    public float repositionDistance = 0.35f;

    public static CircuitPanel Instance { get; private set; }

    static readonly Color Background = new Color(0.08f, 0.10f, 0.14f, 0.92f);
    static readonly Color ButtonColor = new Color(0.20f, 0.24f, 0.32f, 1f);
    static readonly Color ActiveColor = new Color(0.15f, 0.55f, 0.95f, 1f);
    static readonly Color DangerColor = new Color(0.70f, 0.20f, 0.20f, 1f);
    static readonly Color WarningTextColor = new Color(1f, 0.75f, 0.3f, 1f);

    Canvas canvas;
    TextMeshProUGUI statusText;
    TextMeshProUGUI propertiesText;
    TextMeshProUGUI warningText;
    readonly Dictionary<CircuitTool, Image> toolButtons = new();
    readonly Dictionary<string, Image> colorButtons = new();
    Image multiButton;
    Image pathButton;
    Image pinButton;
    TextMeshProUGUI clearLabel;

    bool pinned;
    bool hasPlacement;
    Vector3 lastAnchorHead;
    Vector3 targetPosition;
    Quaternion targetRotation;
    int lastUiVersion = -1;
    float nextRefresh;
    float clearConfirmUntil;

    // ---------------- CREACIÓN ----------------

    public static CircuitPanel Create(Transform parent)
    {
        if (Instance != null) return Instance;

        EnsureEventSystem();

        var go = new GameObject("Circuit Panel (XR)", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var panel = go.AddComponent<CircuitPanel>();
        panel.Build();
        return panel;
    }

    static void EnsureEventSystem()
    {
        // El MRTT ya trae un EventSystem con XR UI Input Module. Solo si no hay ninguno se crea uno.
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) != null)
            return;

        var es = new GameObject("EventSystem (Circuit)");
        es.AddComponent<EventSystem>();
        es.AddComponent<XRUIInputModule>();
    }

    void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        GameManagerCircuitos.FindCamera();
        canvas.worldCamera = GameManagerCircuitos.cam;
        gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
        gameObject.AddComponent<TrackedDeviceGraphicRaycaster>(); // ray / poke / manos
        gameObject.AddComponent<GraphicRaycaster>();              // ratón en el editor

        var rect = (RectTransform)transform;
        rect.sizeDelta = new Vector2(Width, Height);
        // Tamaño real en metros aunque el padre esté escalado (p. ej. bajo "Components", 0.04).
        float parentScale = transform.parent != null ? transform.parent.lossyScale.x : 1f;
        rect.localScale = Vector3.one * (PixelToMeter / Mathf.Max(1e-5f, Mathf.Abs(parentScale)));

        var bg = gameObject.AddComponent<Image>();
        bg.color = Background;

        var layout = gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(16, 16, 12, 12);
        layout.spacing = 8;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;

        AddText(transform, "Simulador de circuitos", 30, FontStyles.Bold, 40);
        statusText = AddText(transform, "", 22, FontStyles.Normal, 30);

        // Herramientas
        var tools = AddRow(transform, 58);
        toolButtons[CircuitTool.Wire] = AddButton(tools, "Cable", () => CircuitActions.SetTool(CircuitTool.Wire));
        toolButtons[CircuitTool.LED] = AddButton(tools, "LED", () => CircuitActions.SetTool(CircuitTool.LED));
        toolButtons[CircuitTool.Resistor] = AddButton(tools, "Resistencia", () => CircuitActions.SetTool(CircuitTool.Resistor));

        // Colores de LED
        var colors = AddRow(transform, 50);
        AddText(colors, "Color LED:", 22, FontStyles.Normal, 50).alignment = TextAlignmentOptions.MidlineLeft;
        foreach (var c in Item.LedColors)
        {
            string color = c;
            var img = AddButton(colors, "", () => CircuitActions.SetLedColor(color));
            img.color = LedSwatch(color);
            colorButtons[color] = img;
        }

        // Edición de lo seleccionado
        var edit = AddRow(transform, 58);
        AddButton(edit, "Subir", () => CircuitActions.AdjustSelectedHeight(CircuitActions.HeightStep));
        AddButton(edit, "Bajar", () => CircuitActions.AdjustSelectedHeight(-CircuitActions.HeightStep));
        AddButton(edit, "Plano / Curvo", CircuitActions.ToggleFlatSelected);
        multiButton = AddButton(edit, "Multi", () => CircuitActions.SetMultiSelect(!Selection.multiSelectionEnabled));

        var actions = AddRow(transform, 58);
        AddButton(actions, "Borrar / Cancelar", CircuitActions.DeleteOrCancel).color = DangerColor;
        AddButton(actions, "Deseleccionar", CircuitActions.ClearSelection);
        pathButton = AddButton(actions, "Ruta corriente", CircuitActions.TogglePathView);

        var circuit = AddRow(transform, 50);
        AddButton(circuit, "Recalcular", CircuitActions.RecalculateNow);
        var clear = AddButton(circuit, "Limpiar todo", OnClearPressed);
        clearLabel = clear.GetComponentInChildren<TextMeshProUGUI>();
        pinButton = AddButton(circuit, "Fijar panel", () => { pinned = !pinned; Refresh(); });

        propertiesText = AddText(transform, "", 22, FontStyles.Normal, 112);
        propertiesText.alignment = TextAlignmentOptions.TopLeft;
        warningText = AddText(transform, "", 21, FontStyles.Italic, 52);
        warningText.color = WarningTextColor;

        AddText(transform, "A: herramienta  B: borrar  X: color LED  Y: ruta  Grip: mover", 17, FontStyles.Normal, 24)
            .color = new Color(1f, 1f, 1f, 0.6f);
    }

    // ---------------- CICLO DE VIDA ----------------

    void OnEnable()
    {
        Instance = this;
        CircuitActions.StateChanged += Refresh;
        hasPlacement = false; // recolocar al volver al modo
        Refresh();
    }

    void OnDisable()
    {
        CircuitActions.StateChanged -= Refresh;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        // Valores en vivo (la corriente cambia cada segundo) y avisos.
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            RefreshSelectedProperties();
        }

        if (UIManager.Version != lastUiVersion)
            RefreshTexts();

        if (clearConfirmUntil > 0f && Time.unscaledTime > clearConfirmUntil)
        {
            clearConfirmUntil = 0f;
            if (clearLabel != null) clearLabel.text = "Limpiar todo";
        }
    }

    void LateUpdate()
    {
        UpdatePlacement();
    }

    // ---------------- POSICIÓN ----------------

    void UpdatePlacement()
    {
        var root = CircuitSpace.Root;
        GameManagerCircuitos.FindCamera();
        var head = GameManagerCircuitos.cam != null ? GameManagerCircuitos.cam.transform : null;
        if (root == null || head == null) return;

        if (canvas.worldCamera == null) canvas.worldCamera = GameManagerCircuitos.cam;

        bool needsReposition = !hasPlacement || (!pinned && (head.position - lastAnchorHead).sqrMagnitude > repositionDistance * repositionDistance);
        if (needsReposition)
        {
            Vector3 up = CircuitSpace.Up;
            Vector3 center = root.position;
            Vector3 toPlayer = Vector3.ProjectOnPlane(head.position - center, up);
            if (toPlayer.sqrMagnitude < 1e-4f) toPlayer = -root.forward;
            toPlayer.Normalize();
            Vector3 playerRight = Vector3.Cross(toPlayer, up); // derecha del jugador mirando el circuito

            targetPosition = center + playerRight * sideOffset + toPlayer * towardPlayerOffset + up * heightOffset;
            // Mirando a la cabeza (un canvas en mundo se lee de frente cuando su +Z se aleja del jugador).
            Vector3 look = targetPosition - head.position;
            if (look.sqrMagnitude < 1e-4f) look = -toPlayer;
            targetRotation = Quaternion.LookRotation(look.normalized, up);

            lastAnchorHead = head.position;
            if (!hasPlacement)
            {
                transform.SetPositionAndRotation(targetPosition, targetRotation);
                hasPlacement = true;
            }
        }

        float t = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
        transform.SetPositionAndRotation(
            Vector3.Lerp(transform.position, targetPosition, t),
            Quaternion.Slerp(transform.rotation, targetRotation, t));
    }

    // ---------------- CONTENIDO ----------------

    void OnClearPressed()
    {
        // Doble confirmación: primer toque arma, segundo (en 3 s) borra.
        if (clearConfirmUntil > Time.unscaledTime)
        {
            clearConfirmUntil = 0f;
            if (clearLabel != null) clearLabel.text = "Limpiar todo";
            CircuitActions.ClearCircuit();
            return;
        }
        clearConfirmUntil = Time.unscaledTime + 3f;
        if (clearLabel != null) clearLabel.text = "¿Seguro? Toca otra vez";
    }

    public void Refresh()
    {
        if (statusText == null) return;

        string tool = CircuitActions.CurrentTool switch
        {
            CircuitTool.LED => $"LED {UIManager.ColorName(CircuitActions.CurrentLedColor)}",
            CircuitTool.Resistor => "Resistencia",
            _ => "Cable",
        };
        string state = CircuitActions.IsCreating
            ? "elige el segundo agujero (o B / Borrar para cancelar)"
            : "elige un agujero para empezar";
        statusText.text = $"Herramienta: <b>{tool}</b> — {state}";

        foreach (var pair in toolButtons)
            pair.Value.color = pair.Key == CircuitActions.CurrentTool ? ActiveColor : ButtonColor;

        foreach (var pair in colorButtons)
        {
            var outline = pair.Value.GetComponent<Outline>();
            if (outline != null) outline.enabled = pair.Key == CircuitActions.CurrentLedColor;
        }

        if (multiButton != null) multiButton.color = Selection.multiSelectionEnabled ? ActiveColor : ButtonColor;
        if (pathButton != null) pathButton.color = WireManager.electricityPathView ? ActiveColor : ButtonColor;
        if (pinButton != null) pinButton.color = pinned ? ActiveColor : ButtonColor;

        RefreshTexts();
    }

    void RefreshSelectedProperties()
    {
        if (Selection.oneItemIsSelected && Selection.currentlySelectedItems.Count > 0)
            UIManager.DisplayItemProperties(Selection.currentlySelectedItems[0].item);
        else if (Selection.oneWireIsSelected && Selection.currentlySelectedWires.Count > 0)
            UIManager.DisplayWireProperties(Selection.currentlySelectedWires[0].wire);
    }

    void RefreshTexts()
    {
        lastUiVersion = UIManager.Version;
        if (propertiesText == null) return;

        if (string.IsNullOrEmpty(UIManager.Title))
        {
            propertiesText.text = "<i>Selecciona un cable, LED, resistencia o componente para ver sus valores.</i>";
        }
        else
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>").Append(UIManager.Title).Append("</b>");
            AppendValue(sb, "Voltaje", UIManager.Field.Voltage);
            AppendValue(sb, "Corriente", UIManager.Field.Current);
            AppendValue(sb, "Resistencia", UIManager.Field.Resistance);
            AppendValue(sb, "Caída de voltaje", UIManager.Field.VoltageDrop);
            propertiesText.text = sb.ToString();
        }

        warningText.text = UIManager.WarningText;
    }

    static void AppendValue(System.Text.StringBuilder sb, string label, UIManager.Field field)
    {
        string value = UIManager.GetValue(field);
        if (!string.IsNullOrEmpty(value))
            sb.Append('\n').Append(label).Append(": ").Append(value);
    }

    static Color LedSwatch(string color) => color switch
    {
        "green" => new Color(0.2f, 0.8f, 0.3f),
        "yellow" => new Color(0.95f, 0.85f, 0.2f),
        "blue" => new Color(0.25f, 0.45f, 1f),
        _ => new Color(0.9f, 0.2f, 0.2f),
    };

    // ---------------- HELPERS DE UI ----------------

    static RectTransform AddRow(Transform parent, float height)
    {
        var go = new GameObject("Row", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var layout = go.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = true;
        layout.childForceExpandWidth = true;
        go.AddComponent<LayoutElement>().preferredHeight = height;
        return (RectTransform)go.transform;
    }

    static TextMeshProUGUI AddText(Transform parent, string text, float size, FontStyles style, float height)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        if (height > 0f)
            go.AddComponent<LayoutElement>().preferredHeight = height;
        return tmp;
    }

    static Image AddButton(Transform parent, string label, Action onClick)
    {
        var go = new GameObject("Button", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = ButtonColor;
        var button = go.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());

        var outline = go.AddComponent<Outline>();
        outline.effectColor = Color.white;
        outline.effectDistance = new Vector2(4f, -4f);
        outline.enabled = false;

        if (!string.IsNullOrEmpty(label))
        {
            var text = AddText(go.transform, label, 22, FontStyles.Bold, 0);
            text.alignment = TextAlignmentOptions.Center;
            var rect = (RectTransform)text.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(4, 2);
            rect.offsetMax = new Vector2(-4, -2);
        }

        return image;
    }
}

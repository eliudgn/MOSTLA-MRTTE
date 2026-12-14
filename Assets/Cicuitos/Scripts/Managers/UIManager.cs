using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Propiedades del objeto seleccionado y avisos del circuito.
///
/// Mantiene un "modelo" (título + valores) que se muestra en DOS lugares:
///  - el panel UI Toolkit de pantalla (si existe un UIDocument; útil en el editor/PC),
///  - el panel flotante en mundo para Meta Quest (CircuitPanel), que lee este modelo.
/// Todos los métodos son seguros aunque el UIDocument no exista (en el visor no hay pantalla).
/// </summary>
public class UIManager : MonoBehaviour
{
    public enum Field { Voltage, Current, Resistance, VoltageDrop }

    // ---------- MODELO (lo lee CircuitPanel) ----------
    public static string Title { get; private set; } = "";
    static readonly string[] values = new string[4];
    public static string GetValue(Field field) => values[(int)field];
    public static string WarningText { get; private set; } = "";
    /// <summary>Cambia cada vez que se modifica el modelo (para refrescar sin trabajo extra).</summary>
    public static int Version { get; private set; }

    //inspector panel //NOT USED YET
    public static VisualElement inspectorPanel;

    //notification if an error occurs (singular matrix)
    public static VisualElement warningNotification;
    public static Label warningNotificationText;

    //properties segment
    public static Label propertiesTitle;
    public static TextField voltageField;
    public static TextField currentField;
    public static TextField resistanceField;
    public static TextField voltageDropField;

    //convert comma to dot when assigning values to ui elements
    private static readonly NumberFormatInfo textFormat = new NumberFormatInfo { NumberDecimalSeparator = "." };

    private void OnEnable()
    {
        UIDocument uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null || uiDocument.rootVisualElement == null)
            return; // sin UI de pantalla (Quest): se usa solo el panel flotante

        var root = uiDocument.rootVisualElement;

        inspectorPanel = root.Q<VisualElement>("SidePanel");

        propertiesTitle = root.Q<Label>("propertiesTitle");

        voltageField = root.Q<TextField>("voltageField");
        currentField = root.Q<TextField>("currentField");
        resistanceField = root.Q<TextField>("resistanceField");
        voltageDropField = root.Q<TextField>("voltageDropField");

        warningNotification = root.Q<VisualElement>("WarningNotification");
        warningNotificationText = root.Q<Label>("NotificationText");
    }

    private void OnDisable()
    {
        // No guardar referencias a una UI que ya no existe (static).
        inspectorPanel = null;
        propertiesTitle = null;
        voltageField = currentField = resistanceField = voltageDropField = null;
        warningNotification = null;
        warningNotificationText = null;
    }

    // ---------------- DISPLAY ----------------

    public static void DisplayComponentProperties(GameObject componentObj)
    {
        //this method updates the values of the ui with the properties of a component
        SetAllValuesToDefault();
        SetTitle(componentObj.CompareTag("Battery") ? "Batería" : componentObj.CompareTag("Breadboard") ? "Breadboard" : componentObj.name);
        if (componentObj.CompareTag("Battery") && componentObj.TryGetComponent(out Properties batteryProperties))
            SetValue(Field.Voltage, batteryProperties.voltage);
    }

    public static void DisplayItemProperties(Item item)
    {
        //this method updates the values of the ui with the properties of an item
        if (item == null || item.itemObject == null) return;
        var props = item.itemObject.GetComponent<Properties>();

        SetAllValuesToDefault();
        SetTitle(item.type == "LED" ? $"LED ({ColorName(item.color)})" : "Resistencia");
        SetValue(Field.Current, props.current);

        if (item.type == "LED")
            SetValue(Field.VoltageDrop, props.voltageDrop);
        else if (item.type == "Resistor")
            SetValue(Field.Resistance, props.resistance * 1000);
    }

    public static void DisplayWireProperties(Wire wire)
    {
        //this method updates the values of the ui with the properties of a wire
        if (wire == null || wire.lineObject == null) return;
        SetAllValuesToDefault();
        SetTitle("Cable");
        SetValue(Field.Current, wire.lineObject.GetComponent<Properties>().current);
    }

    public static void DisplayMetalStripProperties(GameObject metalStripObj)
    {
        //this method updates the values of the ui with the properties of a metalstrip
        if (metalStripObj == null) return;
        SetAllValuesToDefault();
        SetTitle("Tira metálica");
        if (metalStripObj.TryGetComponent(out Properties stripProperties))
            SetValue(Field.Voltage, stripProperties.voltage);
    }

    public static string ColorName(string color) => color switch
    {
        "green" => "verde",
        "yellow" => "amarillo",
        "blue" => "azul",
        _ => "rojo",
    };

    // ---------------- MODELO + UI TOOLKIT ----------------

    public static void SetAllValuesToDefault()
    {
        //this method resets the values of the ui
        Title = "";
        for (int i = 0; i < values.Length; i++) values[i] = null;
        Version++;

        SetLabelFieldZero(propertiesTitle);
        SetInputFieldZero(voltageField);
        SetInputFieldZero(currentField);
        SetInputFieldZero(resistanceField);
        SetInputFieldZero(voltageDropField);
    }

    static void SetTitle(string text)
    {
        Title = text;
        Version++;
        SetLabelText(propertiesTitle, text);
    }

    static void SetValue(Field field, double value)
    {
        string unit = field switch
        {
            Field.Voltage => "V",
            Field.VoltageDrop => "V",
            Field.Current => "mA",
            _ => "Ω",
        };
        string text = System.Math.Round(value, 3).ToString(textFormat) + " " + unit;
        values[(int)field] = text;
        Version++;

        TextField uiField = field switch
        {
            Field.Voltage => voltageField,
            Field.Current => currentField,
            Field.Resistance => resistanceField,
            _ => voltageDropField,
        };
        if (uiField == null) return;
        uiField.value = text;
        uiField.EnableInClassList("text-field-input-hide", false);
    }

    public static void SetInputFieldZero(TextField textField)
    {
        //this method resets one value of the ui
        if (textField == null) return; // UI no cargada (p. ej. en el visor)
        textField.value = "";
        textField.EnableInClassList("text-field-input-hide", true);
    }

    public static void SetLabelFieldZero(Label label)
    {
        if (label == null) return;
        label.text = "";
        label.EnableInClassList("label-hide", true);
    }

    public static void SetLabelText(Label label, string text)
    {
        //this method changes the text of a label
        if (label == null) return;
        label.text = text;
        label.EnableInClassList("label-hide", false);
    }

    /// <summary>Compatibilidad con código anterior.</summary>
    public static void SetTextFieldValue(TextField textField, double value)
    {
        if (textField == voltageField) SetValue(Field.Voltage, value);
        else if (textField == currentField) SetValue(Field.Current, value);
        else if (textField == resistanceField) SetValue(Field.Resistance, value);
        else if (textField == voltageDropField) SetValue(Field.VoltageDrop, value);
    }

    // ---------------- AVISOS ----------------

    public static void SendWarningNotification(string message)
    {
        if (WarningText != message)
        {
            WarningText = message;
            Version++;
        }
        if (warningNotificationText != null) warningNotificationText.text = message;
        if (warningNotification != null) warningNotification.style.display = DisplayStyle.Flex;
    }

    public static void StopWarningNotification()
    {
        // Se llama cada segundo desde NodeManager: si la UI no existe, no debe abortar el cálculo.
        if (!string.IsNullOrEmpty(WarningText))
        {
            WarningText = "";
            Version++;
        }
        if (warningNotification == null) return;
        warningNotification.style.display = DisplayStyle.None;
    }
}

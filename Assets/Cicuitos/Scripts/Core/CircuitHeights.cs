/// <summary>
/// TODAS las alturas del circuito en un solo lugar (unidades de circuito = espacio local de Components).
/// Si todo se ve muy bajo o muy alto, cambia <see cref="Multiplier"/> (1 = valores de abajo, 1.5 = 50% más alto).
/// </summary>
public static class CircuitHeights
{
    /// <summary>Multiplicador global de todas las alturas por defecto.</summary>
    public static float Multiplier = 1f;

    // LED: altura del cuerpo sobre los agujeros.
    public static float LedDefault => 1.6f * Multiplier;
    public static float LedMin => 0.5f * Multiplier;
    public static float LedMax => 5f * Multiplier;

    // Resistencia.
    public static float ResistorDefault => 1.2f * Multiplier;
    public static float ResistorMin => 0.4f * Multiplier;
    public static float ResistorMax => 5f * Multiplier;

    // Cable: altura REAL del punto más alto del arco (automática según la longitud).
    public static float WireArcBase => 0.8f * Multiplier;
    public static float WireArcPerUnit => 0.25f * Multiplier;
    public static float WireArcAutoMin => 0.9f * Multiplier;
    public static float WireArcAutoMax => 3f * Multiplier;
    public static float WireArcMin => 0.3f * Multiplier;
    public static float WireArcMax => 5f * Multiplier;

    // Cable plano.
    public static float WireFlat => 0.35f * Multiplier;
}

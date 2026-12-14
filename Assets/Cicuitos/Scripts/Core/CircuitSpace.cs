using UnityEngine;

/// <summary>
/// Espacio de coordenadas del circuito.
///
/// Todo el simulador se diseñó en "unidades de circuito" (la breadboard mide 10 x 0.7 x 5.5).
/// En el MRTT el objeto "Components" está escalado (0.04) y la mesa puede estar a cualquier altura,
/// así que las alturas NO pueden ser valores absolutos de mundo (antes: LED a y=0.15, cable plano
/// a y=1.23, grosor 0.008 m...). Aquí se convierten:
///   - posiciones: mundo <-> local de Components
///   - longitudes: unidades de circuito -> metros (según la escala real de Components)
/// Así el circuito se ve igual sin importar la escala o la posición de la mesa.
/// </summary>
public static class CircuitSpace
{
    /// <summary>Transform "Components" (raíz de todas las piezas del circuito).</summary>
    public static Transform Root => ComponentsManager.components != null ? ComponentsManager.components.transform : null;

    /// <summary>Metros de mundo por cada unidad de circuito (0.04 con la escala actual).</summary>
    public static float UnitToWorld
    {
        get
        {
            var root = Root;
            if (root == null) return 1f;
            Vector3 s = root.lossyScale;
            float scale = (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f;
            return scale > 0f ? scale : 1f;
        }
    }

    public static Vector3 ToLocal(Vector3 worldPoint)
    {
        var root = Root;
        return root != null ? root.InverseTransformPoint(worldPoint) : worldPoint;
    }

    public static Vector3 ToWorld(Vector3 localPoint)
    {
        var root = Root;
        return root != null ? root.TransformPoint(localPoint) : localPoint;
    }

    public static Quaternion ToWorldRotation(Quaternion localRotation)
    {
        var root = Root;
        return root != null ? root.rotation * localRotation : localRotation;
    }

    /// <summary>Dirección "arriba" del circuito en mundo (por si la mesa no está perfectamente horizontal).</summary>
    public static Vector3 Up => Root != null ? Root.up : Vector3.up;

    /// <summary>
    /// Ruta de un objeto relativa a Components, p. ej. "Breadboard (1)/0/#12/#4".
    /// Cada segmento es el nombre del hijo si es único entre sus hermanos, o "#índice" si no.
    /// LEDs, resistencias y cables reciben nombres únicos (con su id de red), así que la ruta no
    /// depende del orden en que se crearon. Se usa para identificar piezas por red.
    /// </summary>
    public static string GetPath(Transform t)
    {
        var root = Root;
        if (t == null || root == null || t == root || !t.IsChildOf(root))
            return null;

        var sb = new System.Text.StringBuilder();
        while (t != null && t != root)
        {
            string segment = IsNameUniqueAmongSiblings(t) ? t.name : "#" + t.GetSiblingIndex();
            sb.Insert(0, sb.Length > 0 ? segment + "/" : segment);
            t = t.parent;
        }
        return sb.ToString();
    }

    public static Transform FromPath(string path)
    {
        var t = Root;
        if (t == null || string.IsNullOrEmpty(path))
            return null;

        foreach (var segment in path.Split('/'))
        {
            if (segment.StartsWith("#"))
            {
                if (!int.TryParse(segment.Substring(1), out int index) || index < 0 || index >= t.childCount)
                    return null;
                t = t.GetChild(index);
            }
            else
            {
                Transform next = null;
                for (int i = 0; i < t.childCount; i++)
                    if (t.GetChild(i).name == segment) { next = t.GetChild(i); break; }
                if (next == null)
                    return null;
                t = next;
            }
        }
        return t;
    }

    static bool IsNameUniqueAmongSiblings(Transform t)
    {
        if (t.name.Contains("/") || t.name.StartsWith("#"))
            return false;

        var parent = t.parent;
        for (int i = 0; i < parent.childCount; i++)
        {
            var sibling = parent.GetChild(i);
            if (sibling != t && sibling.name == t.name)
                return false;
        }
        return true;
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Corrige la "propiedad" de colliders entre interactuables anidados (XR Interaction Toolkit 3.x).
///
/// CAUSA RAÍZ DEL BUG DE "mp":
/// Un XRGrabInteractable (Battery, Breadboard...) con la lista Colliders vacía ejecuta en Awake
/// GetComponentsInChildren&lt;Collider&gt;() y reclama TAMBIÉN los colliders de sus hijos (mn, mp,
/// metales). El XRInteractionManager solo guarda UNA asociación collider → interactuable y gana el
/// primero que se registra (orden de OnEnable, que Unity no garantiza). Cuando gana el padre, el ray
/// golpea el collider de mp, el manager lo traduce a "Battery" (Interaction Layer "Near") y el ray
/// (layer "Ray") lo descarta: mp nunca recibe Hover ni Select.
///
/// REGLA QUE APLICA ESTA CLASE:
/// Cada collider pertenece al interactuable activo MÁS CERCANO subiendo por su jerarquía.
/// - Colliders de mn/mp/metales → su propio XRSimpleInteractable.
/// - Colliders sin interactuable propio (cuerpo, signos +/-, MetalStrip) → siguen siendo del grab
///   padre. Esto es importante: si quedaran sin dueño, el ray los trataría como pared y bloquearían
///   a los terminales que están detrás.
/// </summary>
public static class XRColliderOwnership
{
    static readonly List<Collider> s_Colliders = new List<Collider>();
    static readonly List<Collider> s_ToRemove = new List<Collider>();
    static readonly List<XRBaseInteractable> s_Interactables = new List<XRBaseInteractable>();

    /// <summary>
    /// Garantiza que los colliders de <paramref name="self"/> estén registrados a su nombre.
    /// Si otro interactuable (normalmente el grab padre) se los apropió, se los quita y re-registra
    /// ambos. Es idempotente y barato cuando no hay conflicto.
    /// </summary>
    public static void EnsureOwnColliders(XRBaseInteractable self)
    {
        if (self == null || !self.isActiveAndEnabled)
            return;

        // Si la lista quedó vacía (p. ej. el interactuable se añadió antes que el collider),
        // se llena solo con los colliders que le pertenecen.
        if (self.colliders.Count == 0)
        {
            CollectOwnedColliders(self, self.colliders);
            if (self.colliders.Count > 0)
                Reregister(self);
        }

        var manager = self.interactionManager;
        if (manager == null)
            return;

        var needsReregister = false;
        foreach (var col in self.colliders)
        {
            if (col == null)
                continue;

            if (!manager.TryGetInteractableForCollider(col, out var current))
            {
                needsReregister = true;
                continue;
            }

            if (ReferenceEquals(current, self))
                continue;

            // Otro interactuable tiene este collider: se le quitan todos los que no son suyos.
            if (current is XRBaseInteractable other)
                StripForeignColliders(other);

            needsReregister = true;
        }

        if (needsReregister)
            Reregister(self);
    }

    /// <summary>
    /// Aplica la regla de propiedad a toda una jerarquía. Útil después de instanciar objetos en
    /// ejecución (LED, resistencias, baterías nuevas).
    /// </summary>
    public static void ResolveHierarchy(GameObject root)
    {
        if (root == null)
            return;

        s_Interactables.Clear();
        root.GetComponentsInChildren(false, s_Interactables);

        // Primero los padres sueltan lo que no es suyo, después los hijos reclaman.
        foreach (var interactable in s_Interactables)
            StripForeignColliders(interactable);
        foreach (var interactable in s_Interactables)
            EnsureOwnColliders(interactable);

        s_Interactables.Clear();
    }

    /// <summary>
    /// Quita de <paramref name="owner"/> los colliders que pertenecen a un interactuable hijo.
    /// </summary>
    public static void StripForeignColliders(XRBaseInteractable owner)
    {
        if (owner == null)
            return;

        s_ToRemove.Clear();
        foreach (var col in owner.colliders)
        {
            if (col != null && NearestInteractable(col.transform) != owner)
                s_ToRemove.Add(col);
        }

        if (s_ToRemove.Count == 0)
            return;

        if (owner.isSelected)
        {
            // No se re-registra un objeto que el usuario está sosteniendo; se reintentará luego.
            Debug.LogWarning($"[XRColliderOwnership] '{owner.name}' está seleccionado; se corrige al soltarlo.", owner);
            s_ToRemove.Clear();
            return;
        }

        // El manager asume que la lista no cambia mientras está registrado:
        // des-registrar → modificar → registrar.
        var manager = owner.interactionManager;
        var wasRegistered = manager != null && manager.IsRegistered((IXRInteractable)owner);
        if (wasRegistered)
            manager.UnregisterInteractable((IXRInteractable)owner);

        foreach (var col in s_ToRemove)
            owner.colliders.Remove(col);
        s_ToRemove.Clear();

        if (wasRegistered)
            manager.RegisterInteractable((IXRInteractable)owner);
    }

    /// <summary>Colliders (no trigger) de la jerarquía de <paramref name="owner"/> que le pertenecen.</summary>
    public static void CollectOwnedColliders(XRBaseInteractable owner, List<Collider> results)
    {
        s_Colliders.Clear();
        owner.GetComponentsInChildren(false, s_Colliders);
        foreach (var col in s_Colliders)
        {
            if (col != null && !col.isTrigger && NearestInteractable(col.transform) == owner && !results.Contains(col))
                results.Add(col);
        }
        s_Colliders.Clear();
    }

    /// <summary>Primer XRBaseInteractable habilitado subiendo desde <paramref name="t"/> (incluido).</summary>
    public static XRBaseInteractable NearestInteractable(Transform t)
    {
        while (t != null)
        {
            foreach (var candidate in t.GetComponents<XRBaseInteractable>())
            {
                if (candidate.enabled)
                    return candidate;
            }
            t = t.parent;
        }
        return null;
    }

    /// <summary>
    /// Ejecuta <see cref="EnsureOwnColliders"/> un frame después, cuando todos los objetos de la
    /// escena (o del prefab recién activado) ya hicieron Awake/OnEnable.
    /// </summary>
    public static IEnumerator EnsureOwnCollidersNextFrame(XRBaseInteractable self)
    {
        yield return null;
        EnsureOwnColliders(self);
    }

    static void Reregister(XRBaseInteractable interactable)
    {
        var manager = interactable.interactionManager;
        if (manager == null || !manager.IsRegistered((IXRInteractable)interactable) || interactable.isSelected)
            return;

        manager.UnregisterInteractable((IXRInteractable)interactable);
        manager.RegisterInteractable((IXRInteractable)interactable);
    }
}

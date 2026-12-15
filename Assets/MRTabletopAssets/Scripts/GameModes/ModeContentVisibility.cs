using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Oculta/muestra el contenido de un modo de juego SIN desactivar sus GameObjects.
///
/// POR QUÉ EXISTE (causa raíz del multijugador de los modos):
/// Netcode for GameObjects solo registra ("spawnea") los NetworkObject de escena que están ACTIVOS
/// en el momento en que arranca la sesión (NetworkSpawnManager.ServerSpawnSceneObjectsOnStartSweep
/// y NetworkSceneManager.PopulateScenePlacedObjects usan FindObjectsByType SIN inactivos).
/// Los modos ocultaban su contenido con SetActive(false) desde Start, mucho antes de crear/unirse a
/// la sala, así que el RAM, el esqueleto, el Jenga, el dado y la bolsa NUNCA existían en red:
/// cada jugador veía y movía su propia copia local.
///
/// Este componente mantiene los objetos activos (para que Netcode los registre en todos los
/// jugadores, incluidos los que entran tarde) y "oculta" desactivando solo lo visible/interactuable:
/// Renderers, Canvas, Lights, Colliders y XRBaseInteractables. Los cuerpos dinámicos se congelan con
/// <see cref="ModeRigidbodyGuard"/> para que no caigan mientras sus colliders están apagados.
///
/// Solo se usa cuando el contenido tiene algún NetworkObject; si no, el modo sigue usando
/// SetActive como antes (comportamiento idéntico al original).
/// </summary>
[DisallowMultipleComponent]
public class ModeContentVisibility : MonoBehaviour
{
    const float k_RescanInterval = 0.5f;

    readonly List<Behaviour> m_DisabledBehaviours = new List<Behaviour>();
    readonly List<Renderer> m_DisabledRenderers = new List<Renderer>();
    readonly List<Collider> m_DisabledColliders = new List<Collider>();

    static readonly List<Renderer> s_Renderers = new List<Renderer>();
    static readonly List<Collider> s_Colliders = new List<Collider>();
    static readonly List<Canvas> s_Canvases = new List<Canvas>();
    static readonly List<Light> s_Lights = new List<Light>();
    static readonly List<XRBaseInteractable> s_Interactables = new List<XRBaseInteractable>();
    static readonly List<Rigidbody> s_Bodies = new List<Rigidbody>();

    bool m_Visible = true;
    float m_NextScanTime;

    /// <summary>True si el contenido está visible para el jugador local.</summary>
    public bool isVisible => m_Visible;

    /// <summary>
    /// Prepara el contenido de un modo. Si contiene NetworkObjects lo deja ACTIVO y oculto, y devuelve
    /// el componente. Si no contiene ninguno devuelve null y el modo debe seguir usando SetActive.
    /// Llamar desde Awake del modo (antes de que arranque la red).
    /// </summary>
    public static ModeContentVisibility Setup(GameObject content)
    {
        if (content == null)
            return null;

        if (content.GetComponentInChildren<NetworkObject>(true) == null)
            return null;

        var visibility = content.GetComponent<ModeContentVisibility>();
        if (visibility == null)
            visibility = content.AddComponent<ModeContentVisibility>();

        // Los cuerpos dinámicos se protegen ANTES de activar, para que el guard exista desde el
        // primer FixedUpdate.
        visibility.AddRigidbodyGuards(true);

        if (!content.activeSelf)
            content.SetActive(true);

        visibility.SetVisible(false);
        return visibility;
    }

    /// <summary>Muestra u oculta el contenido usando el componente si existe; si no, SetActive.</summary>
    public static void Apply(GameObject content, ModeContentVisibility visibility, bool visible)
    {
        if (visibility != null)
            visibility.SetVisible(visible);
        else if (content != null)
            content.SetActive(visible);
    }

    /// <summary>True si el contenido está visible (sirve para ambos caminos).</summary>
    public static bool IsShown(GameObject content, ModeContentVisibility visibility)
    {
        if (visibility != null)
            return visibility.isVisible;
        return content != null && content.activeInHierarchy;
    }

    public void SetVisible(bool visible)
    {
        if (visible)
        {
            m_Visible = true;
            Restore();
        }
        else
        {
            m_Visible = false;
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            HideNewComponents();
            m_NextScanTime = Time.unscaledTime + k_RescanInterval;
        }
    }

    void Update()
    {
        // Mientras está oculto se vuelven a revisar los hijos: scripts como GraphManager o MarketUI
        // crean renderers/canvas en ejecución y deben nacer ocultos también.
        if (m_Visible || Time.unscaledTime < m_NextScanTime)
            return;

        m_NextScanTime = Time.unscaledTime + k_RescanInterval;
        HideNewComponents();
    }

    void HideNewComponents()
    {
        AddRigidbodyGuards(false);

        s_Renderers.Clear();
        GetComponentsInChildren(false, s_Renderers);
        foreach (var r in s_Renderers)
        {
            if (r != null && r.enabled)
            {
                r.enabled = false;
                m_DisabledRenderers.Add(r);
            }
        }
        s_Renderers.Clear();

        s_Canvases.Clear();
        GetComponentsInChildren(false, s_Canvases);
        foreach (var c in s_Canvases)
            DisableBehaviour(c);
        s_Canvases.Clear();

        s_Lights.Clear();
        GetComponentsInChildren(false, s_Lights);
        foreach (var l in s_Lights)
            DisableBehaviour(l);
        s_Lights.Clear();

        // Primero los interactuables (al desactivarse sueltan lo que tengan agarrado) y luego los colliders.
        s_Interactables.Clear();
        GetComponentsInChildren(false, s_Interactables);
        foreach (var i in s_Interactables)
            DisableBehaviour(i);
        s_Interactables.Clear();

        s_Colliders.Clear();
        GetComponentsInChildren(false, s_Colliders);
        foreach (var col in s_Colliders)
        {
            if (col != null && col.enabled)
            {
                col.enabled = false;
                m_DisabledColliders.Add(col);
            }
        }
        s_Colliders.Clear();
    }

    void DisableBehaviour(Behaviour behaviour)
    {
        if (behaviour != null && behaviour.enabled)
        {
            behaviour.enabled = false;
            m_DisabledBehaviours.Add(behaviour);
        }
    }

    void Restore()
    {
        // Orden inverso al ocultar: colliders antes que interactuables (XRI registra los colliders
        // al habilitarse el interactuable).
        foreach (var col in m_DisabledColliders)
        {
            if (col != null)
                col.enabled = true;
        }
        m_DisabledColliders.Clear();

        foreach (var b in m_DisabledBehaviours)
        {
            if (b != null)
                b.enabled = true;
        }
        m_DisabledBehaviours.Clear();

        foreach (var r in m_DisabledRenderers)
        {
            if (r != null)
                r.enabled = true;
        }
        m_DisabledRenderers.Clear();
    }

    void AddRigidbodyGuards(bool includeInactive)
    {
        s_Bodies.Clear();
        GetComponentsInChildren(includeInactive, s_Bodies);
        foreach (var body in s_Bodies)
        {
            if (body == null)
                continue;

            var guard = body.GetComponent<ModeRigidbodyGuard>();
            if (guard == null)
            {
                // Los cuerpos kinematic desde el diseño (huesos, envoltorios 3DModel) no lo necesitan.
                if (body.isKinematic)
                    continue;
                guard = body.gameObject.AddComponent<ModeRigidbodyGuard>();
            }
            guard.Bind(this);
        }
        s_Bodies.Clear();
    }
}

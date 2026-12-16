using UnityEngine;
using XRMultiplayer;

/// <summary>
/// Modelo decorativo (RAM) que flota y gira sobre la mesa mientras el jugador todavía NO está en una
/// sala: después de las cartas de bienvenida, al confirmar la mesa y mientras revisa Host / Join.
/// Al entrar a una sala (XRINetworkGameManager.Connected = true) desaparece con una animación suave,
/// y vuelve a aparecer si el jugador sale de la sala.
///
/// Va en un objeto HIJO de la mesa (TableTop). La mesa se activa al terminar las cartas de bienvenida,
/// por eso el modelo no aparece antes. Lo crea el menú "Tools/Estética/Agregar RAM flotante en la mesa".
/// Es solo visual y local: no tiene colliders ni red, no estorba al ray ni a los menús.
/// </summary>
[DisallowMultipleComponent]
public class LobbyFloatingModel : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField, Tooltip("Objeto con el modelo (hijo de este). Se activa/desactiva.")]
    Transform m_Model;

    [SerializeField, Tooltip("Renderer de la superficie de la mesa. Si está vacío se usa la posición de este objeto.")]
    Renderer m_TableSurface;

    [Header("Tamaño y posición")]
    [SerializeField, Tooltip("Tamaño (m) de la dimensión más grande del modelo en el mundo.")]
    float m_TargetSize = 0.25f;

    [SerializeField, Tooltip("Altura (m) del centro del modelo sobre la superficie de la mesa.")]
    float m_HoverHeight = 0.28f;

    [SerializeField, Tooltip("Rotación extra (grados) para orientar el modelo, p. ej. (90,0,0) para pararlo.")]
    Vector3 m_ModelRotationOffset = Vector3.zero;

    [Header("Animación")]
    [SerializeField, Tooltip("Segundos por vuelta completa (360°).")]
    float m_SecondsPerTurn = 12f;

    [SerializeField, Tooltip("Subida y bajada (m) del efecto flotante.")]
    float m_BobAmplitude = 0.015f;

    [SerializeField, Tooltip("Segundos por ciclo de subida y bajada.")]
    float m_BobPeriod = 3.5f;

    [SerializeField, Tooltip("Inclinación leve (grados) que se balancea junto con la flotación.")]
    float m_TiltDegrees = 4f;

    [SerializeField, Tooltip("Segundos de la animación de aparecer / desaparecer.")]
    float m_AppearDuration = 0.4f;

    Vector3 m_FittedScale = Vector3.one;
    Quaternion m_BaseRotation = Quaternion.identity; // orientación original del FBX
    Vector3 m_CenterOffsetLocal; // centro de los renderers respecto al pivote del modelo (espacio local)
    float m_Angle;
    float m_Appear;    // 0 = oculto, 1 = visible
    bool m_WantVisible = true;
    bool m_Subscribed;

    void Awake()
    {
        if (m_Model == null && transform.childCount > 0)
            m_Model = transform.GetChild(0);

        if (m_Model == null)
        {
            enabled = false;
            return;
        }

        // Solo decorativo: sin colliders para no bloquear el ray ni los botones de la mesa.
        foreach (var col in m_Model.GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        m_BaseRotation = m_Model.localRotation;
        FitModel();
    }

    void OnEnable()
    {
        if (!m_Subscribed)
        {
            XRINetworkGameManager.Connected.Subscribe(OnConnectedChanged);
            m_Subscribed = true;
        }
        m_WantVisible = !XRINetworkGameManager.Connected.Value;
        m_Appear = 0f; // aparece con animación cada vez que se muestra la mesa
        ApplyAppear();
    }

    void OnDisable()
    {
        if (m_Subscribed)
        {
            XRINetworkGameManager.Connected.Unsubscribe(OnConnectedChanged);
            m_Subscribed = false;
        }
    }

    void OnConnectedChanged(bool connected)
    {
        m_WantVisible = !connected;
    }

    /// <summary>Escala el modelo para que su dimensión mayor mida m_TargetSize en el mundo.</summary>
    void FitModel()
    {
        var renderers = m_Model.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return;

        var bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        var largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (largest > 1e-5f)
        {
            var factor = m_TargetSize / largest;
            m_FittedScale = m_Model.localScale * factor;
            // Centro de los renderers en coordenadas locales del modelo (sirve después de escalar).
            m_CenterOffsetLocal = m_Model.InverseTransformPoint(bounds.center);
        }
        else
        {
            m_FittedScale = m_Model.localScale;
        }
    }

    void LateUpdate()
    {
        var dt = Time.deltaTime;

        // Aparecer / desaparecer suave (escala).
        var speed = m_AppearDuration > 0.01f ? dt / m_AppearDuration : 1f;
        m_Appear = Mathf.MoveTowards(m_Appear, m_WantVisible ? 1f : 0f, speed);
        ApplyAppear();
        if (m_Appear <= 0f)
            return;

        // Giro 360° continuo y flotación leve.
        if (m_SecondsPerTurn > 0.01f)
            m_Angle = Mathf.Repeat(m_Angle + 360f * dt / m_SecondsPerTurn, 360f);

        var t = Time.time;
        var phase = m_BobPeriod > 0.01f ? t * Mathf.PI * 2f / m_BobPeriod : 0f;
        var bob = Mathf.Sin(phase) * m_BobAmplitude;
        var tilt = Mathf.Sin(phase * 0.5f) * m_TiltDegrees;

        // Centro de la superficie de la mesa (o este objeto si no hay referencia).
        Vector3 anchor;
        if (m_TableSurface != null)
        {
            var b = m_TableSurface.bounds;
            anchor = new Vector3(b.center.x, b.max.y, b.center.z);
        }
        else
        {
            anchor = transform.position;
        }

        var rotation = Quaternion.Euler(0f, m_Angle, 0f) * Quaternion.Euler(tilt, 0f, 0f);
        m_Model.rotation = rotation * Quaternion.Euler(m_ModelRotationOffset) * m_BaseRotation;

        // Se coloca el CENTRO visual del modelo (no su pivote) sobre la mesa, así gira sobre sí mismo.
        var centerWorldOffset = m_Model.TransformVector(m_CenterOffsetLocal);
        m_Model.position = anchor + Vector3.up * (m_HoverHeight + bob) - centerWorldOffset;
    }

    void ApplyAppear()
    {
        if (m_Model == null)
            return;

        var visible = m_Appear > 0f;
        if (m_Model.gameObject.activeSelf != visible)
            m_Model.gameObject.SetActive(visible);

        // Curva suave (ease out) para que "brote" en lugar de aparecer de golpe.
        var e = 1f - (1f - m_Appear) * (1f - m_Appear);
        m_Model.localScale = m_FittedScale * Mathf.Max(e, 0.0001f);
    }
}

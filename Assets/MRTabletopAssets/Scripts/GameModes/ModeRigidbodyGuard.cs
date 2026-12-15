using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Mantiene coherente el estado kinematic de una pieza dinámica (bloque de Jenga, dado...) en
/// multijugador. La añade <see cref="ModeContentVisibility"/> en ejecución; no hace falta ponerla a mano.
///
/// Reglas:
///  - Modo oculto → la pieza se congela (kinematic) para que no caiga con los colliders apagados.
///  - Pieza de red cuyo dueño es OTRO jugador → kinematic: la mueve su NetworkTransform. Si se
///    dejara dinámica, la gravedad local pelearía con las posiciones de red (temblor / piezas que se
///    hunden en la mesa en los demás visores).
///  - En cuanto el jugador local es el dueño (y no la tiene agarrada) recupera la física normal.
/// Mientras la pieza está agarrada localmente no se toca: XR Interaction Toolkit y
/// NetworkPhysicsInteractable controlan el Rigidbody en ese momento. Tras soltarla hay un margen de
/// <see cref="k_ReleaseGrace"/> s para que llegue la propiedad pedida al agarrar y el lanzamiento
/// no se pierda.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public class ModeRigidbodyGuard : MonoBehaviour
{
    Rigidbody m_Body;
    NetworkObject m_NetworkObject;
    XRBaseInteractable m_Interactable;
    ModeContentVisibility m_Visibility;
    bool m_Forced;
    float m_GraceUntil;

    const float k_ReleaseGrace = 1f;

    public void Bind(ModeContentVisibility visibility)
    {
        m_Visibility = visibility;
        Apply();
    }

    void Awake()
    {
        m_Body = GetComponent<Rigidbody>();
        m_NetworkObject = GetComponent<NetworkObject>();
        m_Interactable = GetComponent<XRBaseInteractable>();
    }

    void OnEnable()
    {
        if (m_Interactable != null)
            m_Interactable.selectExited.AddListener(OnReleased);
    }

    void OnDisable()
    {
        if (m_Interactable != null)
            m_Interactable.selectExited.RemoveListener(OnReleased);
    }

    void OnReleased(SelectExitEventArgs args)
    {
        m_GraceUntil = Time.time + k_ReleaseGrace;
    }

    void FixedUpdate()
    {
        Apply();
    }

    void Apply()
    {
        if (m_Body == null)
        {
            m_Body = GetComponent<Rigidbody>();
            if (m_Body == null)
                return;
        }

        var selected = m_Interactable != null && m_Interactable.isSelected;
        var hidden = m_Visibility != null && !m_Visibility.isVisible;
        var remote = m_NetworkObject != null && m_NetworkObject.IsSpawned && !m_NetworkObject.IsOwner
            && Time.time >= m_GraceUntil;

        if (hidden || (remote && !selected))
        {
            if (!m_Body.isKinematic)
            {
                m_Body.linearVelocity = Vector3.zero;
                m_Body.angularVelocity = Vector3.zero;
                m_Body.isKinematic = true;
                m_Forced = true;
            }
        }
        else if (m_Forced && !selected)
        {
            m_Forced = false;
            m_Body.isKinematic = false;
        }
    }
}

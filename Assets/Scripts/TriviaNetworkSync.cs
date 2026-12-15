using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Sincroniza la trivia de Humanidades entre todos los jugadores (1 a 4).
///
/// Va en el objeto del DADO (que ya tiene NetworkObject). Lo añade el menú
/// "Tools/Multijugador/Configurar modos para multijugador".
///
/// Flujo:
///  1. Quien lanza el dado es su dueño (NetworkPhysicsInteractable pide la propiedad al agarrarlo);
///     solo él detecta en qué cara cayó y elige la pregunta.
///  2. La pregunta (categoría + índice), la respuesta elegida y el cierre del panel se guardan en
///     UNA NetworkVariable del servidor → todos ven exactamente lo mismo, también quien entra tarde.
///  3. La primera respuesta que llega es la que cuenta para todos (no hay respuestas distintas por visor).
///  4. Lanzar con el ratón o reiniciar el dado desde un visor que no es el dueño se reenvía al dueño.
/// Sin red (o antes de conectarse) todo sigue funcionando en local como antes.
/// </summary>
[DisallowMultipleComponent]
public class TriviaNetworkSync : NetworkBehaviour
{
    [SerializeField] TriviaManager m_Trivia;
    [SerializeField] TriviaUI m_UI;
    [SerializeField] DiceController m_Dice;

    // Estado empaquetado: bit0 abierto | bits1-2 categoría | bits3-10 pregunta | bits11-14 respuesta+1 | bits15-30 serie
    readonly NetworkVariable<int> m_State = new NetworkVariable<int>(0);

    int m_LastShownSerial = -1;

    // Delegados cacheados para poder quitarlos después comparando por igualdad.
    System.Func<int, int, bool> m_QuestionRoute;
    System.Func<int, bool> m_AnswerRoute;
    System.Func<bool> m_CloseRoute;
    System.Func<Vector3, Vector3, bool> m_ThrowRoute;
    System.Func<Vector3, Quaternion, bool> m_ResetRoute;

    protected override void OnNetworkPreSpawn(ref NetworkManager networkManager)
    {
        // Mismo workaround que los modos de la plantilla para NetworkVariables en objetos de escena
        // cuando se inicia/termina sesión sin recargar la escena.
        m_State.Initialize(this);
        base.OnNetworkPreSpawn(ref networkManager);
    }

    void Awake()
    {
        m_QuestionRoute = RouteQuestion;
        m_AnswerRoute = RouteAnswer;
        m_CloseRoute = RouteClose;
        m_ThrowRoute = RouteThrow;
        m_ResetRoute = RouteReset;
        FindReferences();
    }

    void FindReferences()
    {
        if (m_Dice == null)
            m_Dice = GetComponent<DiceController>();
        if (m_Trivia == null)
            m_Trivia = FindInMode<TriviaManager>();
        if (m_UI == null)
            m_UI = FindInMode<TriviaUI>();
    }

    T FindInMode<T>() where T : Component
    {
        // Busca subiendo por la jerarquía para quedarse dentro del mismo modo de juego.
        for (var t = transform.parent; t != null; t = t.parent)
        {
            var found = t.GetComponentInChildren<T>(true);
            if (found != null)
                return found;
        }
        return null;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        FindReferences();

        if (m_Trivia != null) m_Trivia.QuestionRouter = m_QuestionRoute;
        if (m_UI != null)
        {
            m_UI.AnswerRouter = m_AnswerRoute;
            m_UI.CloseRouter = m_CloseRoute;
        }
        if (m_Dice != null)
        {
            m_Dice.RemoteThrowHandler = m_ThrowRoute;
            m_Dice.RemoteResetHandler = m_ResetRoute;
        }

        m_State.OnValueChanged += OnStateChanged;
        ApplyState(m_State.Value);
    }

    public override void OnNetworkDespawn()
    {
        m_State.OnValueChanged -= OnStateChanged;

        // Al salir de la sala todo vuelve a ser local.
        if (m_Trivia != null && m_Trivia.QuestionRouter == m_QuestionRoute) m_Trivia.QuestionRouter = null;
        if (m_UI != null)
        {
            if (m_UI.AnswerRouter == m_AnswerRoute) m_UI.AnswerRouter = null;
            if (m_UI.CloseRouter == m_CloseRoute) m_UI.CloseRouter = null;
        }
        if (m_Dice != null)
        {
            if (m_Dice.RemoteThrowHandler == m_ThrowRoute) m_Dice.RemoteThrowHandler = null;
            if (m_Dice.RemoteResetHandler == m_ResetRoute) m_Dice.RemoteResetHandler = null;
        }

        m_LastShownSerial = -1;
        base.OnNetworkDespawn();
    }

    // ---------- Rutas locales → red ----------

    bool RouteQuestion(int category, int index)
    {
        if (!IsSpawned) return false;
        ShowQuestionRpc(category, index);
        return true;
    }

    bool RouteAnswer(int answer)
    {
        if (!IsSpawned) return false;
        AnswerRpc(answer);
        return true;
    }

    bool RouteClose()
    {
        if (!IsSpawned) return false;
        CloseRpc();
        return true;
    }

    bool RouteThrow(Vector3 direction, Vector3 torque)
    {
        if (!IsSpawned || IsOwner) return false;
        ThrowRpc(direction, torque);
        return true;
    }

    bool RouteReset(Vector3 position, Quaternion rotation)
    {
        if (!IsSpawned || IsOwner) return false;
        ResetRpc(position, rotation);
        return true;
    }

    // ---------- RPCs ----------

    [Rpc(SendTo.Server)]
    void ShowQuestionRpc(int category, int index)
    {
        Unpack(m_State.Value, out _, out _, out _, out _, out int serial);
        m_State.Value = Pack(true, category, index, -1, serial + 1);
    }

    [Rpc(SendTo.Server)]
    void AnswerRpc(int answer)
    {
        Unpack(m_State.Value, out bool open, out int category, out int index, out int current, out int serial);
        if (!open || current >= 0) return; // la primera respuesta es la que cuenta
        m_State.Value = Pack(true, category, index, answer, serial);
    }

    [Rpc(SendTo.Server)]
    void CloseRpc()
    {
        Unpack(m_State.Value, out bool open, out int category, out int index, out int answer, out int serial);
        if (!open) return;
        m_State.Value = Pack(false, category, index, answer, serial);
    }

    [Rpc(SendTo.Owner)]
    void ThrowRpc(Vector3 direction, Vector3 torque)
    {
        if (m_Dice != null) m_Dice.ThrowDice(direction, torque);
    }

    [Rpc(SendTo.Owner)]
    void ResetRpc(Vector3 position, Quaternion rotation)
    {
        if (m_Dice != null) m_Dice.ResetDiceAt(position, rotation);
    }

    // ---------- Aplicar estado ----------

    void OnStateChanged(int previous, int current)
    {
        ApplyState(current);
    }

    void ApplyState(int state)
    {
        Unpack(state, out bool open, out int category, out int index, out int answer, out int serial);

        if (serial == 0)
            return; // todavía no se ha jugado ninguna pregunta en esta sesión

        if (!open)
        {
            if (m_UI != null) m_UI.ApplyClose();
            m_LastShownSerial = serial;
            return;
        }

        if (serial != m_LastShownSerial)
        {
            m_LastShownSerial = serial;
            if (m_Trivia != null) m_Trivia.ShowQuestion(category, index);
        }

        if (answer >= 0 && m_UI != null)
            m_UI.ApplyAnswer(answer);
    }

    static int Pack(bool open, int category, int index, int answer, int serial)
    {
        return (open ? 1 : 0)
            | ((category & 0x3) << 1)
            | ((index & 0xFF) << 3)
            | (((answer + 1) & 0xF) << 11)
            | ((serial & 0xFFFF) << 15);
    }

    static void Unpack(int state, out bool open, out int category, out int index, out int answer, out int serial)
    {
        open = (state & 1) != 0;
        category = (state >> 1) & 0x3;
        index = (state >> 3) & 0xFF;
        answer = ((state >> 11) & 0xF) - 1;
        serial = (state >> 15) & 0xFFFF;
    }
}

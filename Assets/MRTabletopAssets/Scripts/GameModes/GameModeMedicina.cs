using UnityEngine;
using Unity.Netcode;
using XRMultiplayer;
using UnityEngine.XR.Templates.MRTTabletopAssets; // 👈 esta es la importante

public class GameModeMedicina : MonoBehaviour, IGameMode

{
    public int gameModeID => m_GameModeID;

    [SerializeField] int m_GameModeID = 5;
    [SerializeField] GameObject modelToView;

    // Multijugador: si el contenido tiene NetworkObjects se oculta sin desactivarlo (ver
    // ModeContentVisibility); si no, se sigue usando SetActive como antes.
    ModeContentVisibility m_Visibility;
    bool m_VisibilityReady;

    void Awake()
    {
        EnsureVisibility();
    }

    void EnsureVisibility()
    {
        if (m_VisibilityReady) return;
        m_VisibilityReady = true;
        m_Visibility = ModeContentVisibility.Setup(modelToView);
    }

    private void Start()
    {
        HideGameMode();
    }

    public void HideGameMode()
    {
        EnsureVisibility();
        ModeContentVisibility.Apply(modelToView, m_Visibility, false);
    }

    public void OnGameModeEnd()
    {
    }

    public void OnGameModeStart()
    {
        ShowGameMode();
    }

    public void ShowGameMode()
    {
        EnsureVisibility();
        ModeContentVisibility.Apply(modelToView, m_Visibility, true);
    }
}

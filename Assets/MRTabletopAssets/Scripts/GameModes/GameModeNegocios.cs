using UnityEngine;
using Unity.Netcode;
using XRMultiplayer;
using UnityEngine.XR.Templates.MRTTabletopAssets; // 👈 esta es la importante

public class GameModeNegocios : MonoBehaviour, IGameMode

{
    public int gameModeID => m_GameModeID;

    [SerializeField] int m_GameModeID = 1;
    [SerializeField] GameObject modelToView;

    private void Start()
    {
        HideGameMode();
    }

    public void HideGameMode()
    {
        modelToView.SetActive(false);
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
        modelToView.SetActive(true);
    }
}

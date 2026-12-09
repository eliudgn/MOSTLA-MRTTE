using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DiceController diceController;
    [SerializeField] private TriviaManager triviaManager;

    void Start()
    {
        if (diceController == null)
        {
            Debug.LogError("GameManager: DiceController is not assigned!");
            return;
        }

        if (triviaManager == null)
        {
            Debug.LogError("GameManager: TriviaManager is not assigned!");
            return;
        }

        diceController.OnDiceLanded += triviaManager.OnDiceRolled;
        Debug.Log("GameManager: Successfully connected DiceController to TriviaManager!");
    }

    void OnDestroy()
    {
        if (diceController != null && triviaManager != null)
        {
            diceController.OnDiceLanded -= triviaManager.OnDiceRolled;
        }
    }

    public void ResetGame()
    {
        if (diceController != null)
        {
            diceController.ResetDice();
        }
    }
}

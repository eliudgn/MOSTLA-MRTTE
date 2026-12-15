using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TriviaUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject questionPanel;
    [SerializeField] private TextMeshProUGUI categoryText;
    [SerializeField] private TextMeshProUGUI questionText;
    [SerializeField] private Button[] answerButtons;
    [SerializeField] private TextMeshProUGUI feedbackText;
    [SerializeField] private Button closeButton;

    [Header("References")]
    [SerializeField] private TriviaManager triviaManager;
    [SerializeField] private DiceController diceController;

    private TriviaQuestion currentQuestion;

    /// <summary>
    /// Multijugador (los asigna TriviaNetworkSync): si devuelven true la respuesta / el cierre se
    /// envían por red y TODOS los jugadores lo aplican con <see cref="ApplyAnswer"/> / <see cref="ApplyClose"/>.
    /// </summary>
    public System.Func<int, bool> AnswerRouter;
    public System.Func<bool> CloseRouter;

    void Start()
    {
        // Validation
        if (questionPanel == null)
        {
            Debug.LogError("TriviaUI: QuestionPanel is not assigned!");
            return;
        }

        if (triviaManager == null)
        {
            Debug.LogError("TriviaUI: TriviaManager is not assigned!");
            return;
        }

        if (answerButtons == null || answerButtons.Length == 0)
        {
            Debug.LogError("TriviaUI: Answer buttons are not assigned!");
            return;
        }

        triviaManager.OnQuestionSelected += DisplayQuestion;
        questionPanel.SetActive(false);

        // Setup answer buttons
        for (int i = 0; i < answerButtons.Length; i++)
        {
            int index = i; // Capture for lambda
            if (answerButtons[i] != null)
            {
                answerButtons[i].onClick.AddListener(() => OnAnswerSelected(index));
            }
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(ClosePanel);
        }

        Debug.Log("TriviaUI initialized successfully!");
    }

    void DisplayQuestion(TriviaQuestion question)
    {
        if (question == null)
        {
            Debug.Log("SE INTENTA MOSTRAR PREGUNTA");

            Debug.LogError("TriviaUI: Received null question!");
            return;
        }

        Debug.Log($"TriviaUI: Displaying question - {question.category}: {question.question}");

        currentQuestion = question;
        questionPanel.SetActive(true);

        if (categoryText != null)
            categoryText.text = "Categoría: " + question.category;

        if (questionText != null)
            questionText.text = question.question;

        if (feedbackText != null)
            feedbackText.text = "";

        // Set answer button texts
        for (int i = 0; i < answerButtons.Length && i < question.answers.Length; i++)
        {
            if (answerButtons[i] != null)
            {
                TextMeshProUGUI buttonText = answerButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (buttonText != null)
                    buttonText.text = question.answers[i];

                answerButtons[i].interactable = true;
                answerButtons[i].gameObject.SetActive(true);
            }
        }

        // Hide unused buttons
        for (int i = question.answers.Length; i < answerButtons.Length; i++)
        {
            if (answerButtons[i] != null)
                answerButtons[i].gameObject.SetActive(false);
        }
    }

    void OnAnswerSelected(int answerIndex)
    {
        if (currentQuestion == null) return;

        if (AnswerRouter != null && AnswerRouter(answerIndex))
            return;

        ApplyAnswer(answerIndex);
    }

    /// <summary>Muestra el resultado de la respuesta elegida (local o recibida por red).</summary>
    public void ApplyAnswer(int answerIndex)
    {
        if (currentQuestion == null || answerIndex < 0 || answerIndex >= currentQuestion.answers.Length) return;

        // Disable all buttons
        foreach (var button in answerButtons)
        {
            if (button != null)
                button.interactable = false;
        }

        if (feedbackText == null) return;

        // Check answer
        if (answerIndex == currentQuestion.correctAnswerIndex)
        {
            feedbackText.text = "¡Correcto!";
            feedbackText.color = Color.green;
        }
        else
        {
            feedbackText.text = "Incorrecto. La respuesta correcta es: " +
                currentQuestion.answers[currentQuestion.correctAnswerIndex];
            feedbackText.color = Color.red;
        }
    }

    void ClosePanel()
    {
        if (CloseRouter != null && CloseRouter())
            return;

        ApplyClose();
    }

    /// <summary>Cierra el panel (local o recibido por red).</summary>
    public void ApplyClose()
    {
        if (questionPanel != null)
            questionPanel.SetActive(false);
        currentQuestion = null;
    }
}

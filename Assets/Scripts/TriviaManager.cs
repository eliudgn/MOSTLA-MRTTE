using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class TriviaQuestion
{
    public string category;
    public string question;
    public string[] answers;
    public int correctAnswerIndex;
}

public class TriviaManager : MonoBehaviour
{
    [Header("Question Categories")]
    private List<TriviaQuestion> historyQuestions;
    private List<TriviaQuestion> artQuestions;
    private List<TriviaQuestion> scienceQuestions;

    public System.Action<TriviaQuestion> OnQuestionSelected;

    /// <summary>
    /// Multijugador: si está asignado (lo hace TriviaNetworkSync) la pregunta elegida se envía por red
    /// en lugar de mostrarse solo en este visor; todos la reciben con <see cref="ShowQuestion"/>.
    /// Debe devolver true si se encargó de la pregunta.
    /// </summary>
    public System.Func<int, int, bool> QuestionRouter;

    void Awake()
    {
        InitializeQuestions();
    }

    void InitializeQuestions()
    {
        // Historia
        historyQuestions = new List<TriviaQuestion>
        {
            new TriviaQuestion
            {
                category = "Historia",
                question = "¿En qué año llegó Cristóbal Colón a América?",
                answers = new string[] { "1492", "1500", "1482", "1510" },
                correctAnswerIndex = 0
            },
            new TriviaQuestion
            {
                category = "Historia",
                question = "¿Quién fue el primer presidente de México?",
                answers = new string[] { "Benito Juárez", "Guadalupe Victoria", "Porfirio Díaz", "Miguel Hidalgo" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Historia",
                question = "¿En qué siglo cayó el Imperio Romano de Occidente?",
                answers = new string[] { "Siglo III", "Siglo V", "Siglo VII", "Siglo X" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Historia",
                question = "¿Qué civilización construyó Machu Picchu?",
                answers = new string[] { "Aztecas", "Mayas", "Incas", "Olmecas" },
                correctAnswerIndex = 2
            }
        };

        // Arte
        artQuestions = new List<TriviaQuestion>
        {
            new TriviaQuestion
            {
                category = "Arte",
                question = "¿Quién pintó La Mona Lisa?",
                answers = new string[] { "Pablo Picasso", "Leonardo da Vinci", "Vincent van Gogh", "Miguel Ángel" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Arte",
                question = "¿Qué artista mexicano es conocido por sus murales?",
                answers = new string[] { "Frida Kahlo", "Diego Rivera", "Rufino Tamayo", "José Clemente Orozco" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Arte",
                question = "¿Cuál es el museo de arte más grande del mundo?",
                answers = new string[] { "El Prado", "El Louvre", "El British Museum", "El MoMA" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Arte",
                question = "¿Qué movimiento artístico fundó Pablo Picasso?",
                answers = new string[] { "Surrealismo", "Impresionismo", "Cubismo", "Expresionismo" },
                correctAnswerIndex = 2
            }
        };

        // Ciencia
        scienceQuestions = new List<TriviaQuestion>
        {
            new TriviaQuestion
            {
                category = "Ciencia",
                question = "¿Cuál es el planeta más grande del sistema solar?",
                answers = new string[] { "Saturno", "Neptuno", "Júpiter", "Urano" },
                correctAnswerIndex = 2
            },
            new TriviaQuestion
            {
                category = "Ciencia",
                question = "¿Qué elemento químico tiene el símbolo 'Au'?",
                answers = new string[] { "Plata", "Oro", "Aluminio", "Argón" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Ciencia",
                question = "¿Cuántos huesos tiene el cuerpo humano adulto?",
                answers = new string[] { "186", "206", "226", "246" },
                correctAnswerIndex = 1
            },
            new TriviaQuestion
            {
                category = "Ciencia",
                question = "¿A qué velocidad viaja la luz?",
                answers = new string[] { "300,000 km/s", "150,000 km/s", "500,000 km/s", "100,000 km/s" },
                correctAnswerIndex = 0
            }
        };
    }

    public void OnDiceRolled(int diceValue)
    {
        Debug.Log($"TriviaManager: Dice rolled with value {diceValue}");

        if (!PickQuestion(diceValue, out int category, out int index))
        {
            Debug.LogError($"TriviaManager: No question found for dice value {diceValue}");
            return;
        }

        if (QuestionRouter != null && QuestionRouter(category, index))
            return;

        ShowQuestion(category, index);
    }

    /// <summary>Muestra (vía OnQuestionSelected) la pregunta indicada. La usa también la red.</summary>
    public void ShowQuestion(int category, int index)
    {
        TriviaQuestion question = GetQuestion(category, index);
        if (question != null)
        {
            Debug.Log($"TriviaManager: Selected question from {question.category}");
            OnQuestionSelected?.Invoke(question);
        }
    }

    public TriviaQuestion GetQuestion(int category, int index)
    {
        List<TriviaQuestion> list = GetCategory(category);
        if (list == null || index < 0 || index >= list.Count)
            return null;
        return list[index];
    }

    // Distribute dice values among categories
    // 1-2: History, 3-4: Art, 5-6: Science
    bool PickQuestion(int value, out int category, out int index)
    {
        category = value <= 2 ? 0 : (value <= 4 ? 1 : 2);
        List<TriviaQuestion> selectedCategory = GetCategory(category);

        if (selectedCategory != null && selectedCategory.Count > 0)
        {
            index = Random.Range(0, selectedCategory.Count);
            return true;
        }

        index = -1;
        return false;
    }

    List<TriviaQuestion> GetCategory(int category)
    {
        if (historyQuestions == null)
            InitializeQuestions();

        switch (category)
        {
            case 0: return historyQuestions;
            case 1: return artQuestions;
            case 2: return scienceQuestions;
            default: return null;
        }
    }
}

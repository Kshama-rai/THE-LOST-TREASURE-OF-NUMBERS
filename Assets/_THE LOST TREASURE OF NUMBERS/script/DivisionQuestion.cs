using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Playables;

public class DivisionQuestion : MonoBehaviour
{
    [Header("Answer Panels")]
    public Image option1; // 5
    public Image option2; // 7
    public Image option3; // 10

    [Header("Correct Answer")]
    [Tooltip("0 = Option 1, 1 = Option 2, 2 = Option 3")]
    public int correctAnswer = 1;

    [Header("Answer Colors")]
    public Color wrongColor = Color.red;
    public Color correctColor = Color.green;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip wrongAudio;
    public AudioClip correctAudio;
    [SerializeField, Range(0f, 1f)]
    private float correctAnswerVolume = 1f;
    [SerializeField, Range(0f, 1f)]
    private float wrongAnswerVolume = 1f;

    [Header("Timeline")]
    public PlayableDirector nextTimeline;

    private Color original1;
    private Color original2;
    private Color original3;

    private bool answered = false;

    private void Awake()
    {
        if (option1 != null)
            original1 = option1.color;

        if (option2 != null)
            original2 = option2.color;

        if (option3 != null)
            original3 = option3.color;
    }

    // =====================================================
    // CALL THIS FROM TIMELINE
    // =====================================================

    public void StartQuestion()
    {
        answered = false;

        ResetColors();

        Debug.Log("Division Question Started");
    }

    // =====================================================
    // CALL FROM OPTION 1 PANEL
    // =====================================================

    public void SelectOption1()
    {
        CheckAnswer(0);
    }

    // =====================================================
    // CALL FROM OPTION 2 PANEL
    // =====================================================

    public void SelectOption2()
    {
        CheckAnswer(1);
    }

    // =====================================================
    // CALL FROM OPTION 3 PANEL
    // =====================================================

    public void SelectOption3()
    {
        CheckAnswer(2);
    }

    // =====================================================
    // CHECK ANSWER
    // =====================================================

    private void CheckAnswer(int selectedAnswer)
    {
        if (answered)
            return;

        // WRONG
        if (selectedAnswer != correctAnswer)
        {
            SetColor(selectedAnswer, wrongColor);

            if (audioSource != null && wrongAudio != null)
                audioSource.PlayOneShot(wrongAudio, wrongAnswerVolume);

            Debug.Log("Wrong Answer");

            return;
        }

        // CORRECT
        answered = true;

        SetColor(selectedAnswer, correctColor);

        if (audioSource != null && correctAudio != null)
            audioSource.PlayOneShot(correctAudio, correctAnswerVolume);

        Debug.Log("Correct Answer");

        // Play next Timeline
        if (nextTimeline != null)
            nextTimeline.Play();
    }

    // =====================================================
    // CHANGE PANEL COLOR
    // =====================================================

    private void SetColor(int index, Color color)
    {
        if (index == 0 && option1 != null)
            option1.color = color;

        if (index == 1 && option2 != null)
            option2.color = color;

        if (index == 2 && option3 != null)
            option3.color = color;
    }

    // =====================================================
    // RESET
    // =====================================================

    private void ResetColors()
    {
        if (option1 != null)
            option1.color = original1;

        if (option2 != null)
            option2.color = original2;

        if (option3 != null)
            option3.color = original3;
    }
}
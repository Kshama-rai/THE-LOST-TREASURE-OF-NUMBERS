using System.Collections;
using UnityEngine;

public class BoardBallAppear : MonoBehaviour
{
    [SerializeField] private PuzzleAppearAudio appearAudio;

    [Header("Board Object")]
    public GameObject board;

    [Header("Ball Objects - In Order")]
    public GameObject[] balls;

    [Header("Animation Settings")]
    public float boardAppearDuration = 1f;
    public float delayAfterBoard = 0.5f;
    public float ballAppearDuration = 0.4f;
    public float delayBetweenBalls = 0.2f;

    [Header("Activation")]
    public bool playOnStart = false;

    private Vector3 boardScale;
    private Vector3[] ballScales;
    private Coroutine animationRoutine;

    void Awake()
    {
        if (board != null)
            boardScale = board.transform.localScale;

        ballScales = new Vector3[balls.Length];

        for (int i = 0; i < balls.Length; i++)
        {
            if (balls[i] != null)
                ballScales[i] = balls[i].transform.localScale;
        }

        ResetObjects();
    }

    void Start()
    {
        if (playOnStart)
            StartAppearance();
    }

    public void StartAppearance()
    {
        if (animationRoutine != null)
            StopCoroutine(animationRoutine);

        ResetObjects();

        animationRoutine = StartCoroutine(AppearSequence());
    }

    IEnumerator AppearSequence()
    {
        // Board appears slowly.
        if (board != null)
        {
            yield return StartCoroutine(
                ScaleAppear(
                    board,
                    boardScale,
                    boardAppearDuration
                )
            );
        }

        yield return new WaitForSeconds(delayAfterBoard);

        // Balls appear one by one.
        for (int i = 0; i < balls.Length; i++)
        {
            if (balls[i] == null)
                continue;

            yield return StartCoroutine(
                ScaleAppear(
                    balls[i],
                    ballScales[i],
                    ballAppearDuration
                )
            );

            yield return new WaitForSeconds(delayBetweenBalls);
        }

        animationRoutine = null;
    }

    IEnumerator ScaleAppear(
        GameObject obj,
        Vector3 targetScale,
        float duration)
    {
        obj.transform.localScale = Vector3.zero;
        obj.SetActive(true);
        if (obj.activeInHierarchy)
            appearAudio?.Play();

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            t = Mathf.SmoothStep(0f, 1f, t);

            obj.transform.localScale = Vector3.Lerp(
                Vector3.zero,
                targetScale,
                t
            );

            yield return null;
        }

        obj.transform.localScale = targetScale;
    }

    public void ResetAppearance()
    {
        if (animationRoutine != null)
        {
            StopAllCoroutines();
            animationRoutine = null;
        }

        ResetObjects();
    }

    void ResetObjects()
    {
        if (board != null)
        {
            board.transform.localScale = boardScale;
            board.SetActive(false);
        }

        foreach (GameObject ball in balls)
        {
            if (ball != null)
                ball.SetActive(false);
        }
    }
}
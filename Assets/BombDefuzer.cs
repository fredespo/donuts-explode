using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Analytics;
using System;

public class BombDefuzer : MonoBehaviour
{
    public bool isBonusBomb = false;
    private textTimer timer;
    public Rotator bombRotator;
    public Animator bombHighlightAnim;
    public AudioSource soundEffect;
    public GameObject defuzedUI;
    private GameObject pieces;
    private GameObject pieceShooter;
    private GameObject shootTapZone;
    private GameMusic music;
    private bool defuzed = false;
    private DataStorage dataStorage;
    private Score score;
    private ScoreBonus scoreBonus;
    private GameObject pauseButton;

    void Start()
    {
        music = GameObject.FindGameObjectWithTag("GameMusic").GetComponent<GameMusic>();
        dataStorage = GameObject.FindGameObjectWithTag("DataStorage").GetComponent<DataStorage>();
        score = GameObject.FindGameObjectWithTag("Score").GetComponent<Score>();
        scoreBonus = GameObject.FindGameObjectWithTag("ScoreBonus").GetComponent<ScoreBonus>();
        pauseButton = GameObject.FindGameObjectWithTag("PauseButton");
    }

    public void Init(textTimer timer, GameObject shootTapZone, GameObject pieceShooter)
    {
        if (!this.isBonusBomb)
        {
            this.timer = timer;
        }
        this.shootTapZone = shootTapZone;
        this.pieceShooter = pieceShooter;
    }

    void Update()
    {
        if (gameObject.transform.childCount == 0)
        {
            Defuze();
        }
    }

    void Defuze()
    {
        if (defuzed)
        {
            return;
        }
        defuzed = true;

        if (this.isBonusBomb)
        {
            GameObject.FindGameObjectWithTag("BonusBombsManager").GetComponent<BonusBombs>().DefuzedBonusBomb();
            return;
        }

        StartCoroutine(AddTimeToScoreAfterDelay(1.0f));
        int newScore = score.GetScore() + GetPointsEarned() + GameObject.FindWithTag("LevelShotStats").GetComponent<LevelStats>().AccuracyBonus();
        dataStorage.SaveScore(newScore);
        FindAnyObjectByType<Leaderboard>().SubmitScore(newScore);
        int currLevel = GameObject.FindGameObjectWithTag("LevelLoader").GetComponent<LevelLoader>().GetCurrentLevelIndex() + 1;
        if (!Application.isEditor)
        {
            AnalyticsEvent.LevelComplete(currLevel, new Dictionary<string, object>
            {
                { "score", newScore }
            });
        }

        music.WindDown();
        shootTapZone.SetActive(false);
        timer.Pause();
        bombRotator.enabled = false;
        GameObject spawnedDefuzedUI = GameObject.Instantiate(defuzedUI, gameObject.transform.parent.parent.parent.transform);
        // spawnedDefuzedUI.gameObject.transform.SetParent(gameObject.transform.parent.parent.parent.transform, false);
        spawnedDefuzedUI.gameObject.transform.rotation = Quaternion.identity;
        pieces = GameObject.FindGameObjectWithTag("PieceKeeper");
        pieces.SetActive(false);
        GameObject pieceShooter = GameObject.FindGameObjectWithTag("PieceShooter");
        bombHighlightAnim.enabled = false;
        bombHighlightAnim.enabled = true;
        soundEffect.volume = 0.8f;
        pieceShooter.GetComponent<PieceShooter>().MakeBonusSound(this.soundEffect, 0.473473f);
        pieceShooter.SetActive(false);
        dataStorage.SaveLevel(currLevel);
        dataStorage.Save();
        DeactivatePauseButton();
    }

    private void DeactivatePauseButton()
    {
        if (pauseButton == null)
        {
            pauseButton = GameObject.FindGameObjectWithTag("PauseButton");
        }

        if (pauseButton != null)
        {
            pauseButton.SetActive(false);
        }
    }

    private IEnumerator AddTimeToScoreAfterDelay(float delaySec)
    {
        yield return new WaitForSeconds(delaySec);
        score.Add(GetPointsEarned());
        timer.CountDownFastAndThen(() => StartCoroutine(onTimerDoneCountingDownFast()));
    }

    private IEnumerator onTimerDoneCountingDownFast()
    {
        yield return new WaitForSeconds(0.5f);
        GameObject.FindGameObjectWithTag("WinUI").GetComponent<LevelWinUI>().ShowAccuracy(0f);
        this.scoreBonus.AddBonus(GameObject.FindWithTag("LevelShotStats").GetComponent<LevelStats>().AccuracyBonus());
        yield return new WaitForSeconds(1f);
        this.scoreBonus.AddToScoreWithAnimationAndThen(() => StartCoroutine(ShowWinUiCoroutine(0.3f)));
    }

    private IEnumerator ShowWinUiCoroutine(float initDelaySec)
    {
        yield return new WaitForSeconds(initDelaySec);
        foreach (Transform child in GameObject.FindGameObjectWithTag("WinUI").transform)
        {
            child.gameObject.SetActive(true);
        }
    }

    private int GetPointsEarned()
    {
        return (int)Mathf.Max(0, Mathf.Round(timer.GetSeconds() * 100));
    }

    public int GetNumHolesLeft()
    {
        return gameObject.transform.childCount;
    }

    public int GetNumUnfilledHoles()
    {
        int count = 0;
        foreach (Transform child in gameObject.transform)
        {
            if (!child.gameObject.GetComponent<BombHole>().IsFilled())
            {
                ++count;
            }
        }
        return count;
    }

    public List<Transform> GetHoles()
    {
        List<Transform> holes = new List<Transform>();
        foreach (Transform child in gameObject.transform)
        {
            holes.Add(child);
        }
        return holes;
    }

    public bool IsDefuzed()
    {
        return this.defuzed;
    }
}

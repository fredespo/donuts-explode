using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

public class GameWonScreen : MonoBehaviour
{
    public UnityEvent onInit;
    public UnityEvent onPostInit;
    public UnityEvent onSkipAnimation;
    public UnityEvent onAutoSaveScore;
    public UnityEvent onFailedAutoSaveScore;
    public UnityEvent onScoreSaved;
    public UnityEvent onScoreSaveError;
    public UnityEvent onNewHighScoreDetected;
    public UnityEvent onExit;
    public Score score;
    public GameObject perfectAccuracyMessage;
    public DataStorage dataStorage;
    public Leaderboard leaderboard;
    public GameObject levelIndicator;
    public Text scoreText;
    public AudioSource gameMusic;
    public AudioSource victoryMusic;
    public AudioSource metalImpactSound;
    public AudioSource bonusSound;
    public AudioSource extinguishSound;
    private float initGameMusicVolume;
    private float initVictoryMusicVolume;
    private Animator anim;

    void Awake()
    {
        this.initGameMusicVolume = this.gameMusic.volume;
        this.initVictoryMusicVolume = this.victoryMusic.volume;
        this.anim = GetComponent<Animator>();
    }

    public void Init(bool showAnimation = true)
    {
        onInit.Invoke();
        scoreText.text = score.GetScore().ToString();
        // A restored win screen only submits scores which haven't been recorded yet
        if (showAnimation || score.GetScore() > leaderboard.BestScore)
        {
            leaderboard.SubmitScore(score.GetScore());
        }
        if (showAnimation)
        {
            this.anim.enabled = true;
            this.anim.SetTrigger("Intro");
            StartCoroutine(FadeAudioSource(this.gameMusic, 0, 6, 0));
            this.victoryMusic.volume = 0;
            this.victoryMusic.Play();
            StartCoroutine(FadeAudioSource(this.victoryMusic, 7, 6, this.initVictoryMusicVolume));
        }
        else
        {
            this.anim.enabled = false;
            this.gameMusic.Stop();
            this.victoryMusic.volume = this.initVictoryMusicVolume;
            this.victoryMusic.Play();
            this.onSkipAnimation.Invoke();
            this.onPostInit.Invoke();
        }
    }

    public void maybeShowPerfectAccuracyMessage()
    {
        if (this.dataStorage.HasPerfectAccuracy())
        {
            this.perfectAccuracyMessage.SetActive(true);
        }
    }

    public void MakeLevelIndicatorBold()
    {
        this.levelIndicator.GetComponent<Text>().fontStyle = FontStyle.Bold;
    }

    public void MakeLevelIndicatorNormal()
    {
        this.levelIndicator.GetComponent<Text>().fontStyle = FontStyle.Normal;
    }

    public void OnExit()
    {
        this.victoryMusic.Stop();
        this.gameMusic.volume = this.initGameMusicVolume;
        this.gameMusic.Play();
        onExit.Invoke();
    }

    IEnumerator FadeAudioSource(AudioSource audio, float initialDelay, float duration, float targetVolume)
    {
        yield return new WaitForSeconds(initialDelay);

        //Calculate the steps
        int volumeChangesPerSecond = 10;
        int numSteps = (int)(volumeChangesPerSecond * duration);
        float stepTime = duration / numSteps;
        float stepSize = (targetVolume - audio.volume) / numSteps;

        //Fade now
        for (int i = 1; i < numSteps; i++)
        {
            audio.volume += stepSize;
            yield return new WaitForSeconds(stepTime);
        }

        //Make sure the targetVolume is set
        audio.volume = targetVolume;
    }

    public void PlayMetalImpactSound()
    {
        this.metalImpactSound.Play();
        this.bonusSound.Play();
    }

    public void PlayExtinguishSound()
    {
        this.extinguishSound.Play();
    }

    public void PostInit()
    {
        this.onPostInit.Invoke();
    }
}

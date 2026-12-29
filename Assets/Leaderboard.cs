using UnityEngine;

// Platform-neutral entry point for the high score leaderboard
public class Leaderboard : MonoBehaviour
{
    private const string KEY_BEST_SCORE = "LeaderboardBestScore";
    private const string KEY_PENDING_SCORE = "LeaderboardPendingScore";

    [SerializeField] private GooglePlayGamesServicesClient playGamesClient;

    public int BestScore => PlayerPrefs.GetInt(KEY_BEST_SCORE, 0);

    void OnEnable()
    {
        playGamesClient.StatusChanged += SubmitPendingScore;
    }

    void OnDisable()
    {
        playGamesClient.StatusChanged -= SubmitPendingScore;
    }

    public void SubmitScore(int score)
    {
        if (score <= 0)
            return;

        if (score > BestScore)
        {
            PlayerPrefs.SetInt(KEY_BEST_SCORE, score);
        }

        if (playGamesClient.Status == GooglePlayGamesServicesClient.ConnectionState.Connected)
        {
            playGamesClient.SubmitScore(GPGSIds.leaderboard_high_scores, score);
        }
        else if (score > PlayerPrefs.GetInt(KEY_PENDING_SCORE, 0))
        {
            PlayerPrefs.SetInt(KEY_PENDING_SCORE, score);
        }
        PlayerPrefs.Save();
    }

    public void ShowLeaderboard()
    {
        playGamesClient.ShowLeaderboard(GPGSIds.leaderboard_high_scores);
    }

    private void SubmitPendingScore(GooglePlayGamesServicesClient.ConnectionState status)
    {
        if (status != GooglePlayGamesServicesClient.ConnectionState.Connected || !PlayerPrefs.HasKey(KEY_PENDING_SCORE))
            return;

        playGamesClient.SubmitScore(GPGSIds.leaderboard_high_scores, PlayerPrefs.GetInt(KEY_PENDING_SCORE));
        PlayerPrefs.DeleteKey(KEY_PENDING_SCORE);
        PlayerPrefs.Save();
    }
}

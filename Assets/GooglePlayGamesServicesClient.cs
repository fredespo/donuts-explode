using System;
using UnityEngine;
using UnityEngine.UI;

public class GooglePlayGamesServicesClient : MonoBehaviour
{
    public enum ConnectionState
    {
        Connecting,
        Connected,
        NotConnected
    }

    // package of the Java plugin class which should be under Assets/Plugins/Android
    private const string PLUGIN_CLASS = "com.unity3d.player.GPGSPlugin";
    public Text errorMsgText;
    public GameObject errorScreen;

    public ConnectionState Status { get; private set; } = ConnectionState.Connecting;
    public event Action<ConnectionState> StatusChanged;

    void Start()
    {
        try
        {
            if (Application.platform == RuntimePlatform.Android)
            {
                using (AndroidJavaClass pluginClass = new AndroidJavaClass(PLUGIN_CLASS))
                {
                    pluginClass.CallStatic("initialize");
                }
                Debug.Log("Google Play Games Services initialized.");
            }
        }
        catch (System.Exception e)
        {
            SetStatus(ConnectionState.NotConnected);
            Debug.LogError("Failed to initialize Google Play Games Services: " + e);
            ShowErrorMessage("Google Play Games is unavailable. You can continue playing.");
        }
    }

    public void SubmitScore(string leaderboardId, int score)
    {
        CallPlugin("submitScore", leaderboardId, (long)score);
    }

    public void ShowLeaderboard(string leaderboardId)
    {
        CallPlugin("showLeaderboard", leaderboardId);
    }

    private void CallPlugin(string method, params object[] args)
    {
        if (Application.platform != RuntimePlatform.Android)
            return;

        try
        {
            using (AndroidJavaClass pluginClass = new AndroidJavaClass(PLUGIN_CLASS))
            {
                pluginClass.CallStatic(method, args);
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("Google Play Games " + method + " failed: " + e);
        }
    }

    void OnLeaderboardFailed(string errorMessage)
    {
        Debug.LogWarning("Google Play Games leaderboard failed: " + errorMessage);
        ShowErrorMessage("Could not open the leaderboard. Please try again later.");
    }

    void OnSignInSuccess()
    {
        SetStatus(ConnectionState.Connected);
        Debug.Log("Google Play Games sign-in successful.");
    }
    void OnSignInFailed(string errorMessage)
    {
        SetStatus(ConnectionState.NotConnected);
        Debug.LogWarning("Google Play Games sign-in failed: " + errorMessage);
        ShowErrorMessage("Could not sign in to Google Play Games. You can continue playing.");
    }

    private void SetStatus(ConnectionState status)
    {
        if (Status == status)
            return;

        Status = status;
        StatusChanged?.Invoke(status);
    }

    private void ShowErrorMessage(string message)
    {
        if (errorScreen != null)
        {
            errorScreen.SetActive(true);
        }

        if (errorMsgText != null)
        {
            errorMsgText.text = message;
        }
    }
}

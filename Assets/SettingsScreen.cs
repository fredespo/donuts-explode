using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SettingsScreen : MonoBehaviour
{
    public UnityEvent onBack;
    public UnityEvent onBackToTitle;
    public UnityEvent onBackToGame;
    public UnityEvent onReset;
    [SerializeField] private GooglePlayGamesServicesClient playGamesClient;
    [SerializeField] private GameObject playGamesStatusRow;
    [SerializeField] private Text playGamesStatusText;
    [SerializeField] private Ads ads;
    [SerializeField] private GameObject privacyOptionsButton;
    private bool fromPauseMenu;

    private void OnEnable()
    {
        InitPlayGamesElements();
        if (ads != null && privacyOptionsButton != null)
        {
            ads.PrivacyOptionsChanged += UpdatePrivacyOptions;
            UpdatePrivacyOptions();
        }
    }

    private void OnDisable()
    {
        if (playGamesClient != null)
        {
            playGamesClient.StatusChanged -= UpdatePlayGamesStatus;
        }
        if (ads != null)
            ads.PrivacyOptionsChanged -= UpdatePrivacyOptions;
    }

    private void UpdatePrivacyOptions()
    {
        privacyOptionsButton.SetActive(ads.PrivacyOptionsRequired);
    }

    public void ShowAdPrivacyOptions()
    {
        ads.ShowPrivacyOptions();
    }

    private void InitPlayGamesElements()
    {
        if (playGamesStatusRow == null || playGamesStatusText == null || playGamesClient == null)
        {
            Debug.LogError("Play Games status is not configured on the settings screen.", this);
            return;
        }

        bool showPlayGames = Application.platform == RuntimePlatform.Android;
        playGamesStatusRow.SetActive(showPlayGames);
        if (showPlayGames)
        {
            playGamesClient.StatusChanged += UpdatePlayGamesStatus;
            UpdatePlayGamesStatus(playGamesClient.Status);
        }
    }

    private void UpdatePlayGamesStatus(GooglePlayGamesServicesClient.ConnectionState status)
    {
        switch (status)
        {
            case GooglePlayGamesServicesClient.ConnectionState.Connecting:
                playGamesStatusText.text = "Connecting...";
                break;
            case GooglePlayGamesServicesClient.ConnectionState.Connected:
                playGamesStatusText.text = "Connected";
                break;
            case GooglePlayGamesServicesClient.ConnectionState.NotConnected:
                playGamesStatusText.text = "Not connected";
                break;
            default:
                Debug.LogError("Unknown Play Games connection status: " + status, this);
                break;
        }
    }

    public void Init(bool fromPauseMenu)
    {
        this.fromPauseMenu = fromPauseMenu;
    }

    public void Back()
    {
        this.onBack.Invoke();
        if (this.fromPauseMenu)
        {
            this.onBackToGame.Invoke();
        }
        else
        {
            this.onBackToTitle.Invoke();
        }
    }

    public void ResetToDefaults()
    {
        this.onReset.Invoke();
    }
}

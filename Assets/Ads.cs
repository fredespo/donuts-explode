using System;
using System.Collections;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;
using UnityEngine.UI;

public class Ads : MonoBehaviour
{
    private const string AndroidTestAdUnit = "ca-app-pub-3940256099942544/5224354917";
    private const string IosTestAdUnit = "ca-app-pub-3940256099942544/1712485313";
    private const float RetryDelaySeconds = 30f;
    private const float AdLifetimeSeconds = 55f * 60f;

    public VoidEventChannel rewardForExtraCoffeeCompleted;
    public VoidEventChannel rewardForExtraCoffeeClosed;
    public VoidEventChannel rewardForExtraCoffeeUnavailable;

    [SerializeField] private bool useTestAds = true;
    [SerializeField] private string androidRewardedAdUnitId;
    [SerializeField] private string iosRewardedAdUnitId;
    [SerializeField] private GameObject errorScreen;
    [SerializeField] private Text errorMsgText;

    public event Action PrivacyOptionsChanged;
    public bool PrivacyOptionsRequired =>
        ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

    private RewardedAd rewardedAd;
    private float loadedAt;
    private bool consentInProgress;
    private bool initializationStarted;
    private bool initialized;
    private bool loading;
    private bool showing;
    private Coroutine retry;
    private int consentVersion;

    private void Start()
    {
        if (Application.platform != RuntimePlatform.Android && Application.platform != RuntimePlatform.IPhonePlayer)
            return;

        MobileAds.RaiseAdEventsOnUnityMainThread = true;
        UpdateConsent();
    }

    private void UpdateConsent()
    {
        if (consentInProgress)
            return;

        consentInProgress = true;
        consentVersion++;
        DestroyLoadedAd();
        ConsentInformation.Update(new ConsentRequestParameters(), error =>
        {
            if (this == null)
                return;
            if (error != null)
            {
                Debug.LogWarning("Could not update ad consent: " + error.Message);
                ConsentFinished();
                return;
            }

            ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
            {
                if (this == null)
                    return;
                if (formError != null)
                    Debug.LogWarning("Could not show the ad consent form: " + formError.Message);
                ConsentFinished();
            });
        });
    }

    private void ConsentFinished()
    {
        consentInProgress = false;
        PrivacyOptionsChanged?.Invoke();
        if (!ConsentInformation.CanRequestAds())
        {
            DestroyLoadedAd();
            return;
        }

        if (initialized)
            LoadRewardedAd();
        else if (!initializationStarted)
        {
            initializationStarted = true;
            MobileAds.Initialize(status =>
            {
                if (this == null)
                    return;
                initialized = true;
                LoadRewardedAd();
            });
        }
    }

    public void ShowPrivacyOptions()
    {
        if (!PrivacyOptionsRequired || consentInProgress)
            return;

        consentInProgress = true;
        consentVersion++;
        ConsentForm.ShowPrivacyOptionsForm(error =>
        {
            if (this == null)
                return;
            if (error != null)
                ShowError("Could not open ad privacy options. Please try again.", error.Message);
            DestroyLoadedAd();
            ConsentFinished();
        });
    }

    private string GetAdUnitId()
    {
        if (Application.platform == RuntimePlatform.Android)
            return useTestAds ? AndroidTestAdUnit : androidRewardedAdUnitId;
        if (Application.platform == RuntimePlatform.IPhonePlayer)
            return useTestAds ? IosTestAdUnit : iosRewardedAdUnitId;
        return null;
    }

    private void LoadRewardedAd()
    {
        if (!initialized || loading || showing || consentInProgress || !ConsentInformation.CanRequestAds())
            return;
        if (rewardedAd != null && Time.realtimeSinceStartup - loadedAt < AdLifetimeSeconds && rewardedAd.CanShowAd())
            return;

        string adUnitId = GetAdUnitId();
        if (string.IsNullOrWhiteSpace(adUnitId))
        {
            Debug.LogError("A rewarded ad unit ID is required for this platform.", this);
            return;
        }

        DestroyLoadedAd();
        loading = true;
        int requestConsentVersion = consentVersion;
        RewardedAd.Load(adUnitId, new AdRequest(), (ad, error) =>
        {
            if (this == null)
            {
                ad?.Destroy();
                return;
            }

            loading = false;
            if (requestConsentVersion != consentVersion)
            {
                ad?.Destroy();
                LoadRewardedAd();
                return;
            }
            if (error != null || ad == null)
            {
                Debug.LogWarning("Could not load a rewarded ad: " + (error != null ? error.ToString() : "No ad returned."));
                ScheduleRetry();
                return;
            }

            if (consentInProgress || !ConsentInformation.CanRequestAds())
            {
                ad.Destroy();
                return;
            }

            rewardedAd = ad;
            loadedAt = Time.realtimeSinceStartup;
        });
    }

    private void ScheduleRetry()
    {
        if (retry == null)
            retry = StartCoroutine(RetryLoading());
    }

    private IEnumerator RetryLoading()
    {
        yield return new WaitForSecondsRealtime(RetryDelaySeconds);
        retry = null;
        LoadRewardedAd();
    }

    public void ShowRewardedVideoForExtraCoffee()
    {
        if (showing)
            return;

        if (consentInProgress || rewardedAd == null || Time.realtimeSinceStartup - loadedAt >= AdLifetimeSeconds ||
            !rewardedAd.CanShowAd())
        {
            if (rewardedAd != null)
                DestroyLoadedAd();
            if ((Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer) &&
                !consentInProgress && !ConsentInformation.CanRequestAds())
                UpdateConsent();
            else if (initialized)
                LoadRewardedAd();
            StartCoroutine(ReportUnavailableAfterClick(
                "No ad is available right now. Please try again later.", "Rewarded ad was not ready."));
            return;
        }

        RewardedAd ad = rewardedAd;
        rewardedAd = null;
        showing = true;
        string failureDetails = null;
        var outcome = new RewardedAdOutcome(
            () => { if (this != null) rewardForExtraCoffeeCompleted.RaiseEvent(); },
            () => { if (this != null) rewardForExtraCoffeeClosed.RaiseEvent(); },
            () =>
            {
                if (this != null)
                    StartCoroutine(ReportUnavailableAfterClick(
                        "The ad could not be shown. Please try again later.", failureDetails));
            });
        ad.OnAdFullScreenContentClosed += () =>
        {
            if (!outcome.Close())
                return;
            ad.Destroy();
            if (this == null)
                return;
            showing = false;
            LoadRewardedAd();
        };
        ad.OnAdFullScreenContentFailed += error =>
        {
            failureDetails = error.ToString();
            if (!outcome.Fail())
                return;
            ad.Destroy();
            if (this == null)
                return;
            showing = false;
            ScheduleRetry();
        };
        ad.Show(reward =>
        {
            if (this == null)
                return;
            outcome.Reward();
        });
    }

    internal sealed class RewardedAdOutcome
    {
        private readonly Action completed;
        private readonly Action closed;
        private readonly Action unavailable;
        private bool earned;
        private bool ended;
        private bool failed;

        public RewardedAdOutcome(Action completed, Action closed, Action unavailable)
        {
            this.completed = completed;
            this.closed = closed;
            this.unavailable = unavailable;
        }

        public void Reward()
        {
            if (earned || failed)
                return;
            earned = true;
            completed();
        }

        public bool Close()
        {
            if (ended)
                return false;
            ended = true;
            if (!earned)
                closed();
            return true;
        }

        public bool Fail()
        {
            if (ended)
                return false;
            ended = true;
            failed = true;
            unavailable();
            return true;
        }
    }

    private IEnumerator ReportUnavailableAfterClick(string message, string details)
    {
        // The existing button disables itself after invoking its click handlers.
        yield return null;
        rewardForExtraCoffeeUnavailable.RaiseEvent();
        ShowError(message, details);
    }

    private void ShowError(string message, string details)
    {
        Debug.LogWarning(details, this);
        if (errorScreen == null || errorMsgText == null)
        {
            Debug.LogError("The ad error screen is not configured.", this);
            return;
        }
        errorMsgText.text = message;
        errorScreen.SetActive(true);
    }

    private void DestroyLoadedAd()
    {
        if (rewardedAd == null)
            return;
        rewardedAd.Destroy();
        rewardedAd = null;
    }

    private void OnDestroy()
    {
        DestroyLoadedAd();
    }
}

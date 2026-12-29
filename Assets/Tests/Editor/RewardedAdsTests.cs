using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

public class RewardedAdsTests
{
    private object outcome;
    private Type outcomeType;
    private int rewards;
    private int closes;
    private int failures;

    [SetUp]
    public void SetUp()
    {
        rewards = closes = failures = 0;
        outcomeType = Type.GetType("Ads+RewardedAdOutcome, Assembly-CSharp", true);
        outcome = Activator.CreateInstance(outcomeType, new object[]
        {
            (Action)(() => rewards++),
            (Action)(() => closes++),
            (Action)(() => failures++)
        });
    }

    [Test]
    public void RewardIsGrantedOnceAndCompletedAdDoesNotReportClosed()
    {
        Invoke("Reward");
        Invoke("Reward");
        Invoke("Close");
        Invoke("Close");
        Assert.That(rewards, Is.EqualTo(1));
        Assert.That(closes, Is.Zero);
        Assert.That(failures, Is.Zero);
    }

    [Test]
    public void ClosingWithoutRewardDoesNotGrantLives()
    {
        Invoke("Close");
        Assert.That(rewards, Is.Zero);
        Assert.That(closes, Is.EqualTo(1));
    }

    [Test]
    public void LateRewardIsStillGrantedOnceAfterClose()
    {
        Invoke("Close");
        Invoke("Reward");
        Invoke("Reward");
        Assert.That(rewards, Is.EqualTo(1));
        Assert.That(closes, Is.EqualTo(1));
    }

    [Test]
    public void FailedAdCannotGrantAReward()
    {
        Invoke("Fail");
        Invoke("Reward");
        Invoke("Close");
        Invoke("Fail");
        Assert.That(rewards, Is.Zero);
        Assert.That(closes, Is.Zero);
        Assert.That(failures, Is.EqualTo(1));
    }

    [Test]
    public void MainSceneWiresRewardUnavailableAndPrivacyControls()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Additive);
        try
        {
            Type adsType = Type.GetType("Ads, Assembly-CSharp", true);
            Type settingsType = Type.GetType("SettingsScreen, Assembly-CSharp", true);
            Type listenerType = Type.GetType("VoidEventListener, Assembly-CSharp", true);
            var roots = scene.GetRootGameObjects();
            Component ads = roots.SelectMany(root => root.GetComponentsInChildren(adsType, true)).Single();
            Component settings = roots.SelectMany(root => root.GetComponentsInChildren(settingsType, true)).Single();
            var adsData = new SerializedObject(ads);
            var settingsData = new SerializedObject(settings);
            Assert.That(adsData.FindProperty("errorScreen").objectReferenceValue, Is.Not.Null);
            Assert.That(adsData.FindProperty("errorMsgText").objectReferenceValue, Is.Not.Null);
            Assert.That(settingsData.FindProperty("ads").objectReferenceValue, Is.EqualTo(ads));
            Assert.That(settingsData.FindProperty("privacyOptionsButton").objectReferenceValue, Is.Not.Null);

            var listeners = roots.SelectMany(root => root.GetComponentsInChildren(listenerType, true)).ToArray();
            var completed = adsData.FindProperty("rewardForExtraCoffeeCompleted").objectReferenceValue;
            var methods = listeners
                .Where(listener => new SerializedObject(listener).FindProperty("eventChannel").objectReferenceValue == completed)
                .SelectMany(listener => PersistentMethods(listener, listenerType)).ToArray();
            Assert.That(methods.Count(method => method == "GiveExtraLivesForRewardedAd"), Is.EqualTo(2));
            Assert.That(methods, Does.Contain("Retry"));

            var unavailable = adsData.FindProperty("rewardForExtraCoffeeUnavailable").objectReferenceValue;
            var unavailableListener = listeners.Single(listener =>
                new SerializedObject(listener).FindProperty("eventChannel").objectReferenceValue == unavailable);
            var unavailableEvent = (UnityEvent)listenerType.GetField("OnEventRaised").GetValue(unavailableListener);
            Assert.That(unavailableEvent.GetPersistentEventCount(), Is.EqualTo(1));
            Assert.That(unavailableEvent.GetPersistentMethodName(0), Is.EqualTo("set_enabled"));
            Assert.That(unavailableEvent.GetPersistentTarget(0).name, Is.EqualTo("WatchAdButton"));
            Assert.That(new SerializedObject(unavailableListener).FindProperty(
                "OnEventRaised.m_PersistentCalls.m_Calls.Array.data[0].m_Arguments.m_BoolArgument").boolValue, Is.True);

            var privacyButton = (GameObject)settingsData.FindProperty("privacyOptionsButton").objectReferenceValue;
            Type triggerType = Type.GetType("UnityEngine.EventSystems.EventTrigger, UnityEngine.UI", true);
            var trigger = new SerializedObject(privacyButton.GetComponent(triggerType));
            Assert.That(trigger.FindProperty(
                "m_Delegates.Array.data[0].callback.m_PersistentCalls.m_Calls.Array.data[0].m_MethodName").stringValue,
                Is.EqualTo("ShowAdPrivacyOptions"));
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static string[] PersistentMethods(Component listener, Type listenerType)
    {
        var unityEvent = (UnityEvent)listenerType.GetField("OnEventRaised").GetValue(listener);
        return Enumerable.Range(0, unityEvent.GetPersistentEventCount())
            .Select(unityEvent.GetPersistentMethodName).ToArray();
    }

    private void Invoke(string name)
    {
        outcomeType.GetMethod(name, BindingFlags.Instance | BindingFlags.Public).Invoke(outcome, null);
    }
}

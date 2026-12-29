using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class LeaderboardTests
{
    private const string KEY_BEST = "LeaderboardBestScore";
    private const string KEY_PENDING = "LeaderboardPendingScore";
    private const BindingFlags PRIVATE = BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject gameObject;
    private Component client;
    private Component leaderboard;
    private int? savedBest;
    private int? savedPending;

    [SetUp]
    public void SetUp()
    {
        savedBest = Read(KEY_BEST);
        savedPending = Read(KEY_PENDING);
        PlayerPrefs.DeleteKey(KEY_BEST);
        PlayerPrefs.DeleteKey(KEY_PENDING);

        gameObject = new GameObject("Leaderboard test");
        client = gameObject.AddComponent(GameType("GooglePlayGamesServicesClient"));
        leaderboard = gameObject.AddComponent(GameType("Leaderboard"));
        leaderboard.GetType().GetField("playGamesClient", PRIVATE).SetValue(leaderboard, client);
        Invoke(leaderboard, "OnEnable", PRIVATE);
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(gameObject);
        Restore(KEY_BEST, savedBest);
        Restore(KEY_PENDING, savedPending);
    }

    [Test]
    public void KeepsBestScoreAfterScoreDrops()
    {
        Submit(500);
        Submit(250);
        Assert.That(PlayerPrefs.GetInt(KEY_BEST), Is.EqualTo(500));
        Assert.That(PlayerPrefs.GetInt(KEY_PENDING), Is.EqualTo(500));
    }

    [Test]
    public void SubmitsPendingScoreOnceConnected()
    {
        Submit(500);
        Invoke(client, "OnSignInSuccess", PRIVATE);
        Assert.That(PlayerPrefs.HasKey(KEY_PENDING), Is.False);
        Submit(600);
        Assert.That(PlayerPrefs.HasKey(KEY_PENDING), Is.False);
        Assert.That(PlayerPrefs.GetInt(KEY_BEST), Is.EqualTo(600));
    }

    [Test]
    public void IgnoresZeroScore()
    {
        Submit(0);
        Assert.That(PlayerPrefs.HasKey(KEY_BEST), Is.False);
        Assert.That(PlayerPrefs.HasKey(KEY_PENDING), Is.False);
    }

    [Test]
    public void MainSceneHighScoresButtonsShowLeaderboard()
    {
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/Main.unity");
        bool wasOpen = scene.isLoaded;
        if (!wasOpen)
            scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Additive);
        try
        {
            int buttons = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (EventTrigger trigger in root.GetComponentsInChildren<EventTrigger>(true))
                {
                    if (trigger.name != "High Scores Button")
                        continue;

                    buttons++;
                    var calls = new SerializedObject(trigger)
                        .FindProperty("m_Delegates.Array.data[0].callback.m_PersistentCalls.m_Calls");
                    var call = calls.GetArrayElementAtIndex(0);
                    Assert.That(call.FindPropertyRelative("m_MethodName").stringValue, Is.EqualTo("ShowLeaderboard"));
                    Assert.That(call.FindPropertyRelative("m_Target").objectReferenceValue.GetType().Name,
                        Is.EqualTo("Leaderboard"));
                }
            }
            Assert.That(buttons, Is.EqualTo(2));
        }
        finally
        {
            if (!wasOpen)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    private void Submit(int score) =>
        leaderboard.GetType().GetMethod("SubmitScore").Invoke(leaderboard, new object[] { score });

    private static void Invoke(Component target, string method, BindingFlags flags) =>
        target.GetType().GetMethod(method, flags).Invoke(target, null);

    private static int? Read(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null;

    private static void Restore(string key, int? value)
    {
        if (value.HasValue)
            PlayerPrefs.SetInt(key, value.Value);
        else
            PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
    }
}

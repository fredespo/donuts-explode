using System;
using System.IO;
using System.Reflection;
using System.Xml;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

public class GooglePlayGamesServicesClientTests
{
    private GameObject clientObject;
    private GameObject errorScreen;
    private Component client;
    private Component errorText;

    [SetUp]
    public void SetUp()
    {
        clientObject = new GameObject("Play Games test");
        errorScreen = new GameObject("Error screen");
        errorScreen.SetActive(false);
        Type clientType = Type.GetType("GooglePlayGamesServicesClient, Assembly-CSharp", true);
        client = clientObject.AddComponent(clientType);
        clientType.GetField("errorScreen").SetValue(client, errorScreen);
        Type textType = clientType.GetField("errorMsgText").FieldType;
        errorText = errorScreen.AddComponent(textType);
        clientType.GetField("errorMsgText").SetValue(client, errorText);
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(clientObject);
        UnityEngine.Object.DestroyImmediate(errorScreen);
    }

    [Test]
    public void SuccessfulSignInDoesNotOpenErrorScreen()
    {
        Assert.That(GetStatus(), Is.EqualTo("Connecting"));
        Invoke("OnSignInSuccess");
        Assert.That(errorScreen.activeSelf, Is.False);
        Assert.That(GetStatus(), Is.EqualTo("Connected"));
    }

    [Test]
    public void FailedSignInShowsDismissibleErrorAndLogsDetails()
    {
        LogAssert.Expect(LogType.Warning, "Google Play Games sign-in failed: test failure");
        Invoke("OnSignInFailed", "test failure");
        Assert.That(errorScreen.activeSelf, Is.True);
        Assert.That(GetStatus(), Is.EqualTo("NotConnected"));
        Assert.That(errorText.GetType().GetProperty("text").GetValue(errorText),
            Is.EqualTo("Could not sign in to Google Play Games. You can continue playing."));
    }

    [Test]
    public void SettingsDisplayEachConnectionState()
    {
        var settingsObject = new GameObject("Settings test");
        settingsObject.SetActive(false);
        var textObject = new GameObject("Status text");
        try
        {
            Type settingsType = Type.GetType("SettingsScreen, Assembly-CSharp", true);
            Component settings = settingsObject.AddComponent(settingsType);
            FieldInfo statusTextField = settingsType.GetField("playGamesStatusText",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Component statusText = textObject.AddComponent(statusTextField.FieldType);
            statusTextField.SetValue(settings, statusText);
            MethodInfo update = settingsType.GetMethod("UpdatePlayGamesStatus",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Type stateType = update.GetParameters()[0].ParameterType;
            foreach (var testCase in new[]
            {
                new[] { "Connecting", "Connecting..." },
                new[] { "Connected", "Connected" },
                new[] { "NotConnected", "Not connected" }
            })
            {
                update.Invoke(settings, new[] { Enum.Parse(stateType, testCase[0]) });
                Assert.That(statusText.GetType().GetProperty("text").GetValue(statusText), Is.EqualTo(testCase[1]));
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(settingsObject);
            UnityEngine.Object.DestroyImmediate(textObject);
        }
    }

    [Test]
    public void SettingsUpdateWhenSignInResultChanges()
    {
        var settingsObject = new GameObject("Settings test");
        settingsObject.SetActive(false);
        var textObject = new GameObject("Status text");
        Delegate handler = null;
        try
        {
            Type settingsType = Type.GetType("SettingsScreen, Assembly-CSharp", true);
            Component settings = settingsObject.AddComponent(settingsType);
            FieldInfo statusTextField = settingsType.GetField("playGamesStatusText",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Component statusText = textObject.AddComponent(statusTextField.FieldType);
            statusTextField.SetValue(settings, statusText);
            MethodInfo update = settingsType.GetMethod("UpdatePlayGamesStatus",
                BindingFlags.Instance | BindingFlags.NonPublic);
            EventInfo changed = client.GetType().GetEvent("StatusChanged");
            handler = Delegate.CreateDelegate(changed.EventHandlerType, settings, update);
            changed.AddEventHandler(client, handler);

            Invoke("OnSignInSuccess");
            Assert.That(statusText.GetType().GetProperty("text").GetValue(statusText), Is.EqualTo("Connected"));
            LogAssert.Expect(LogType.Warning, "Google Play Games sign-in failed: test failure");
            Invoke("OnSignInFailed", "test failure");
            Assert.That(statusText.GetType().GetProperty("text").GetValue(statusText), Is.EqualTo("Not connected"));
        }
        finally
        {
            if (handler != null)
                client.GetType().GetEvent("StatusChanged").RemoveEventHandler(client, handler);
            UnityEngine.Object.DestroyImmediate(settingsObject);
            UnityEngine.Object.DestroyImmediate(textObject);
        }
    }

    [Test]
    public void MainSceneSettingsHasPlayGamesStatusReferences()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Additive);
        try
        {
            Type settingsType = Type.GetType("SettingsScreen, Assembly-CSharp", true);
            Component settings = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                settings = root.GetComponentInChildren(settingsType, true);
                if (settings != null)
                    break;
            }
            Assert.That(settings, Is.Not.Null);
            foreach (string field in new[] { "playGamesClient", "playGamesStatusRow", "playGamesStatusText" })
                Assert.That(settingsType.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(settings),
                    Is.Not.Null, field);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    [Test]
    public void SuccessfulSignInDoesNotDismissAnExistingError()
    {
        errorScreen.SetActive(true);
        Invoke("OnSignInSuccess");
        Assert.That(errorScreen.activeSelf, Is.True);
    }

    [Test]
    public void AndroidManifestUsesNewPlayGamesId()
    {
        var document = new XmlDocument();
        document.Load(Path.Combine(Application.dataPath, "Plugins/Android/AndroidManifest.xml"));
        var namespaces = new XmlNamespaceManager(document.NameTable);
        namespaces.AddNamespace("android", "http://schemas.android.com/apk/res/android");
        XmlNode metadata = document.SelectSingleNode(
            "/manifest/application/meta-data[@android:name='com.google.android.gms.games.APP_ID']", namespaces);
        Assert.That(metadata, Is.Not.Null);
        Assert.That(metadata.Attributes["value", "http://schemas.android.com/apk/res/android"].Value,
            Is.EqualTo("830082137540"));
    }

    private void Invoke(string method, params object[] arguments)
    {
        client.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(client, arguments);
    }

    private string GetStatus()
    {
        return client.GetType().GetProperty("Status").GetValue(client).ToString();
    }
}

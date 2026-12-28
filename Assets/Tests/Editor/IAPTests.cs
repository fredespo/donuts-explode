using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Purchasing;
using UnityEngine.TestTools;

public class IAPTests
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string ProductId = "dev.fredrickesposito.donuts_explode.coffee_unlimited";

    private GameObject gameObject;
    private Component iap;
    private ScriptableObject grantedChannel;
    private ScriptableObject inactiveChannel;
    private ScriptableObject restoreChannel;
    private int grants;
    private int revocations;

    [SetUp]
    public void SetUp()
    {
        grants = 0;
        revocations = 0;
        Type iapType = Type.GetType("IAP, Assembly-CSharp", true);
        Type channelType = Type.GetType("VoidEventChannel, Assembly-CSharp", true);
        gameObject = new GameObject("IAP test");
        iap = gameObject.AddComponent(iapType);
        grantedChannel = ScriptableObject.CreateInstance(channelType);
        inactiveChannel = ScriptableObject.CreateInstance(channelType);
        restoreChannel = ScriptableObject.CreateInstance(channelType);
        channelType.GetEvent("OnEventRaised").AddEventHandler(grantedChannel, (UnityAction)(() => grants++));
        channelType.GetEvent("OnEventRaised").AddEventHandler(inactiveChannel, (UnityAction)(() => revocations++));
        SetField("coffeeUnlimitedPurchaseEventChannel", grantedChannel);
        SetField("coffeeUnlimitedPurchaseInactiveEventChannel", inactiveChannel);
        SetField("purchaseRestoreDoneChannel", restoreChannel);
        SetField("unlimitedCoffee", MakeProduct(ProductId));
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(gameObject);
        UnityEngine.Object.DestroyImmediate(grantedChannel);
        UnityEngine.Object.DestroyImmediate(inactiveChannel);
        UnityEngine.Object.DestroyImmediate(restoreChannel);
    }

    [Test]
    public void ConfirmedPurchaseGrantsOnlyOnce()
    {
        Orders orders = MakeOrders(confirmed: MakeConfirmed(ProductId));
        Invoke("OnPurchasesFetched", orders);
        Invoke("OnPurchasesFetched", orders);
        Assert.That(grants, Is.EqualTo(1));
        Assert.That(revocations, Is.Zero);
    }

    [Test]
    public void PaidPendingPurchaseGrantsEntitlement()
    {
        Invoke("OnPurchasesFetched", MakeOrders(pending: MakePending(ProductId)));
        Assert.That(grants, Is.EqualTo(1));
        Assert.That(revocations, Is.Zero);
    }

    [Test]
    public void DeferredPurchaseDoesNotGrantOrRevoke()
    {
        Invoke("OnPurchasesFetched", MakeOrders(deferred: MakeDeferred(ProductId)));
        Assert.That(grants, Is.Zero);
        Assert.That(revocations, Is.Zero);
    }

    [Test]
    public void SuccessfulEmptyFetchRevokesAndLaterPurchaseCanGrantAgain()
    {
        Invoke("OnPurchasesFetched", MakeOrders(confirmed: MakeConfirmed(ProductId)));
        Invoke("OnPurchasesFetched", MakeOrders());
        Invoke("OnPurchasesFetched", MakeOrders(confirmed: MakeConfirmed(ProductId)));
        Assert.That(grants, Is.EqualTo(2));
        Assert.That(revocations, Is.EqualTo(1));
    }

    [Test]
    public void FailedFetchDoesNotRevokeEntitlement()
    {
        LogAssert.Expect(LogType.Warning, "Could not fetch purchases: offline");
        Invoke("OnPurchasesFetchFailed", new PurchasesFetchFailureDescription(
            PurchasesFetchFailureReason.Unknown, "offline"));
        Assert.That(revocations, Is.Zero);
    }

    [Test]
    public void EmptyFetchWithoutProductDoesNotRevokeEntitlement()
    {
        SetField("unlimitedCoffee", null);
        Invoke("OnPurchasesFetched", MakeOrders());
        Assert.That(revocations, Is.Zero);
    }

    [Test]
    public void EmptyFetchForUnavailableProductDoesNotRevokeEntitlement()
    {
        SetField("unlimitedCoffee", MakeProduct(ProductId, false));
        Invoke("OnPurchasesFetched", MakeOrders());
        Assert.That(revocations, Is.Zero);
    }

    [Test]
    public void RestoreWithoutStoreReportsFailureAndFinishes()
    {
        int completions = 0;
        restoreChannel.GetType().GetEvent("OnEventRaised")
            .AddEventHandler(restoreChannel, (UnityAction)(() => completions++));
        LogAssert.Expect(LogType.Warning, "Purchases are currently unavailable. Please try again later.");
        Invoke("RestorePurchases");
        Assert.That(completions, Is.EqualTo(1));
        Assert.That(Invoke("IsPurchaseRestoreInProgress"), Is.False);
    }

    [Test]
    public void OtherProductsDoNotGrantUnlimitedCoffee()
    {
        Invoke("OnPurchasesFetched", MakeOrders(confirmed: MakeConfirmed("other.product")));
        Assert.That(grants, Is.Zero);
        Assert.That(revocations, Is.EqualTo(1));
    }

    [Test]
    public void PriceComesFromStoreAndIsUnavailableWithoutProduct()
    {
        SetField("unlimitedCoffee", null);
        Assert.That(Invoke("GetPriceStringForUnlimitedCoffee"), Is.Null);
        SetField("unlimitedCoffee", MakeProduct(ProductId, true));
        Assert.That(Invoke("GetPriceStringForUnlimitedCoffee"), Is.EqualTo("£1.25"));
        SetField("unlimitedCoffee", MakeProduct(ProductId, false));
        Assert.That(Invoke("GetPriceStringForUnlimitedCoffee"), Is.Null);
    }

    [Test]
    public void MainSceneRetainsPurchaseComponentAndUiReferences()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Additive);
        try
        {
            Component sceneIap = null;
            Component buyButton = null;
            Component restoreButton = null;
            Type iapType = iap.GetType();
            Type buyType = Type.GetType("BuyCoffeeButton, Assembly-CSharp", true);
            Type restoreType = Type.GetType("RestorePurchasesManager, Assembly-CSharp", true);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                sceneIap = sceneIap != null ? sceneIap : root.GetComponentInChildren(iapType, true);
                buyButton = buyButton != null ? buyButton : root.GetComponentInChildren(buyType, true);
                restoreButton = restoreButton != null ? restoreButton : root.GetComponentInChildren(restoreType, true);
            }

            Assert.That(sceneIap, Is.Not.Null);
            Assert.That(buyButton, Is.Not.Null);
            Assert.That(restoreButton, Is.Not.Null);
            Assert.That(new SerializedObject(sceneIap).FindProperty("coffeeUnlimitedPurchaseEventChannel").objectReferenceValue, Is.Not.Null);
            Assert.That(new SerializedObject(sceneIap).FindProperty("coffeeUnlimitedPurchaseInactiveEventChannel").objectReferenceValue, Is.Not.Null);
            Assert.That(new SerializedObject(buyButton).FindProperty("iap").objectReferenceValue, Is.EqualTo(sceneIap));
            Assert.That(new SerializedObject(buyButton).FindProperty("text").objectReferenceValue, Is.Not.Null);
            Assert.That(new SerializedObject(restoreButton).FindProperty("iap").objectReferenceValue, Is.EqualTo(sceneIap));
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private void SetField(string name, object value)
    {
        iap.GetType().GetField(name, InstanceMembers).SetValue(iap, value);
    }

    private object Invoke(string name, params object[] arguments)
    {
        return iap.GetType().GetMethod(name, InstanceMembers).Invoke(iap, arguments);
    }

    private static Product MakeProduct(string id, bool available = true)
    {
        return (Product)Activator.CreateInstance(typeof(Product), InstanceMembers, null, new object[]
        {
            new ProductDefinition(id, ProductType.NonConsumable),
            new ProductMetadata("£1.25", "Unlimited Coffee", "", "GBP", 1.25m),
            available
        }, null);
    }

    private static IOrderInfo MakeInfo()
    {
        Type type = typeof(Order).Assembly.GetType("UnityEngine.Purchasing.OrderInfo", true);
        return (IOrderInfo)Activator.CreateInstance(type, InstanceMembers, null,
            new object[] { "receipt", "transaction", "test", null }, null);
    }

    private static Cart MakeCart(string productId)
    {
        return new Cart(new CartItem(MakeProduct(productId)));
    }

    private static ConfirmedOrder MakeConfirmed(string productId)
    {
        return new ConfirmedOrder(MakeCart(productId), MakeInfo());
    }

    private static PendingOrder MakePending(string productId)
    {
        return new PendingOrder(MakeCart(productId), MakeInfo());
    }

    private static DeferredOrder MakeDeferred(string productId)
    {
        return new DeferredOrder(MakeCart(productId), MakeInfo());
    }

    private static Orders MakeOrders(ConfirmedOrder confirmed = null, PendingOrder pending = null,
        DeferredOrder deferred = null)
    {
        return new Orders(
            confirmed == null ? new List<ConfirmedOrder>() : new List<ConfirmedOrder> { confirmed },
            pending == null ? new List<PendingOrder>() : new List<PendingOrder> { pending },
            deferred == null ? new List<DeferredOrder>() : new List<DeferredOrder> { deferred });
    }
}

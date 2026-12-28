using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;

public class IAP : MonoBehaviour
{
    public const string UnlimitedCoffeeProductId = "dev.fredrickesposito.donuts_explode.coffee_unlimited";

    public VoidEventChannel coffeeUnlimitedPurchaseEventChannel;
    public VoidEventChannel coffeeUnlimitedPurchaseInactiveEventChannel;
    public VoidEventChannel purchaseRestoreDoneChannel;
    public Text errorMsgText;
    public GameObject errorScreen;

    public event Action ProductChanged;

    private StoreController store;
    private Product unlimitedCoffee;
    private bool isConnected;
    private bool isConnecting;
    private bool unlimitedCoffeeGranted;
    private bool isPurchaseRestoreInProgress;
    private bool waitingForRestoreFetch;

    private void Start()
    {
#if UNITY_EDITOR || UNITY_ANDROID || UNITY_IOS || UNITY_STANDALONE_OSX
        store = UnityIAPServices.StoreController();
        store.OnStoreConnected += OnStoreConnected;
        store.OnStoreDisconnected += OnStoreDisconnected;
        store.OnProductsFetched += OnProductsFetched;
        store.OnProductsFetchFailed += OnProductsFetchFailed;
        store.OnPurchasesFetched += OnPurchasesFetched;
        store.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
        store.OnPurchasePending += OnPurchasePending;
        store.OnPurchaseConfirmed += OnPurchaseConfirmed;
        store.OnPurchaseFailed += OnPurchaseFailed;
        store.OnPurchaseDeferred += OnPurchaseDeferred;

        ConnectToStore();
#else
        Debug.Log("In-app purchases are not supported on this platform.");
#endif
    }

    private async void ConnectToStore()
    {
        if (store == null || isConnected || isConnecting)
            return;

        isConnecting = true;
        try
        {
            await store.Connect();
        }
        catch (Exception exception)
        {
            Debug.LogError("Could not connect to the purchase store: " + exception);
        }
        finally
        {
            isConnecting = false;
        }
    }

    private void OnDestroy()
    {
        if (store == null)
            return;

        store.OnStoreConnected -= OnStoreConnected;
        store.OnStoreDisconnected -= OnStoreDisconnected;
        store.OnProductsFetched -= OnProductsFetched;
        store.OnProductsFetchFailed -= OnProductsFetchFailed;
        store.OnPurchasesFetched -= OnPurchasesFetched;
        store.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
        store.OnPurchasePending -= OnPurchasePending;
        store.OnPurchaseConfirmed -= OnPurchaseConfirmed;
        store.OnPurchaseFailed -= OnPurchaseFailed;
        store.OnPurchaseDeferred -= OnPurchaseDeferred;
    }

    private void OnStoreConnected()
    {
        isConnected = true;
        store.FetchProducts(new List<ProductDefinition>
        {
            new ProductDefinition(UnlimitedCoffeeProductId, ProductType.NonConsumable)
        });
    }

    private void OnStoreDisconnected(StoreConnectionFailureDescription failure)
    {
        isConnected = false;
        unlimitedCoffee = null;
        ProductChanged?.Invoke();
        Debug.LogWarning("Purchase store disconnected: " + failure.Message);
        if (isPurchaseRestoreInProgress)
            FinishRestore("Could not restore purchases: " + failure.Message);
    }

    private void OnProductsFetched(List<Product> products)
    {
        unlimitedCoffee = products.FirstOrDefault(product => product.definition.id == UnlimitedCoffeeProductId);
        ProductChanged?.Invoke();
        if (unlimitedCoffee == null || !unlimitedCoffee.availableToPurchase)
            Debug.LogWarning("Unlimited Coffee is not available from the purchase store.");

        store.FetchPurchases();
    }

    private void OnProductsFetchFailed(ProductFetchFailed failure)
    {
        unlimitedCoffee = null;
        ProductChanged?.Invoke();
        Debug.LogWarning("Could not fetch purchase products: " + failure.FailureReason);
        if (isPurchaseRestoreInProgress)
            FinishRestore("Could not restore purchases. Please try again.");
    }

    private static bool ContainsUnlimitedCoffee(Order order)
    {
        return order.CartOrdered.Items().Any(item => item.Product.definition.id == UnlimitedCoffeeProductId);
    }

    private void OnPurchasesFetched(Orders orders)
    {
        if (orders.ConfirmedOrders.Any(ContainsUnlimitedCoffee) ||
            orders.PendingOrders.Any(ContainsUnlimitedCoffee))
        {
            GrantUnlimitedCoffee();
        }
        else if (unlimitedCoffee != null && unlimitedCoffee.availableToPurchase &&
                 !orders.DeferredOrders.Any(ContainsUnlimitedCoffee))
        {
            unlimitedCoffeeGranted = false;
            coffeeUnlimitedPurchaseInactiveEventChannel.RaiseEvent();
        }

        if (waitingForRestoreFetch)
            FinishRestore(null);
    }

    private void OnPurchasesFetchFailed(PurchasesFetchFailureDescription failure)
    {
        Debug.LogWarning("Could not fetch purchases: " + failure.Message);
        if (waitingForRestoreFetch)
            FinishRestore("Could not restore purchases: " + failure.Message);
    }

    private void OnPurchasePending(PendingOrder order)
    {
        if (!ContainsUnlimitedCoffee(order))
        {
            Debug.LogError("Received a purchase for an unknown product; it will not be confirmed.");
            return;
        }

        GrantUnlimitedCoffee();
        store.ConfirmPurchase(order);
    }

    private void GrantUnlimitedCoffee()
    {
        if (unlimitedCoffeeGranted)
            return;

        coffeeUnlimitedPurchaseEventChannel.RaiseEvent();
        unlimitedCoffeeGranted = true;
    }

    private void OnPurchaseConfirmed(Order order)
    {
        if (order is FailedOrder failed)
            Debug.LogError("Could not confirm purchase: " + failed.FailureReason + " " + failed.Details);
    }

    private void OnPurchaseFailed(FailedOrder order)
    {
        Debug.LogWarning("Purchase failed: " + order.FailureReason + " " + order.Details);
        if (order.FailureReason != PurchaseFailureReason.UserCancelled)
            ShowErrorMessage("The purchase could not be completed. Please try again.");
    }

    private void OnPurchaseDeferred(DeferredOrder order)
    {
        Debug.Log("Purchase is awaiting approval or payment.");
        ShowErrorMessage("Your purchase is awaiting approval or payment.");
    }

    public void BuyUnlimitedCoffee()
    {
        if (!isConnected || unlimitedCoffee == null || !unlimitedCoffee.availableToPurchase)
        {
            if (!isConnected)
                ConnectToStore();
            else
                OnStoreConnected();
            ShowErrorMessage("Unlimited Coffee is currently unavailable. Please try again later.");
            return;
        }

        store.PurchaseProduct(unlimitedCoffee);
    }

    public string GetPriceStringForUnlimitedCoffee()
    {
        return unlimitedCoffee != null && unlimitedCoffee.availableToPurchase
            ? unlimitedCoffee.metadata.localizedPriceString
            : null;
    }

    public bool IsPurchaseRestoreInProgress()
    {
        return isPurchaseRestoreInProgress;
    }

    public void RestorePurchases()
    {
        if (isPurchaseRestoreInProgress)
            return;

        if (!isConnected || unlimitedCoffee == null)
        {
            if (!isConnected)
                ConnectToStore();
            else
                OnStoreConnected();
            ShowErrorMessage("Purchases are currently unavailable. Please try again later.");
            purchaseRestoreDoneChannel.RaiseEvent();
            return;
        }

        isPurchaseRestoreInProgress = true;
        store.RestoreTransactions(OnTransactionsRestored);
    }

    private void OnTransactionsRestored(bool success, string error)
    {
        if (!isPurchaseRestoreInProgress)
            return;

        if (!success)
        {
            FinishRestore("Could not restore purchases: " + error);
            return;
        }

        waitingForRestoreFetch = true;
        store.FetchPurchases();
    }

    private void FinishRestore(string error)
    {
        isPurchaseRestoreInProgress = false;
        waitingForRestoreFetch = false;
        if (!string.IsNullOrEmpty(error))
            ShowErrorMessage(error);
        purchaseRestoreDoneChannel.RaiseEvent();
    }

    private void ShowErrorMessage(string message)
    {
        Debug.LogWarning(message);
        if (errorMsgText != null)
            errorMsgText.text = message;
        if (errorScreen != null)
            errorScreen.SetActive(true);
    }
}

using UnityEngine;
using UnityEngine.UI;

public class BuyCoffeeButton : MonoBehaviour
{
    public IAP iap;
    public Text text;

    void OnEnable()
    {
        iap.ProductChanged += UpdatePrice;
        UpdatePrice();
    }

    void OnDisable()
    {
        iap.ProductChanged -= UpdatePrice;
    }

    private void UpdatePrice()
    {
        string price = iap.GetPriceStringForUnlimitedCoffee();
        text.text = string.IsNullOrEmpty(price) ? "Unlimited - unavailable" : "Unlimited - " + price;
    }
}

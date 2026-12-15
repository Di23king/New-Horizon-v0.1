using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemQuantity;

    public void Setup(InventorySlot slot)
    {
        if (slot == null || slot.Item == null || slot.Quantity <= 0)
        {
            Clear();
            return;
        }

        Sprite icon = slot.Item.Icon;

        itemIcon.sprite = icon;
        itemIcon.enabled = icon != null;

        itemQuantity.text = slot.Quantity > 1
            ? slot.Quantity.ToString()
            : string.Empty;
    }

    public void Clear()
    {
        itemIcon.sprite = null;
        itemIcon.enabled = false;
        itemQuantity.text = string.Empty;
    }

}
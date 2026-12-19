using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class InventorySlotUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [Header("UI References")]
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemQuantity;

    private PlayerInventory inventory;
    private int slotIndex;

    public void Initialize(PlayerInventory playerInventory, int index)
    {
        inventory = playerInventory;
        slotIndex = index;
    }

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
    public void OnBeginDrag(PointerEventData eventData)
    {
    }

    public void OnDrag(PointerEventData eventData)
    {
    }

    public void OnEndDrag(PointerEventData eventData)
    {
    }

    public void OnDrop(PointerEventData eventData)
    {
        InventorySlotUI draggedSlot =
            eventData.pointerDrag != null
            ? eventData.pointerDrag.GetComponent<InventorySlotUI>()
            : null;

        if (draggedSlot == null || draggedSlot == this)
            return;

        if (inventory == null || draggedSlot.inventory == null)
            return;

        inventory.SwapSlots(slotIndex, draggedSlot.slotIndex);
    }
}
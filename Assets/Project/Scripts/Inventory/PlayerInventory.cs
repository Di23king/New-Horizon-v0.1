using System;
using System.Text;
using UnityEngine;

public class PlayerInventory : MonoBehaviour, IItemContainer
{
    [Header("Settings")]
    [SerializeField, Min(1)] private int slotCount = 30;
    [SerializeField] private bool logOperations = true;

    [Header("Starting Items")]
    [SerializeField] private ItemDefinition startingItem;
    [SerializeField, Min(1)] private int startingAmount = 1;

    [Header("Slots (создаются при запуске, только для просмотра)")]
    [SerializeField] private InventorySlot[] slots;

    [Header("Debug (меню ⋮ у компонента)")]
    [SerializeField] private ItemDefinition debugItem;
    [SerializeField, Min(1)] private int debugAmount = 1;

    public event Action InventoryChanged;

    public Func<ItemDefinition, int, int> OverflowHandler { get; set; }

    event Action IItemContainer.ContentsChanged
    {
        add { InventoryChanged += value; }
        remove { InventoryChanged -= value; }
    }

    public int SlotCount => slots != null ? slots.Length : slotCount;

    public bool CanPlace(int index, ItemDefinition item)
    {
        return index >= 0 && index < SlotCount && item != null;
    }

    public void NotifyChanged()
    {
        InventoryChanged?.Invoke();
    }

    private void Awake()
    {
        BuildSlots();

        if (startingItem != null)
            AddItem(startingItem, startingAmount);
    }

    private void BuildSlots()
    {
        slots = new InventorySlot[Mathf.Max(1, slotCount)];

        for (int i = 0; i < slots.Length; i++)
            slots[i] = new InventorySlot();
    }

    private void EnsureSlots()
    {
        if (slots == null || slots.Length == 0)
            BuildSlots();
    }

    public InventorySlot GetSlot(int index)
    {
        EnsureSlots();

        if (index < 0 || index >= slots.Length)
            return null;

        return slots[index];
    }

    public int AddItem(ItemDefinition item, int amount)
    {
        EnsureSlots();

        if (item == null)
        {
            Debug.LogWarning("[Inventory] AddItem: предмет не задан.", this);
            return Mathf.Max(0, amount);
        }

        if (amount <= 0)
            return 0;

        int remaining = amount;
        int maxStack = item.MaxStackSize;

        // Заполняем существующие стопки.
        for (int i = 0; i < slots.Length && remaining > 0; i++)
        {
            InventorySlot slot = slots[i];

            if (slot.IsEmpty || slot.Item != item || slot.Data != null)
                continue;

            int space = maxStack - slot.Quantity;

            if (space <= 0)
                continue;

            int toAdd = Mathf.Min(space, remaining);

            slot.Set(item, slot.Quantity + toAdd);
            remaining -= toAdd;
        }

        // Занимаем свободные слоты.
        for (int i = 0; i < slots.Length && remaining > 0; i++)
        {
            InventorySlot slot = slots[i];

            if (!slot.IsEmpty)
                continue;

            int toAdd = Mathf.Min(maxStack, remaining);

            slot.Set(item, toAdd);
            remaining -= toAdd;
        }

        // Передаём остаток в рюкзак.
        if (remaining > 0 && OverflowHandler != null)
        {
            remaining = Mathf.Clamp(
                OverflowHandler(item, remaining),
                0,
                remaining
            );
        }

        int added = amount - remaining;

        if (added > 0)
            InventoryChanged?.Invoke();

        if (logOperations)
        {
            if (remaining == 0)
                Debug.Log($"[Inventory] Добавлено: {item.DisplayName} x{added}.", this);
            else if (added > 0)
                Debug.Log($"[Inventory] Добавлено частично: {item.DisplayName} x{added} из {amount}. Не поместилось: {remaining}.", this);
            else
                Debug.Log($"[Inventory] Инвентарь полон: {item.DisplayName} x{amount} не добавлен.", this);
        }

        return remaining;
    }

    public bool RemoveItem(ItemDefinition item, int amount)
    {
        EnsureSlots();

        if (item == null || amount <= 0)
            return false;

        int total = GetItemCount(item);

        if (total < amount)
        {
            if (logOperations)
                Debug.Log($"[Inventory] Не удалось убрать: {item.DisplayName} x{amount} (есть только {total}).", this);

            return false;
        }

        int remaining = amount;

        for (int i = slots.Length - 1; i >= 0 && remaining > 0; i--)
        {
            InventorySlot slot = slots[i];

            if (slot.IsEmpty || slot.Item != item || slot.Data != null)
                continue;

            int toRemove = Mathf.Min(slot.Quantity, remaining);
            int left = slot.Quantity - toRemove;

            if (left <= 0)
                slot.Clear();
            else
                slot.Set(item, left);

            remaining -= toRemove;
        }

        if (remaining > 0)
            return false;

        InventoryChanged?.Invoke();

        if (logOperations)
            Debug.Log($"[Inventory] Убрано: {item.DisplayName} x{amount}. Осталось: {total - amount}.", this);

        return true;
    }

    public bool TryConsumeFromSlot(InventorySlot slot, ItemDefinition expectedItem, int amount = 1)
    {
        EnsureSlots();

        if (slot == null || expectedItem == null || amount <= 0)
            return false;

        if (slot.IsEmpty || slot.Item != expectedItem || slot.Quantity < amount)
            return false;

        if (Array.IndexOf(slots, slot) < 0)
            return false;

        int left = slot.Quantity - amount;

        if (left <= 0)
            slot.Clear();
        else
            slot.Set(expectedItem, left);

        InventoryChanged?.Invoke();

        if (logOperations)
            Debug.Log($"[Inventory] Использовано: {expectedItem.DisplayName} x{amount}. Осталось в слоте: {Mathf.Max(0, left)}.", this);

        return true;
    }

    public int GetItemCount(ItemDefinition item)
    {
        EnsureSlots();

        if (item == null)
            return 0;

        int count = 0;

        for (int i = 0; i < slots.Length; i++)
        {
            InventorySlot slot = slots[i];

            if (!slot.IsEmpty && slot.Item == item)
                count += slot.Quantity;
        }

        return count;
    }

    public bool HasItem(ItemDefinition item, int amount = 1)
    {
        if (item == null)
            return false;

        return GetItemCount(item) >= Mathf.Max(1, amount);
    }

    public int GetFreeSpaceFor(ItemDefinition item)
    {
        EnsureSlots();

        if (item == null)
            return 0;

        int maxStack = item.MaxStackSize;
        int space = 0;

        for (int i = 0; i < slots.Length; i++)
        {
            InventorySlot slot = slots[i];

            if (slot.IsEmpty)
                space += maxStack;
            else if (slot.Item == item && slot.Data == null)
                space += Mathf.Max(0, maxStack - slot.Quantity);
        }

        return space;
    }

    public bool SwapSlots(int firstIndex, int secondIndex)
    {
        EnsureSlots();

        if (firstIndex < 0 || firstIndex >= slots.Length ||
            secondIndex < 0 || secondIndex >= slots.Length ||
            firstIndex == secondIndex)
            return false;

        InventorySlot first = slots[firstIndex];
        InventorySlot second = slots[secondIndex];

        ItemDefinition firstItem = first.Item;
        int firstQuantity = first.Quantity;
        ItemInstanceData firstData = first.Data;

        first.Assign(second.Item, second.Quantity, second.Data);
        second.Assign(firstItem, firstQuantity, firstData);

        InventoryChanged?.Invoke();
        return true;
    }

    // ---------- Debug ----------

    [ContextMenu("Debug: Log Contents")]
    private void DebugLogContents()
    {
        EnsureSlots();

        StringBuilder builder = new StringBuilder();
        builder.AppendLine($"[Inventory] Содержимое ({slots.Length} слотов):");

        for (int i = 0; i < slots.Length; i++)
        {
            InventorySlot slot = slots[i];

            if (slot.IsEmpty)
                builder.AppendLine($"  [{i + 1}] пусто");
            else
                builder.AppendLine($"  [{i + 1}] {slot.Item.DisplayName} x{slot.Quantity} (макс. {slot.Item.MaxStackSize})");
        }

        Debug.Log(builder.ToString(), this);
    }

    [ContextMenu("Debug: Add Item")]
    private void DebugAddItem()
    {
        int remainder = AddItem(debugItem, debugAmount);
        Debug.Log($"[Inventory] Debug AddItem: не поместилось {remainder}.", this);
    }

    [ContextMenu("Debug: Remove Item")]
    private void DebugRemoveItem()
    {
        bool removed = RemoveItem(debugItem, debugAmount);
        Debug.Log($"[Inventory] Debug RemoveItem: {(removed ? "успешно" : "не удалось")}.", this);
    }

    [ContextMenu("Debug: Check Count and Has")]
    private void DebugCheckCount()
    {
        if (debugItem == null)
        {
            Debug.LogWarning("[Inventory] Debug: назначьте Debug Item.", this);
            return;
        }

        Debug.Log(
            $"[Inventory] {debugItem.DisplayName}: всего {GetItemCount(debugItem)}, " +
            $"HasItem(x{debugAmount}) = {HasItem(debugItem, debugAmount)}, " +
            $"ещё поместится: {GetFreeSpaceFor(debugItem)}.",
            this);
    }
}
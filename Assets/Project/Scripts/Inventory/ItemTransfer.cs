using UnityEngine;

/// <summary>
/// Перенос предметов между контейнерами.
/// Данные экземпляра переносятся вместе с предметом.
/// </summary>
public static class ItemTransfer
{
    public static bool TryTransfer(IItemContainer from, int fromIndex, IItemContainer to, int toIndex)
    {
        if (from == null || to == null)
            return false;

        InventorySlot a = from.GetSlot(fromIndex);
        InventorySlot b = to.GetSlot(toIndex);

        if (a == null || b == null || ReferenceEquals(a, b))
            return false;

        if (a.IsEmpty && b.IsEmpty)
            return false;

        if (!a.IsEmpty && !to.CanPlace(toIndex, a.Item))
            return false;

        if (!b.IsEmpty && !from.CanPlace(fromIndex, b.Item))
            return false;

        if (TryMerge(a, b))
        {
            NotifyBoth(from, to);
            return true;
        }

        ItemDefinition aItem = a.Item;
        int aQuantity = a.Quantity;
        ItemInstanceData aData = a.Data;

        a.Assign(b.Item, b.Quantity, b.Data);
        b.Assign(aItem, aQuantity, aData);

        NotifyBoth(from, to);
        return true;
    }

    public static int AddToContainer(IItemContainer container, ItemDefinition item, int amount)
    {
        if (container == null || item == null || amount <= 0)
            return Mathf.Max(0, amount);

        int remaining = amount;
        int maxStack = item.MaxStackSize;
        int count = container.SlotCount;

        for (int i = 0; i < count && remaining > 0; i++)
        {
            InventorySlot slot = container.GetSlot(i);

            if (slot == null || slot.IsEmpty || slot.Item != item || !container.CanPlace(i, item))
                continue;

            int space = maxStack - slot.Quantity;

            if (space <= 0)
                continue;

            int toAdd = Mathf.Min(space, remaining);
            slot.Set(item, slot.Quantity + toAdd);
            remaining -= toAdd;
        }

        for (int i = 0; i < count && remaining > 0; i++)
        {
            InventorySlot slot = container.GetSlot(i);

            if (slot == null || !slot.IsEmpty || !container.CanPlace(i, item))
                continue;

            int toAdd = Mathf.Min(maxStack, remaining);
            slot.Set(item, toAdd);
            remaining -= toAdd;
        }

        if (remaining < amount)
            container.NotifyChanged();

        return remaining;
    }

    private static bool TryMerge(InventorySlot source, InventorySlot target)
    {
        if (source.IsEmpty || target.IsEmpty || source.Item != target.Item)
            return false;

        if (source.Data != null || target.Data != null)
            return false;

        ItemDefinition item = source.Item;
        int space = item.MaxStackSize - target.Quantity;

        if (item.MaxStackSize <= 1 || space <= 0)
            return false;

        int moved = Mathf.Min(space, source.Quantity);
        int left = source.Quantity - moved;

        target.Set(item, target.Quantity + moved);

        if (left <= 0)
            source.Clear();
        else
            source.Set(item, left);

        return true;
    }

    private static void NotifyBoth(IItemContainer from, IItemContainer to)
    {
        from.NotifyChanged();

        if (!ReferenceEquals(from, to))
            to.NotifyChanged();
    }
}
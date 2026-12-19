using System;

public interface IItemContainer
{
    int SlotCount { get; }

    InventorySlot GetSlot(int index);

    bool CanPlace(int index, ItemDefinition item);

    void NotifyChanged();

    event Action ContentsChanged;
}
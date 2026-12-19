using System;
using UnityEngine;

/// <summary>
/// Содержимое одного конкретного рюкзака.
/// </summary>
[Serializable]
public class BackpackData : ItemInstanceData
{
    [SerializeField] private string id;
    [SerializeField] private int capacity;
    [SerializeField] private InventorySlot[] slots;

    public string Id => id;
    public int Capacity => capacity;

    public BackpackData(int capacity)
    {
        id = Guid.NewGuid().ToString("N");
        this.capacity = Mathf.Max(1, capacity);
        BuildSlots(this.capacity);
    }

    public InventorySlot GetSlot(int index)
    {
        if (slots == null || index < 0 || index >= slots.Length)
            return null;

        return slots[index];
    }

    public bool IsEmpty
    {
        get
        {
            if (slots == null)
                return true;

            for (int i = 0; i < slots.Length; i++)
                if (!slots[i].IsEmpty)
                    return false;

            return true;
        }
    }

    public void GrowTo(int newCapacity)
    {
        if (slots == null)
        {
            capacity = Mathf.Max(1, newCapacity);
            BuildSlots(capacity);
            return;
        }

        if (newCapacity <= slots.Length)
            return;

        InventorySlot[] grown = new InventorySlot[newCapacity];

        for (int i = 0; i < grown.Length; i++)
            grown[i] = i < slots.Length ? slots[i] : new InventorySlot();

        slots = grown;
        capacity = newCapacity;
    }

    private void BuildSlots(int count)
    {
        slots = new InventorySlot[count];

        for (int i = 0; i < count; i++)
            slots[i] = new InventorySlot();
    }
}
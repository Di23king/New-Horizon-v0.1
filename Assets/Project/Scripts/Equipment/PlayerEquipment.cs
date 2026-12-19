using System;
using UnityEngine;

public class PlayerEquipment : MonoBehaviour, IItemContainer
{
    [Header("Слоты экипировки")]
    [SerializeField] private InventorySlot[] slots;

    public event Action ContentsChanged;

    public int SlotCount => EquipmentRules.SlotCount;

    private void Awake()
    {
        EnsureSlots();
    }

    private void EnsureSlots()
    {
        if (slots != null && slots.Length == EquipmentRules.SlotCount)
            return;

        slots = new InventorySlot[EquipmentRules.SlotCount];

        for (int i = 0; i < slots.Length; i++)
            slots[i] = new InventorySlot();
    }

    public InventorySlot GetSlot(int index)
    {
        EnsureSlots();

        if (index < 0 || index >= slots.Length)
            return null;

        return slots[index];
    }

    public InventorySlot GetSlot(EquipmentSlotType type)
    {
        return GetSlot((int)type);
    }

    public ItemDefinition GetEquipped(EquipmentSlotType type)
    {
        InventorySlot slot = GetSlot(type);
        return slot == null || slot.IsEmpty ? null : slot.Item;
    }

    public bool CanPlace(int index, ItemDefinition item)
    {
        if (index < 0 || index >= EquipmentRules.SlotCount)
            return false;

        if (item == null)
            return true;

        EquippableItemDefinition equippable = item as EquippableItemDefinition;

        return equippable != null &&
               equippable.Category == EquipmentRules.RequiredCategory((EquipmentSlotType)index);
    }

    public void NotifyChanged()
    {
        ContentsChanged?.Invoke();
    }
}
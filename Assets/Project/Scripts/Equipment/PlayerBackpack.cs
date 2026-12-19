using System;
using UnityEngine;

/// <summary>
/// Хранилище надетого рюкзака как контейнер слотов.
/// </summary>
public class PlayerBackpack : MonoBehaviour, IItemContainer
{
    [Header("References")]
    [SerializeField] private PlayerEquipment equipment;
    [SerializeField] private PlayerInventory inventory;

    private BackpackData activeData;
    private BackpackItemDefinition activeDefinition;

    public event Action ActiveBackpackChanged;
    public event Action ContentsChanged;

    public bool HasBackpack => activeData != null;
    public BackpackItemDefinition Definition => activeDefinition;
    public BackpackData Data => activeData;
    public int SlotCount => activeData != null ? activeData.Capacity : 0;

    private void Awake()
    {
        Resolve();
    }

    private void OnEnable()
    {
        Resolve();

        if (equipment != null)
            equipment.ContentsChanged += Reevaluate;

        if (inventory != null)
            inventory.OverflowHandler = AddItem;

        Reevaluate();
    }

    private void OnDisable()
    {
        if (equipment != null)
            equipment.ContentsChanged -= Reevaluate;

        if (inventory != null &&
            inventory.OverflowHandler == (Func<ItemDefinition, int, int>)AddItem)
        {
            inventory.OverflowHandler = null;
        }
    }

    private void Resolve()
    {
        if (equipment == null)
            equipment = GetComponent<PlayerEquipment>();

        if (equipment == null)
            equipment = FindAnyObjectByType<PlayerEquipment>();

        if (inventory == null)
            inventory = GetComponent<PlayerInventory>();

        if (inventory == null)
            inventory = FindAnyObjectByType<PlayerInventory>();

        if (equipment == null)
            Debug.LogError("[PlayerBackpack] Не найден PlayerEquipment.", this);
    }

    public InventorySlot GetSlot(int index)
    {
        return activeData != null ? activeData.GetSlot(index) : null;
    }

    public bool CanPlace(int index, ItemDefinition item)
    {
        if (activeData == null || index < 0 || index >= activeData.Capacity)
            return false;

        return !(item is BackpackItemDefinition);
    }

    public void NotifyChanged()
    {
        ContentsChanged?.Invoke();
    }

    public int AddItem(ItemDefinition item, int amount)
    {
        if (activeData == null)
            return Mathf.Max(0, amount);

        return ItemTransfer.AddToContainer(this, item, amount);
    }

    public int CountUsedSlots()
    {
        int used = 0;

        for (int i = 0; i < SlotCount; i++)
        {
            InventorySlot slot = GetSlot(i);

            if (slot != null && !slot.IsEmpty)
                used++;
        }

        return used;
    }

    private void Reevaluate()
    {
        BackpackData data = null;
        BackpackItemDefinition definition = null;

        InventorySlot slot = equipment != null
            ? equipment.GetSlot(EquipmentSlotType.Backpack)
            : null;

        if (slot != null && !slot.IsEmpty &&
            slot.Item is BackpackItemDefinition backpackItem)
        {
            definition = backpackItem;
            data = slot.Data as BackpackData;

            if (data == null)
            {
                data = (BackpackData)backpackItem.CreateInstanceData();
                slot.SetData(data);
            }
            else
            {
                data.GrowTo(backpackItem.Capacity);
            }
        }

        if (ReferenceEquals(data, activeData))
            return;

        activeData = data;
        activeDefinition = definition;
        ActiveBackpackChanged?.Invoke();
    }

}
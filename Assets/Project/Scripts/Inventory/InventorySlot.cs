using System;
using UnityEngine;

[Serializable]
public class InventorySlot
{
    [SerializeField] private ItemDefinition item;
    [SerializeField] private int quantity;
    [SerializeReference] private ItemInstanceData data;

    public ItemDefinition Item => item;
    public int Quantity => quantity;
    public ItemInstanceData Data => data;

    public bool IsEmpty => item == null || quantity <= 0;

    public void Set(ItemDefinition newItem, int newQuantity)
    {
        if (newItem == null || newQuantity <= 0)
        {
            Clear();
            return;
        }

        if (item != newItem)
            data = newItem.CreateInstanceData();

        item = newItem;
        quantity = newQuantity;
    }

    public void Assign(ItemDefinition newItem, int newQuantity, ItemInstanceData newData)
    {
        if (newItem == null || newQuantity <= 0)
        {
            Clear();
            return;
        }

        item = newItem;
        quantity = newQuantity;
        data = newData;
    }

    public void SetData(ItemInstanceData newData)
    {
        data = newData;
    }

    public void Clear()
    {
        item = null;
        quantity = 0;
        data = null;
    }
}
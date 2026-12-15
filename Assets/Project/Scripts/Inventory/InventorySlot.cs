using System;
using UnityEngine;

[Serializable]
public class InventorySlot
{
    [SerializeField] private ItemDefinition item;
    [SerializeField] private int quantity;

    public ItemDefinition Item => item;
    public int Quantity => quantity;
    public bool IsEmpty => item == null || quantity <= 0;

    internal void Set(ItemDefinition newItem, int newQuantity)
    {
        item = newItem;
        quantity = newQuantity;
    }

    internal void Clear()
    {
        item = null;
        quantity = 0;
    }
}
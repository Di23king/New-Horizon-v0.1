using System;
using UnityEngine;

/// <summary>
/// Состояние хотбара: какой слот выбран.
/// Хотбар не хранит предметы: слот хотбара N — это слот N основного инвентаря.
/// Ничего не знает ни о вводе, ни о UI.
/// Вешается на корневой объект Player (рядом с PlayerInventory).
/// </summary>
public class PlayerHotbar : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Инвентарь игрока. Если пусто, берётся с этого же объекта.")]
    [SerializeField] private PlayerInventory playerInventory;

    [Header("Settings")]
    [Tooltip("Сколько первых слотов инвентаря входит в хотбар.")]
    [SerializeField, Range(1, 9)] private int hotbarSize = 9;

    [Tooltip("Перескакивать с последнего слота на первый и наоборот.")]
    [SerializeField] private bool wrapAround = true;

    [Header("Debug")]
    [SerializeField] private bool logSelection;

    // Хранится отдельно от содержимого инвентаря.
    private int selectedIndex;

    /// <summary>Вызывается при смене выбранного слота. Параметр — новый индекс (с нуля).</summary>
    public event Action<int> SelectedSlotChanged;

    /// <summary>Индекс выбранного слота (с нуля).</summary>
    public int SelectedIndex => selectedIndex;

    /// <summary>Число слотов хотбара (не больше размера инвентаря).</summary>
    public int SlotCount
    {
        get
        {
            if (playerInventory == null)
                return hotbarSize;

            return Mathf.Min(hotbarSize, playerInventory.SlotCount);
        }
    }

    /// <summary>Выбранный слот инвентаря (только чтение) или null.</summary>
    public InventorySlot SelectedSlot => GetSlot(selectedIndex);

    private void Awake()
    {
        if (playerInventory == null)
            playerInventory = GetComponent<PlayerInventory>();

        if (playerInventory == null)
            Debug.LogError("[PlayerHotbar] Не найден PlayerInventory.", this);

        selectedIndex = Mathf.Clamp(selectedIndex, 0, Mathf.Max(0, SlotCount - 1));
    }

    /// <summary>
    /// Слот хотбара по индексу. Это тот же объект слота, что и в инвентаре,
    /// а не копия. Индекс вне хотбара даёт null.
    /// </summary>
    public InventorySlot GetSlot(int hotbarIndex)
    {
        if (playerInventory == null || hotbarIndex < 0 || hotbarIndex >= SlotCount)
            return null;

        return playerInventory.GetSlot(ToInventoryIndex(hotbarIndex));
    }

    /// <summary>Выбирает слот. Возвращает false, если индекс вне хотбара.</summary>
    public bool SelectSlot(int index)
    {
        if (index < 0 || index >= SlotCount)
            return false;

        if (index == selectedIndex)
            return true;

        selectedIndex = index;

        if (logSelection)
            LogSelection();

        SelectedSlotChanged?.Invoke(selectedIndex);
        return true;
    }

    public void SelectNext()
    {
        Step(1);
    }

    public void SelectPrevious()
    {
        Step(-1);
    }

    // Единственное место, где индекс хотбара превращается в индекс инвентаря.
    private int ToInventoryIndex(int hotbarIndex)
    {
        return hotbarIndex;
    }

    private void Step(int direction)
    {
        int count = SlotCount;

        if (count <= 1)
            return;

        int next = selectedIndex + direction;

        if (wrapAround)
            next = ((next % count) + count) % count;
        else
            next = Mathf.Clamp(next, 0, count - 1);

        SelectSlot(next);
    }

    private void LogSelection()
    {
        InventorySlot slot = GetSlot(selectedIndex);

        string content = slot == null || slot.IsEmpty
            ? "пусто"
            : $"{slot.Item.DisplayName} x{slot.Quantity}";

        Debug.Log($"[Hotbar] Выбран слот {selectedIndex + 1}: {content}.", this);
    }
}
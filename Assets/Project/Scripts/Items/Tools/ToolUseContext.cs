using UnityEngine;

/// <summary>
/// Данные для применения инструмента.
/// </summary>
public readonly struct ToolUseContext
{
    public readonly GameObject User;
    public readonly Transform ViewOrigin;      // камера игрока (может быть null)
    public readonly ToolItemDefinition Tool;
    public readonly InventorySlot Slot;
    public readonly PlayerInventory Inventory;
    public readonly PlayerSurvival Survival;

    public ToolUseContext(
        GameObject user,
        Transform viewOrigin,
        ToolItemDefinition tool,
        InventorySlot slot,
        PlayerInventory inventory,
        PlayerSurvival survival)
    {
        User = user;
        ViewOrigin = viewOrigin;
        Tool = tool;
        Slot = slot;
        Inventory = inventory;
        Survival = survival;
    }
}

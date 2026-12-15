using UnityEngine;

/// <summary>
/// Всё, что нужно предмету, чтобы применить себя к игроку.
/// </summary>
public readonly struct ItemUseContext
{
    public readonly GameObject User;
    public readonly PlayerSurvival Survival;
    public readonly PlayerInventory Inventory;

    public ItemUseContext(GameObject user, PlayerSurvival survival, PlayerInventory inventory)
    {
        User = user;
        Survival = survival;
        Inventory = inventory;
    }
}

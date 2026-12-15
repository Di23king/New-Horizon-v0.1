using UnityEngine;

/// <summary>
/// Еда, напитки и медицина. Любое сочетание эффектов:
/// ненулевые значения применяются одновременно.
/// </summary>
[CreateAssetMenu(fileName = "NewConsumable", menuName = "NEW HORIZON/Items/Consumable", order = 1)]
public class ConsumableItemDefinition : UsableItemDefinition
{
    [Header("Effects (в единицах показателя, 0 = не влияет)")]
    [SerializeField, Min(0f)] private float restoreHealth;
    [SerializeField, Min(0f)] private float restoreHunger;
    [SerializeField, Min(0f)] private float restoreThirst;
    [SerializeField, Min(0f)] private float restoreStamina;

    public float RestoreHealth => restoreHealth;
    public float RestoreHunger => restoreHunger;
    public float RestoreThirst => restoreThirst;
    public float RestoreStamina => restoreStamina;

    public override bool ConsumeOnUse => true;

    public override bool CanUse(in ItemUseContext context, out string failReason)
    {
        failReason = null;

        PlayerSurvival survival = context.Survival;

        if (survival == null)
        {
            failReason = "у игрока нет PlayerSurvival";
            return false;
        }

        if (survival.IsDead)
        {
            failReason = "игрок мёртв";
            return false;
        }

        if (restoreHealth <= 0f && restoreHunger <= 0f &&
            restoreThirst <= 0f && restoreStamina <= 0f)
        {
            failReason = "у предмета не заданы эффекты";
            return false;
        }

        // Успех, если хотя бы один эффект что-то изменит.
        if (restoreHealth > 0f && survival.NeedsHealth) return true;
        if (restoreHunger > 0f && survival.NeedsHunger) return true;
        if (restoreThirst > 0f && survival.NeedsThirst) return true;
        if (restoreStamina > 0f && survival.NeedsStamina) return true;

        failReason = "нечего восстанавливать";
        return false;
    }

    public override void ApplyUse(in ItemUseContext context)
    {
        PlayerSurvival survival = context.Survival;

        if (survival == null)
            return;

        if (restoreHealth > 0f && survival.NeedsHealth) survival.Heal(restoreHealth);
        if (restoreHunger > 0f && survival.NeedsHunger) survival.RestoreHunger(restoreHunger);
        if (restoreThirst > 0f && survival.NeedsThirst) survival.RestoreThirst(restoreThirst);
        if (restoreStamina > 0f && survival.NeedsStamina) survival.RestoreStamina(restoreStamina);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        itemType = ItemType.Consumable;
        base.OnValidate();
    }
#endif
}

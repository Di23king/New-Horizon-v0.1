using UnityEngine;

/// <summary>ќбычное снар€жение: головной убор, брон€, дополнительное снар€жение (фонарь, баллон и т.п.).</summary>
[CreateAssetMenu(fileName = "NewGear", menuName = "NEW HORIZON/Items/Gear (Head, Armor, Extra)", order = 2)]
public class GearItemDefinition : EquippableItemDefinition
{
    [Header("Equipment")]
    [Tooltip("Head Ч слот головы, Armor Ч брон€, Extra Ч любой из двух дополнительных слотов.")]
    [SerializeField] private EquipmentCategory category = EquipmentCategory.Extra;

    public override EquipmentCategory Category =>
        category == EquipmentCategory.Backpack ? EquipmentCategory.Extra : category;

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();

        // –юкзаки делаютс€ отдельным типом предмета (BackpackItemDefinition).
        if (category == EquipmentCategory.Backpack)
            category = EquipmentCategory.Extra;
    }
#endif
}
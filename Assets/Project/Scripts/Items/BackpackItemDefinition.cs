using UnityEngine;

/// <summary>
/// Рюкзак. Описывает тип рюкзака (ёмкость). Содержимое конкретного рюкзака хранится
/// в BackpackData на слоте с предметом, поэтому два рюкзака одного типа не делят вещи.
/// </summary>
[CreateAssetMenu(fileName = "NewBackpack", menuName = "NEW HORIZON/Items/Backpack", order = 1)]
public class BackpackItemDefinition : EquippableItemDefinition
{
    /// <summary>Максимум: 3 ряда по 9 слотов — больше не помещается над хотбаром.</summary>
    public const int MaxCapacity = 27;

    [Header("Backpack")]
    [Tooltip("Количество слотов хранения. Для уже существующих рюкзаков ёмкость может только расти.")]
    [SerializeField, Range(1, MaxCapacity)] private int capacity = 12;

    public int Capacity => Mathf.Clamp(capacity, 1, MaxCapacity);

    public override EquipmentCategory Category => EquipmentCategory.Backpack;

    public override ItemInstanceData CreateInstanceData() => new BackpackData(Capacity);
}
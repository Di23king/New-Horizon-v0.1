/// <summary>
/// Базовый класс предметов, которые надеваются в слоты экипировки.
/// Надеваемые предметы не стакаются.
/// </summary>
public abstract class EquippableItemDefinition : ItemDefinition
{
    public abstract EquipmentCategory Category { get; }

    public override int MaxStackSize => 1;

}
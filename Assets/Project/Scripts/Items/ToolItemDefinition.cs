using UnityEngine;

/// <summary>
/// Данные инструмента. Сама механика живёт в ToolActionBase-обработчиках на игроке.
/// </summary>
[CreateAssetMenu(fileName = "NewTool", menuName = "NEW HORIZON/Items/Tool", order = 2)]
public class ToolItemDefinition : ItemDefinition
{
    [Header("Tool")]
    [SerializeField] private ToolType toolType = ToolType.None;

    [Tooltip("Дальность действия, метры.")]
    [SerializeField, Min(0.1f)] private float useRange = 3f;

    [Tooltip("Пауза между применениями, секунды.")]
    [SerializeField, Min(0f)] private float useCooldown = 0.6f;

    [Tooltip("Множитель эффективности (для будущих механик).")]
    [SerializeField, Min(0f)] private float efficiency = 1f;

    public ToolType ToolType => toolType;
    public float UseRange => useRange;
    public float UseCooldown => useCooldown;
    public float Efficiency => efficiency;

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        itemType = ItemType.Tool;
        base.OnValidate();
    }
#endif
}

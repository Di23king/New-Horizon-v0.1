using UnityEngine;

/// <summary>
/// Базовый класс предметов, которые применяются по ЛКМ из хотбара.
/// Сам предмет только описывает ЧТО происходит (CanUse / ApplyUse).
/// КОГДА и при каких условиях — решает PlayerItemUser.
/// </summary>
public abstract class UsableItemDefinition : ItemDefinition
{
    [Header("Use")]
    [Tooltip("Время использования, секунды. 0 — мгновенно.")]
    [SerializeField, Min(0f)] private float useTime = 1f;

    public float UseTime => Mathf.Max(0f, useTime);

    /// <summary>Списывается ли 1 предмет из слота при успешном использовании.</summary>
    public virtual bool ConsumeOnUse => true;

    /// <summary>
    /// Можно ли применить предмет прямо сейчас. Не должна ничего менять.
    /// Если false — предмет не расходуется.
    /// </summary>
    public abstract bool CanUse(in ItemUseContext context, out string failReason);

    /// <summary>
    /// Применяет эффект. Вызывается только после успешного CanUse
    /// и после списания предмета.
    /// </summary>
    public abstract void ApplyUse(in ItemUseContext context);
}

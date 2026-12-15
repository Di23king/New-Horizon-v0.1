using UnityEngine;

/// <summary>
/// Заглушка: ничего не делает, только пишет в консоль.
/// Добавьте по одному на каждый вид инструмента, пока нет настоящей механики,
/// затем замените на свой наследник ToolActionBase.
/// </summary>
public class PlaceholderToolAction : ToolActionBase
{
    [SerializeField] private ToolType toolType = ToolType.Axe;
    [SerializeField] private bool logUse = true;

    public override ToolType ToolType => toolType;

    public override void Use(in ToolUseContext context)
    {
        if (logUse)
            Debug.Log($"[Tools] {toolType}: механика пока не реализована.", this);
    }
}

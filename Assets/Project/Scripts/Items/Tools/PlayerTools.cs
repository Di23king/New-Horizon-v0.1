using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Реестр обработчиков инструментов игрока. Ввод не читает:
/// его вызывает PlayerItemUser. Вешается на Player.
/// </summary>
public class PlayerTools : MonoBehaviour
{
    [SerializeField] private bool logMissingHandler = true;

    private readonly Dictionary<ToolType, ToolActionBase> handlers = new Dictionary<ToolType, ToolActionBase>();
    private float nextUseTime;

    private void Awake()
    {
        foreach (ToolActionBase handler in GetComponentsInChildren<ToolActionBase>(true))
        {
            RegisterHandler(handler);
            Debug.Log($"[Tools] Зарегистрирован обработчик: {handler.ToolType}", handler);
        }
    }

    public void RegisterHandler(ToolActionBase handler)
    {
        if (handler == null || handler.ToolType == ToolType.None)
            return;

        handlers[handler.ToolType] = handler;
    }

    public void UnregisterHandler(ToolActionBase handler)
    {
        if (handler == null)
            return;

        if (handlers.TryGetValue(handler.ToolType, out ToolActionBase current) && current == handler)
            handlers.Remove(handler.ToolType);
    }

    /// <summary>
    /// Применяет инструмент. false — обработчика нет, кулдаун или обработчик отказал.
    /// Инструменты из инвентаря не расходуются.
    /// </summary>
    public bool TryUse(in ToolUseContext context)
    {
        ToolItemDefinition tool = context.Tool;

        if (tool == null || tool.ToolType == ToolType.None)
            return false;

        if (!handlers.TryGetValue(tool.ToolType, out ToolActionBase handler) || handler == null)
        {
            if (logMissingHandler)
                Debug.Log($"[Tools] Для {tool.ToolType} нет обработчика (ToolActionBase).", this);

            return false;
        }

        if (!handler.isActiveAndEnabled || Time.time < nextUseTime)
            return false;

        if (!handler.CanUse(context))
            return false;

        nextUseTime = Time.time + tool.UseCooldown;
        handler.Use(context);
        return true;
    }
}

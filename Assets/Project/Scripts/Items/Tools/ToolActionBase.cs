using UnityEngine;

/// <summary>
/// Обработчик одного вида инструмента. Вешается на Player (или его дочерний объект).
/// Чтобы реализовать механику, унаследуйтесь, верните нужный ToolType и напишите Use().
/// PlayerTools сам найдёт обработчик и вызовет его.
/// </summary>
public abstract class ToolActionBase : MonoBehaviour
{
    public abstract ToolType ToolType { get; }

    /// <summary>Можно ли применить инструмент сейчас. Кулдаун проверяется снаружи.</summary>
    public virtual bool CanUse(in ToolUseContext context)
    {
        return true;
    }

    public abstract void Use(in ToolUseContext context);
}

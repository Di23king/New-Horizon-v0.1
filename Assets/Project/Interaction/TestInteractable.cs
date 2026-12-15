using UnityEngine;

/// <summary>
/// Тестовый объект для проверки системы взаимодействия.
/// При нажатии E пишет сообщение в Console.
/// </summary>
public class TestInteractable : MonoBehaviour, IInteractable
{
    [Header("Prompt")]
    [Tooltip("Текст действия в подсказке: [E] Использовать.")]
    [SerializeField] private string actionText = "Использовать";

    [Header("Behaviour")]
    [Tooltip("Если выключить, подсказка не показывается и E ничего не делает.")]
    [SerializeField] private bool isInteractable = true;

    [Tooltip("Если включено, объект становится недоступным после первого использования.")]
    [SerializeField] private bool singleUse;

    [Header("Debug")]
    [SerializeField] private string logMessage = "Взаимодействие выполнено";

    private int interactionCount;

    /// <summary>Включает и выключает взаимодействие с объектом из кода.</summary>
    public bool IsInteractable
    {
        get => isInteractable;
        set => isInteractable = value;
    }

    public string GetInteractionText()
    {
        return actionText;
    }

    public bool CanInteract(GameObject interactor)
    {
        return isInteractable;
    }

    public void Interact(GameObject interactor)
    {
        interactionCount++;

        string who = interactor != null ? interactor.name : "неизвестно";

        Debug.Log(
            $"[TestInteractable] {logMessage}. Объект: {name}, " +
            $"игрок: {who}, срабатываний: {interactionCount}",
            this
        );

        if (singleUse)
            isInteractable = false;
    }

    [ContextMenu("Toggle Interactable")]
    private void ToggleInteractable()
    {
        isInteractable = !isInteractable;
    }
}
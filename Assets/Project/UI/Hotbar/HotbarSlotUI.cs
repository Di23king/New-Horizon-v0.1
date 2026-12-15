using UnityEngine;

/// <summary>
/// Один слот хотбара на экране.
/// Отображает содержимое инвентарного слота и выделение выбранной ячейки.
/// </summary>
public class HotbarSlotUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Показывает иконку и количество.")]
    [SerializeField] private InventorySlotUI content;

    [Tooltip("Контейнер содержимого, который масштабируется при выборе.")]
    [SerializeField] private Transform contentRoot;

    [Tooltip("Рамка выбранного слота.")]
    [SerializeField] private GameObject selectionFrame;

    [Header("Selection")]
    [Tooltip("Во сколько раз увеличивается выбранный слот.")]
    [SerializeField, Min(1f)] private float selectedScale = 1.12f;

    public void Setup(InventorySlot slot)
    {
        if (content == null)
            content = GetComponent<InventorySlotUI>();

        if (content == null)
        {
            Debug.LogError("[HotbarSlotUI] Не найден InventorySlotUI.", this);
            return;
        }

        content.Setup(slot);
    }

    public void SetSelected(bool selected)
    {
        if (contentRoot == null)
        {
            Transform found = transform.Find("SlotContent");

            if (found != null)
                contentRoot = found;
        }

        if (contentRoot == null)
        {
            Debug.LogError("[HotbarSlotUI] Не найден SlotContent.", this);
            return;
        }

        if (selectionFrame != null)
            selectionFrame.SetActive(selected);

        contentRoot.localScale = selected
            ? Vector3.one * selectedScale
            : Vector3.one;
    }
}
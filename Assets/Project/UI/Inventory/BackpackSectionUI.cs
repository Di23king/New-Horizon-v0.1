using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Секция рюкзака под основным инвентарём. Полностью скрыта, пока рюкзак не надет;
/// при надевании плавно появляется, количество слотов соответствует ёмкости надетого рюкзака.
/// Корневой объект всегда активен (внутри InventoryPanel), видимое содержимое — дочерний Content.
/// </summary>
public class BackpackSectionUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerBackpack playerBackpack;
    [SerializeField] private InventorySlotUI slotTemplate;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform content;
    [SerializeField] private RectTransform slotsRoot;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text capacityLabel;

    [Header("Layout")]
    [SerializeField, Min(1)] private int columns = 9;
    [SerializeField] private float cellSize = 72f;
    [SerializeField] private float spacing = 8f;
    [SerializeField] private float sidePadding = 24f;
    [SerializeField] private float headerHeight = 36f;
    [SerializeField] private float bottomPadding = 10f;

    [Header("Animation")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.2f;
    [SerializeField] private float slideOffset = 16f;

    private InventorySlotUI[] slotUIs;
    private bool visible;
    private float shown;
    private Coroutine routine;

    private void OnEnable()
    {
        if (playerBackpack == null)
            playerBackpack = FindAnyObjectByType<PlayerBackpack>();

        if (playerBackpack == null || slotTemplate == null || content == null ||
            slotsRoot == null || group == null)
        {
            Debug.LogError("[BackpackSectionUI] Не назначены ссылки или нет PlayerBackpack.", this);
            return;
        }

        BuildSlots();

        playerBackpack.ActiveBackpackChanged += OnActiveBackpackChanged;
        playerBackpack.ContentsChanged += Refresh;

        ApplyState(true);
    }

    private void OnDisable()
    {
        if (playerBackpack != null)
        {
            playerBackpack.ActiveBackpackChanged -= OnActiveBackpackChanged;
            playerBackpack.ContentsChanged -= Refresh;
        }

        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
    }

    private void BuildSlots()
    {
        if (slotUIs != null)
            return;

        slotUIs = new InventorySlotUI[BackpackItemDefinition.MaxCapacity];

        for (int i = 0; i < slotUIs.Length; i++)
        {
            InventorySlotUI slotUI = Instantiate(slotTemplate, slotsRoot);
            slotUI.gameObject.SetActive(false);
            slotUIs[i] = slotUI;
        }
    }

    private void OnActiveBackpackChanged()
    {
        ApplyState(false);
    }

    private void ApplyState(bool instant)
    {
        bool want = playerBackpack.HasBackpack;

        if (want)
        {
            Layout();
            Bind();
        }

        if (instant)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }

            visible = want;
            SetShown(want ? 1f : 0f);
            SetInteractive(want);
            content.gameObject.SetActive(want);
            return;
        }

        // Рюкзак заменили на другой: секция уже видна, просто перепривязали слоты.
        if (want == visible)
            return;

        visible = want;
        SetInteractive(want);

        if (want)
            content.gameObject.SetActive(true);

        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(Animate(want ? 1f : 0f));
    }

    private void Layout()
    {
        int capacity = playerBackpack.SlotCount;
        int rows = Mathf.Max(1, Mathf.CeilToInt(capacity / (float)columns));

        float gridWidth = columns * cellSize + (columns - 1) * spacing;
        float gridHeight = rows * cellSize + (rows - 1) * spacing;

        content.sizeDelta = new Vector2(
            sidePadding * 2f + gridWidth,
            headerHeight + gridHeight + bottomPadding);

        slotsRoot.anchoredPosition = new Vector2(sidePadding, -headerHeight);
        slotsRoot.sizeDelta = new Vector2(gridWidth, gridHeight);

        if (titleLabel != null && playerBackpack.Definition != null)
            titleLabel.text = playerBackpack.Definition.DisplayName.ToUpperInvariant();
    }

    private void Bind()
    {
        int capacity = playerBackpack.SlotCount;

        for (int i = 0; i < slotUIs.Length; i++)
        {
            bool active = i < capacity;

            if (active)
                slotUIs[i].Initialize(playerBackpack, i);

            slotUIs[i].gameObject.SetActive(active);
        }

        Refresh();
    }

    private void Refresh()
    {
        if (slotUIs == null || !playerBackpack.HasBackpack)
            return;

        int capacity = playerBackpack.SlotCount;

        for (int i = 0; i < capacity && i < slotUIs.Length; i++)
            slotUIs[i].Setup(playerBackpack.GetSlot(i));

        if (capacityLabel != null)
            capacityLabel.text = $"{playerBackpack.CountUsedSlots()} / {capacity}";
    }

    private IEnumerator Animate(float target)
    {
        float start = shown;
        float total = fadeDuration * Mathf.Abs(target - start);
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / total);
            SetShown(Mathf.Lerp(start, target, 1f - Mathf.Pow(1f - t, 3f)));

            yield return null;
        }

        SetShown(target);
        routine = null;

        if (target <= 0f)
            content.gameObject.SetActive(false);
    }

    private void SetShown(float value)
    {
        shown = value;
        group.alpha = value;
        content.anchoredPosition = new Vector2(0f, -slideOffset * (1f - value));
    }

    private void SetInteractive(bool value)
    {
        group.interactable = value;
        group.blocksRaycasts = value;
    }
}
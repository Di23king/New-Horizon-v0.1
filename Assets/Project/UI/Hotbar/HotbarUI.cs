using UnityEngine;

/// <summary>
/// Панель хотбара внизу экрана. Создаёт слоты и обновляет их
/// при изменении инвентаря и при смене выбранного слота.
/// Не хранит предметы и не читает ввод.
/// Повесьте на панель хотбара в Canvas (не внутри панели инвентаря).
/// </summary>
public class HotbarUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private PlayerHotbar playerHotbar;

    [Tooltip("Родитель для слотов (обычно эта же панель с Horizontal Layout Group).")]
    [SerializeField] private Transform slotsParent;

    [Tooltip("Шаблон слота хотбара.")]
    [SerializeField] private HotbarSlotUI slotPrefab;

    private HotbarSlotUI[] slotUIs;

    private void Start()
    {
        if (playerInventory == null ||
            playerHotbar == null ||
            slotsParent == null ||
            slotPrefab == null)
        {
            Debug.LogError("[HotbarUI] Не все ссылки назначены.", this);
            enabled = false;
            return;
        }

        CreateSlots();

        playerInventory.InventoryChanged += RefreshSlots;
        playerHotbar.SelectedSlotChanged += OnSelectedSlotChanged;

        RefreshSlots();
        OnSelectedSlotChanged(playerHotbar.SelectedIndex);
    }

    private void OnDestroy()
    {
        if (playerInventory != null)
            playerInventory.InventoryChanged -= RefreshSlots;

        if (playerHotbar != null)
            playerHotbar.SelectedSlotChanged -= OnSelectedSlotChanged;
    }

    private void CreateSlots()
    {
        int count = playerHotbar.SlotCount;

        slotUIs = new HotbarSlotUI[count];

        for (int i = 0; i < count; i++)
        {
            HotbarSlotUI slotUI = Instantiate(slotPrefab, slotsParent);

            slotUI.gameObject.SetActive(true);
            slotUI.SetSelected(false);

            slotUIs[i] = slotUI;
        }
    }

    private void RefreshSlots()
    {
        if (slotUIs == null)
            return;

        for (int i = 0; i < slotUIs.Length; i++)
            slotUIs[i].Setup(playerHotbar.GetSlot(i));
    }

    private void OnSelectedSlotChanged(int selectedIndex)
    {
        if (slotUIs == null)
            return;

        for (int i = 0; i < slotUIs.Length; i++)
            slotUIs[i].SetSelected(i == selectedIndex);
    }
}
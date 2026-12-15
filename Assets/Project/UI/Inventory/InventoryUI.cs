using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform slotsParent;
    [SerializeField] private InventorySlotUI slotPrefab;

    [Header("Settings")]
    [SerializeField] private Key inventoryKey = Key.Tab;

    private InventorySlotUI[] slotUIs;
    private bool isOpen;

    /// <summary>Открыт ли сейчас инвентарь.</summary>
    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(false);

        isOpen = false;
    }

    private void Start()
    {
        if (playerInventory == null ||
            inventoryPanel == null ||
            slotsParent == null ||
            slotPrefab == null)
        {
            Debug.LogError("[InventoryUI] Не все ссылки назначены.", this);
            enabled = false;
            return;
        }

        CreateSlots();

        playerInventory.InventoryChanged += Refresh;

        Refresh();
    }

    private void OnDestroy()
    {
        if (playerInventory != null)
            playerInventory.InventoryChanged -= Refresh;
    }

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current[inventoryKey].wasPressedThisFrame)
            ToggleInventory();
    }

    private void CreateSlots()
    {
        int count = playerInventory.SlotCount;

        slotUIs = new InventorySlotUI[count];

        for (int i = 0; i < count; i++)
        {
            InventorySlotUI slotUI = Instantiate(slotPrefab, slotsParent);

            slotUI.gameObject.SetActive(true);
            slotUIs[i] = slotUI;
        }
    }

    private void Refresh()
    {
        if (slotUIs == null)
            return;

        int count = Mathf.Min(slotUIs.Length, playerInventory.SlotCount);

        for (int i = 0; i < count; i++)
        {
            InventorySlot slot = playerInventory.GetSlot(i);
            slotUIs[i].Setup(slot);
        }
    }

    private void ToggleInventory()
    {
        isOpen = !isOpen;

        inventoryPanel.SetActive(isOpen);

        if (isOpen)
        {
            Refresh();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
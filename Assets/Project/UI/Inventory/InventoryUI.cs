using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private GameObject inventoryPanel;
    [Tooltip("Необязательно: плавное открытие/закрытие и затемнение фона.")]
    [SerializeField] private InventoryPanelAnimator panelAnimator;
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
        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();
        if (panelAnimator == null)
            panelAnimator = inventoryPanel.GetComponent<InventoryPanelAnimator>();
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
            slotUI.Initialize(playerInventory, i);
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
        if (panelAnimator != null)
        {
            if (isOpen)
                panelAnimator.Show();
            else
                panelAnimator.Hide();
        }
        else
        {
            inventoryPanel.SetActive(isOpen);
        }

        if (isOpen)
        {
            Refresh();

            if (playerController != null)
            {
                playerController.ControlEnabled = false;
                playerController.SetCursorLocked(false);
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
        else
        {
            if (playerController != null)
            {
                playerController.ControlEnabled = true;
                playerController.SetCursorLocked(true);
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
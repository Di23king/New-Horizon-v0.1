using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Использование выбранного предмета хотбара по ЛКМ.
/// Единственное место, где читается ЛКМ для предметов.
/// Вешается на корневой объект Player. PlayerController не изменяется.
/// </summary>
[DisallowMultipleComponent]
public class PlayerItemUser : MonoBehaviour
{
    [Header("References (пусто = найти автоматически)")]
    [SerializeField] private PlayerHotbar hotbar;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private PlayerSurvival survival;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private PlayerTools tools;
    [Tooltip("Панель инвентаря на сцене (нужна, чтобы знать, открыт ли он).")]
    [SerializeField] private InventoryUI inventoryUI;
    [SerializeField] private Transform playerCamera;

    [Header("Input")]
    [SerializeField]
    private InputAction useAction =
        new InputAction("UseItem", InputActionType.Button, "<Mouse>/leftButton");

    [Header("Settings")]
    [Tooltip("true — использование идёт, только пока ЛКМ удерживается; отпускание отменяет его.\n" +
             "false — клик запускает использование, и оно доходит до конца само.")]
    [SerializeField] private bool holdToUse = false;

    [Tooltip("Пауза после завершения или отмены использования, секунды.")]
    [SerializeField, Min(0f)] private float useCooldown = 0.2f;

    [SerializeField] private bool logUse = true;

    private bool isUsing;
    private float elapsed;
    private float duration;
    private InventorySlot activeSlot;
    private UsableItemDefinition activeItem;
    private float nextUseTime;

    // Курсор был захвачен в конце ПРОШЛОГО кадра. PlayerController возвращает захват
    // по тому же клику ЛКМ; без этой проверки клик «вернуть мышь в игру» использовал бы предмет.
    private bool wasPlayableLastFrame;

    public bool IsUsing => isUsing;
    public float UseProgress => isUsing && duration > 0f ? Mathf.Clamp01(elapsed / duration) : 0f;
    public UsableItemDefinition CurrentItem => isUsing ? activeItem : null;

    public event Action<UsableItemDefinition> UseStarted;
    public event Action<float> UseProgressChanged;
    public event Action<UsableItemDefinition> UseCompleted;
    public event Action<UsableItemDefinition, string> UseFailed;

    private void Awake()
    {
        if (hotbar == null) hotbar = GetComponent<PlayerHotbar>();
        if (inventory == null) inventory = GetComponent<PlayerInventory>();
        if (survival == null) survival = GetComponent<PlayerSurvival>();
        if (playerController == null) playerController = GetComponent<PlayerController>();
        if (tools == null) tools = GetComponent<PlayerTools>();
        if (inventoryUI == null) inventoryUI = FindAnyObjectByType<InventoryUI>();

        if (playerCamera == null)
        {
            Camera cam = GetComponentInChildren<Camera>();

            if (cam != null)
                playerCamera = cam.transform;
        }

        if (hotbar == null || inventory == null)
        {
            Debug.LogError("[PlayerItemUser] Не найден PlayerHotbar или PlayerInventory.", this);
            enabled = false;
            return;
        }

        if (survival == null)
            Debug.LogWarning("[PlayerItemUser] PlayerSurvival не найден: расходуемые предметы использоваться не будут.", this);
    }

    private void OnEnable()
    {
        useAction.Enable();
        wasPlayableLastFrame = false;
    }

    private void OnDisable()
    {
        if (isUsing)
            EndUse();

        useAction.Disable();
    }

    private void Update()
    {
        bool allowed = IsUseAllowed();

        if (isUsing)
        {
            UpdateUse(allowed);
            return;
        }

        if (allowed && useAction.WasPressedThisFrame())
            TryStartUse();
    }

    private void LateUpdate()
    {
        wasPlayableLastFrame = IsPlayableNow();
    }

    // ------------------------------------------------------------------
    //  Условия
    // ------------------------------------------------------------------

    private bool IsPlayableNow()
    {
        if (!Application.isFocused)
            return false;

        if (Cursor.lockState != CursorLockMode.Locked)
            return false;

        if (inventoryUI != null && inventoryUI.IsOpen)
            return false;

        if (playerController != null && !playerController.ControlEnabled)
            return false;

        if (survival != null && survival.IsDead)
            return false;

        return true;
    }

    private bool IsUseAllowed()
    {
        return wasPlayableLastFrame && IsPlayableNow();
    }

    // ------------------------------------------------------------------
    //  Старт
    // ------------------------------------------------------------------

    private void TryStartUse()
    {
        if (Time.time < nextUseTime)
            return;

        InventorySlot slot = hotbar.SelectedSlot;

        // Пустой слот, ресурсы и прочее без действия — молча ничего не делаем.
        if (slot == null || slot.IsEmpty)
            return;

        ItemDefinition item = slot.Item;

        if (item is UsableItemDefinition usable)
        {
            BeginUsable(slot, usable);
        }
        else if (item is ToolItemDefinition tool)
        {
            UseTool(slot, tool);
        }
    }

    private void BeginUsable(InventorySlot slot, UsableItemDefinition usable)
    {
        ItemUseContext context = new ItemUseContext(gameObject, survival, inventory);

        if (!usable.CanUse(context, out string reason))
        {
            Fail(usable, reason);
            return;
        }

        if (usable.UseTime <= 0f)
        {
            Complete(slot, usable);
            return;
        }

        isUsing = true;
        elapsed = 0f;
        duration = usable.UseTime;
        activeSlot = slot;
        activeItem = usable;

        if (logUse)
            Debug.Log($"[ItemUser] Использование: {usable.DisplayName} ({duration:0.##} с).", this);

        UseStarted?.Invoke(usable);
        UseProgressChanged?.Invoke(0f);
    }

    private void UseTool(InventorySlot slot, ToolItemDefinition tool)
    {
        if (tools == null)
            return;

        ToolUseContext context = new ToolUseContext(
            gameObject, playerCamera, tool, slot, inventory, survival);
        Debug.Log($"[ItemUser] UseTool: {tool.ToolType}", this);
        tools.TryUse(context);
        nextUseTime = Time.time + useCooldown;
    }

    // ------------------------------------------------------------------
    //  Процесс
    // ------------------------------------------------------------------

    private void UpdateUse(bool allowed)
    {
        if (!allowed)
        {
            Cancel("использование недоступно (курсор, инвентарь или фокус)");
            return;
        }

        if (hotbar.SelectedSlot != activeSlot)
        {
            Cancel("выбран другой слот");
            return;
        }

        if (activeSlot.IsEmpty || activeSlot.Item != activeItem)
        {
            Cancel("предмет в слоте изменился");
            return;
        }

        if (holdToUse && !useAction.IsPressed())
        {
            Cancel("кнопка отпущена");
            return;
        }

        elapsed += Time.deltaTime;
        UseProgressChanged?.Invoke(UseProgress);

        if (elapsed >= duration)
        {
            InventorySlot slot = activeSlot;
            UsableItemDefinition item = activeItem;

            EndUse();
            Complete(slot, item);
        }
    }

    private void Cancel(string reason)
    {
        UsableItemDefinition item = activeItem;

        EndUse();
        Fail(item, reason);
    }

    private void EndUse()
    {
        isUsing = false;
        elapsed = 0f;
        duration = 0f;
        activeSlot = null;
        activeItem = null;
        nextUseTime = Time.time + useCooldown;
    }

    // ------------------------------------------------------------------
    //  Завершение
    // ------------------------------------------------------------------

    private void Complete(InventorySlot slot, UsableItemDefinition usable)
    {
        ItemUseContext context = new ItemUseContext(gameObject, survival, inventory);

        // Состояние могло измениться за время использования: проверяем ещё раз.
        if (!usable.CanUse(context, out string reason))
        {
            Fail(usable, reason);
            return;
        }

        // Сначала списываем: если не вышло, эффект не применяется.
        if (usable.ConsumeOnUse && !inventory.TryConsumeFromSlot(slot, usable, 1))
        {
            Fail(usable, "не удалось списать предмет из слота");
            return;
        }

        usable.ApplyUse(context);
        nextUseTime = Time.time + useCooldown;

        if (logUse)
            Debug.Log($"[ItemUser] Использовано: {usable.DisplayName}.", this);

        UseCompleted?.Invoke(usable);
    }

    private void Fail(UsableItemDefinition item, string reason)
    {
        if (logUse && item != null)
            Debug.Log($"[ItemUser] {item.DisplayName}: не использовано — {reason}.", this);

        UseFailed?.Invoke(item, reason);
    }
}

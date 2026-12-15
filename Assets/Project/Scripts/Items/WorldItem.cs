using UnityEngine;

public class WorldItem : MonoBehaviour, IInteractable
{
    [Header("Item")]
    [SerializeField] private ItemDefinition item;
    [SerializeField, Min(1)] private int quantity = 1;

    [Header("Prompt")]
    [SerializeField] private string pickupActionText = "Подобрать";
    [SerializeField] private bool includeItemInPrompt = true;

    [Header("Behaviour")]
    [SerializeField] private bool isInteractable = true;
    [SerializeField] private GameObject objectToDestroy;
    [SerializeField] private bool logPickup = true;

    private string cachedPrompt;
    private ItemDefinition cachedPromptItem;
    private int cachedPromptQuantity = -1;

    private bool consumed;

    public ItemDefinition Item => item;
    public int Quantity => quantity;

    public void Setup(ItemDefinition newItem, int newQuantity)
    {
        item = newItem;
        quantity = Mathf.Max(1, newQuantity);
        consumed = false;
    }

    public string GetInteractionText()
    {
        if (!includeItemInPrompt || item == null)
            return pickupActionText;

        if (cachedPrompt == null ||
            cachedPromptItem != item ||
            cachedPromptQuantity != quantity)
        {
            cachedPromptItem = item;
            cachedPromptQuantity = quantity;

            cachedPrompt = quantity > 1
                ? $"{pickupActionText}: {item.DisplayName} x{quantity}"
                : $"{pickupActionText}: {item.DisplayName}";
        }

        return cachedPrompt;
    }

    public bool CanInteract(GameObject interactor)
    {
        return isInteractable && !consumed && item != null && quantity > 0;
    }

    public void Interact(GameObject interactor)
    {
        if (!CanInteract(interactor))
            return;

        PlayerInventory inventory = FindInventory(interactor);

        if (inventory == null)
        {
            Debug.LogWarning(
                "WorldItem: у игрока нет компонента PlayerInventory.",
                this);
            return;
        }

        int requested = quantity;
        int remainder = inventory.AddItem(item, requested);
        int picked = requested - remainder;

        if (picked <= 0)
        {
            if (logPickup)
                Debug.Log(
                    $"[WorldItem] Не удалось подобрать {item.DisplayName} x{requested}: нет места.",
                    this);

            return;
        }

        if (remainder <= 0)
        {
            consumed = true;

            if (logPickup)
                Debug.Log(
                    $"[WorldItem] Подобрано: {item.DisplayName} x{picked}.",
                    this);

            GameObject target = objectToDestroy != null
                ? objectToDestroy
                : gameObject;

            Destroy(target);
        }
        else
        {
            quantity = remainder;

            if (logPickup)
                Debug.Log(
                    $"[WorldItem] Подобрано частично: {item.DisplayName} x{picked} из {requested}. Осталось: {remainder}.",
                    this);
        }
    }

    private static PlayerInventory FindInventory(GameObject interactor)
    {
        if (interactor == null)
            return null;

        PlayerInventory inventory =
            interactor.GetComponentInParent<PlayerInventory>();

        if (inventory == null)
            inventory = interactor.GetComponentInChildren<PlayerInventory>();

        return inventory;
    }
}
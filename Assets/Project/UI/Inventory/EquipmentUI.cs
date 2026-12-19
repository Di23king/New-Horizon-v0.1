using UnityEngine;

/// <summary>
/// Панель экипировки: связывает пять слотов UI с PlayerEquipment.
/// </summary>
public class EquipmentUI : MonoBehaviour
{
    [SerializeField] private PlayerEquipment equipment;
    [SerializeField] private InventorySlotUI[] slotUIs;

    private bool initialized;

    private void OnEnable()
    {
        if (equipment == null)
            equipment = FindAnyObjectByType<PlayerEquipment>();

        if (equipment == null || slotUIs == null)
        {
            Debug.LogError("[EquipmentUI] Не найден PlayerEquipment или не назначены слоты.", this);
            return;
        }

        if (!initialized)
        {
            for (int i = 0; i < slotUIs.Length; i++)
                if (slotUIs[i] != null)
                    slotUIs[i].Initialize(equipment, i);

            initialized = true;
        }

        equipment.ContentsChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (equipment != null)
            equipment.ContentsChanged -= Refresh;
    }

    private void Refresh()
    {
        for (int i = 0; i < slotUIs.Length; i++)
            if (slotUIs[i] != null)
                slotUIs[i].Setup(equipment.GetSlot(i));
    }
}
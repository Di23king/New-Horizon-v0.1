using UnityEngine;

public class FirstPersonToolView : MonoBehaviour
{
    [SerializeField] private PlayerHotbar hotbar;
    [SerializeField] private GameObject hammerVisual;

    private void Awake()
    {
        if (hotbar == null)
            hotbar = GetComponent<PlayerHotbar>();
    }

    private void OnEnable()
    {
        if (hotbar != null)
            hotbar.SelectedSlotChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        if (hotbar != null)
            hotbar.SelectedSlotChanged -= Refresh;
    }

    private void Refresh(int index = -1)
    {
        if (hotbar == null || hammerVisual == null)
            return;

        InventorySlot slot = hotbar.SelectedSlot;

        bool showHammer =
            slot != null &&
            !slot.IsEmpty &&
            slot.Item.Id == "hammer";

        hammerVisual.SetActive(showHammer);
    }
}
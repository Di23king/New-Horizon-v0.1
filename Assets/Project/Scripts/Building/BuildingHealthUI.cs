using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BuildingHealthUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private RaftBuilding raftBuilding;
    [SerializeField] private PlayerHotbar hotbar;

    [Header("UI")]
    [SerializeField] private GameObject healthPanel;
    [SerializeField] private Image healthFill;
    [SerializeField] private TMP_Text healthText;

    [Header("Settings")]
    [SerializeField] private float maxDistance = 5f;
    [SerializeField] private LayerMask targetLayers = ~0;

    private void Start()
    {
        if (healthPanel != null)
            healthPanel.SetActive(false);
    }

    private void Update()
    {
        if (!IsHammerSelected())
        {
            HidePanel();
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            maxDistance,
            targetLayers,
            QueryTriggerInteraction.Ignore
        );

        System.Array.Sort(hits, (a, b) =>
            a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (!raftBuilding.TryGetFoundation(
                hit.transform, out Transform foundation))
                continue;

            BuildablePiece piece =
                foundation.GetComponent<BuildablePiece>();

            if (piece == null)
                continue;

            ShowPanel(piece);
            return;
        }

        HidePanel();
    }

    private bool IsHammerSelected()
    {
        InventorySlot slot = hotbar != null
            ? hotbar.SelectedSlot
            : null;

        return slot != null &&
               !slot.IsEmpty &&
               slot.Item is ToolItemDefinition tool &&
               tool.ToolType == ToolType.Hammer;
    }

    private void ShowPanel(BuildablePiece piece)
    {
        healthPanel.SetActive(true);

        healthFill.fillAmount = piece.HealthNormalized;

        healthText.text =
            $"{piece.CurrentHealth:0} / {piece.MaxHealth:0}";
    }

    private void HidePanel()
    {
        if (healthPanel != null)
            healthPanel.SetActive(false);
    }
}
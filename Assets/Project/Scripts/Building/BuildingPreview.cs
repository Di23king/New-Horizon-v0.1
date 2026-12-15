using UnityEngine;
using UnityEngine.InputSystem;

public class BuildingPreview : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private RaftBuilding raftBuilding;
    [SerializeField] private GameObject foundationPrefab;
    [SerializeField] private PlayerHotbar hotbar;

    [Header("Settings")]
    [SerializeField] private float maxBuildDistance = 8f;
    [SerializeField] private LayerMask buildLayer = ~0;

    [Header("Preview Colors")]
    [SerializeField] private Color validColor = new Color(0.2f, 1f, 0.3f, 0.45f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.15f, 0.15f, 0.45f);

    private GameObject previewObject;
    private Renderer[] previewRenderers;
    private MaterialPropertyBlock propertyBlock;

    private float currentRotation;

    private void Start()
    {
        if (foundationPrefab == null || playerCamera == null ||
            raftBuilding == null || raftBuilding.BuildGrid == null)
        {
            Debug.LogError("BuildingPreview: не назначены необходимые ссылки!");
            enabled = false;
            return;
        }

        if (hotbar == null)
            hotbar = GetComponent<PlayerHotbar>();

        previewObject = Instantiate(foundationPrefab);
        previewObject.name = "FoundationPreview";

        foreach (Collider col in previewObject.GetComponentsInChildren<Collider>())
            col.enabled = false;

        previewRenderers = previewObject.GetComponentsInChildren<Renderer>();
        propertyBlock = new MaterialPropertyBlock();

        currentRotation = foundationPrefab.transform.eulerAngles.y;
    }

    private void Update()
    {
        if (previewObject == null)
            return;
        InventorySlot selectedSlot = hotbar != null ? hotbar.SelectedSlot : null;

        if (selectedSlot != null &&
            !selectedSlot.IsEmpty &&
            selectedSlot.Item is ToolItemDefinition selectedTool &&
            selectedTool.ToolType == ToolType.Hammer)
        {
            previewObject.SetActive(false);
            return;
        }
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            currentRotation += 90f;
            if (currentRotation >= 360f)
                currentRotation -= 360f;
        }

        Ray ray = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (Physics.Raycast(ray, out RaycastHit hit, maxBuildDistance, buildLayer))
        {
            Vector3 snappedPosition = raftBuilding.BuildGrid.SnapPosition(hit.point);

            Quaternion rotation = Quaternion.Euler(
                foundationPrefab.transform.eulerAngles.x,
                currentRotation,
                foundationPrefab.transform.eulerAngles.z
            );

            previewObject.transform.position = snappedPosition;
            previewObject.transform.rotation = rotation;

            bool canPlace = raftBuilding.CanPlaceFoundation(snappedPosition);

            SetPreviewColor(canPlace ? validColor : invalidColor);
            previewObject.SetActive(true);

            if (canPlace && Mouse.current != null &&
                Mouse.current.leftButton.wasPressedThisFrame)
            {
                GameObject placedFoundation = Instantiate(
                    foundationPrefab,
                    snappedPosition,
                    rotation,
                    raftBuilding.transform
                );

                raftBuilding.RegisterFoundation(placedFoundation.transform);
            }
        }
        else
        {
            previewObject.SetActive(false);
        }
    }

    private void SetPreviewColor(Color color)
    {
        foreach (Renderer rend in previewRenderers)
        {
            propertyBlock.Clear();
            rend.GetPropertyBlock(propertyBlock);

            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetColor("_Color", color);

            rend.SetPropertyBlock(propertyBlock);
        }
    }
}
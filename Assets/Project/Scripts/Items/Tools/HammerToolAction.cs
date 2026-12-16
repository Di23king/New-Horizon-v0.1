using UnityEngine;
using UnityEngine.InputSystem;

public class HammerToolAction : ToolActionBase
{
    [Header("References")]
    [SerializeField] private RaftBuilding raftBuilding;

    [Header("Settings")]
    [SerializeField] private float removeDistance = 5f;
    [SerializeField] private LayerMask removeLayers = ~0;
    [SerializeField] private float repairAmount = 25f;
    [SerializeField] private bool logDebug = true;

    public override ToolType ToolType => ToolType.Hammer;

    public override bool CanUse(in ToolUseContext context)
    {
        return raftBuilding != null &&
               context.ViewOrigin != null;
    }

    public override void Use(in ToolUseContext context)
    {
        Ray ray = new Ray(
            context.ViewOrigin.position,
            context.ViewOrigin.forward
        );

        RaycastHit[] hits = Physics.RaycastAll(
            ray,
            removeDistance,
            removeLayers,
            QueryTriggerInteraction.Ignore
        );

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        bool repairMode = Keyboard.current != null &&
                          (Keyboard.current.leftShiftKey.isPressed ||
                           Keyboard.current.rightShiftKey.isPressed);

        foreach (RaycastHit hit in hits)
        {
            if (logDebug)
                Debug.Log($"[Hammer] Попадание: {hit.collider.name} ({hit.distance:0.0} м)", hit.collider);

            if (!raftBuilding.TryGetFoundation(hit.transform, out Transform foundation))
                continue;

            BuildablePiece piece = foundation.GetComponent<BuildablePiece>();

            if (logDebug)
            {
                Debug.Log(
                    $"[Hammer] Объект: {foundation.name} | " +
                    $"Позиция: {foundation.position} | " +
                    $"HP: {piece?.CurrentHealth}/{piece?.MaxHealth}"
                );
            }

            if (repairMode)
            {
                if (piece == null)
                {
                    Debug.LogWarning("[Hammer] У постройки нет BuildablePiece!");
                    return;
                }

                if (piece.Repair(repairAmount))
                {
                    Debug.Log($"[Hammer] Ремонт выполнен: {piece.CurrentHealth}/{piece.MaxHealth}");
                }
                else
                {
                    Debug.Log("[Hammer] Постройка уже полностью исправна.");
                }

                return;
            }

            if (raftBuilding.RemoveFoundation(foundation) && logDebug)
                Debug.Log($"[Hammer] Фундамент удалён: {foundation.name}");

            return;
        }

        if (logDebug)
            Debug.Log($"[Hammer] Фундамент не найден (попаданий: {hits.Length}).");
    }

}
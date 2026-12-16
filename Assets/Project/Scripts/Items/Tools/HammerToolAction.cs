using UnityEngine;

public class HammerToolAction : ToolActionBase
{
    [Header("References")]
    [SerializeField] private RaftBuilding raftBuilding;

    [Header("Settings")]
    [SerializeField] private float removeDistance = 5f;
    [SerializeField] private LayerMask removeLayers = ~0;
    [SerializeField] private bool logDebug = false;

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

        foreach (RaycastHit hit in hits)
        {
            if (logDebug)
                Debug.Log($"[Hammer] Попадание: {hit.collider.name} ({hit.distance:0.0} м)", hit.collider);

            // Океан, земля и прочее просто пропускаются: ищем только установленные фундаменты.
            if (!raftBuilding.TryGetFoundation(hit.transform, out Transform foundation))
                continue;

            if (raftBuilding.RemoveFoundation(foundation) && logDebug)
                Debug.Log($"[Hammer] Фундамент удалён: {foundation.name}");

            return;
        }

        if (logDebug)
            Debug.Log($"[Hammer] Фундамент не найден (попаданий: {hits.Length}).");
    }
}

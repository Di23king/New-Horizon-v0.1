using UnityEngine;

public class HammerToolAction : ToolActionBase
{
    [Header("References")]
    [SerializeField] private RaftBuilding raftBuilding;

    [Header("Settings")]
    [SerializeField] private float removeDistance = 5f;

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

        RaycastHit[] hits = Physics.RaycastAll(ray, removeDistance);
        Debug.Log($"[Hammer] Всего попаданий: {hits.Length}");

        foreach (RaycastHit h in hits)
        {
            Debug.Log($"[Hammer] Попадание: {h.transform.name} | Родитель: {(h.transform.parent != null ? h.transform.parent.name : "нет")}");
        }
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            Transform target = hit.transform;

            while (target != null && target.parent != raftBuilding.transform)
                target = target.parent;

            if (target == null)
                continue;

            Debug.Log($"[Hammer] Найдена постройка: {target.name}");

            raftBuilding.RemoveFoundation(target);
            return;
        }

        Debug.Log("[Hammer] Фундамент не найден.");
    }
}
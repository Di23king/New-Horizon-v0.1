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

        if (!Physics.Raycast(ray, out RaycastHit hit, removeDistance))
            return;

        Transform target = hit.transform;

        // Поднимаемся до непосредственного дочернего объекта Raft_Test.
        while (target != null && target.parent != raftBuilding.transform)
        {
            target = target.parent;
        }

        if (target == null || target.parent != raftBuilding.transform)
            return;

        raftBuilding.RemoveFoundation(target);
    }
}
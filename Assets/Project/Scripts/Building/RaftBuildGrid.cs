using UnityEngine;

public class RaftBuildGrid : MonoBehaviour
{
    [Header("Grid Settings")]
    [SerializeField] private float cellSize = 3f;

    public float CellSize => cellSize;

    public Vector3 SnapPosition(Vector3 worldPosition)
    {
        Vector3 localPosition = transform.InverseTransformPoint(worldPosition);

        localPosition.x = Mathf.Round(localPosition.x / cellSize) * cellSize;
        localPosition.z = Mathf.Round(localPosition.z / cellSize) * cellSize;

        return transform.TransformPoint(localPosition);
    }
}
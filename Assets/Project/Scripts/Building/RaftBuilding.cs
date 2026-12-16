using System.Collections.Generic;
using UnityEngine;

public class RaftBuilding : MonoBehaviour
{
    [Header("Raft References")]
    [SerializeField] private RaftBuildGrid buildGrid;

    [Header("Existing Foundations")]
    [SerializeField] private List<Transform> foundations = new List<Transform>();

    private readonly HashSet<Vector2Int> occupiedCells = new HashSet<Vector2Int>();

    public RaftBuildGrid BuildGrid => buildGrid;

    private void Awake()
    {
        occupiedCells.Clear();

        foreach (Transform foundation in foundations)
        {
            if (foundation != null)
                RegisterFoundation(foundation);
        }
    }

    private Vector2Int GetCell(Vector3 worldPosition)
    {
        Vector3 localPosition = buildGrid.transform.InverseTransformPoint(worldPosition);

        int x = Mathf.RoundToInt(localPosition.x / buildGrid.CellSize);
        int z = Mathf.RoundToInt(localPosition.z / buildGrid.CellSize);

        return new Vector2Int(x, z);
    }

    public void RegisterFoundation(Transform foundation)
    {
        if (foundation == null || buildGrid == null)
            return;

        if (!foundations.Contains(foundation))
            foundations.Add(foundation);

        occupiedCells.Add(GetCell(foundation.position));
    }

    public void UnregisterFoundation(Transform foundation)
    {
        if (foundation == null || buildGrid == null)
            return;

        occupiedCells.Remove(GetCell(foundation.position));
    }

    public bool IsCellOccupied(Vector3 worldPosition)
    {
        if (buildGrid == null)
            return true;

        return occupiedCells.Contains(GetCell(worldPosition));
    }

    public bool CanPlaceFoundation(Vector3 worldPosition)
    {
        if (buildGrid == null)
            return false;

        Vector2Int cell = GetCell(worldPosition);

        if (occupiedCells.Contains(cell))
            return false;

        Vector2Int[] neighbours =
        {
            new Vector2Int(cell.x + 1, cell.y),
            new Vector2Int(cell.x - 1, cell.y),
            new Vector2Int(cell.x, cell.y + 1),
            new Vector2Int(cell.x, cell.y - 1)
        };

        foreach (Vector2Int neighbour in neighbours)
        {
            if (occupiedCells.Contains(neighbour))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Поднимается от любого трансформа (коллайдер, меш, дочерний объект)
    /// до зарегистрированного фундамента. false — объект не относится к плоту.
    /// </summary>
    public bool TryGetFoundation(Transform source, out Transform foundation)
    {
        Transform current = source;

        while (current != null)
        {
            if (foundations.Contains(current))
            {
                foundation = current;
                return true;
            }

            current = current.parent;
        }

        foundation = null;
        return false;
    }

    public bool RemoveFoundation(Transform foundation)
    {
        if (foundation == null || !foundations.Contains(foundation))
            return false;

        UnregisterFoundation(foundation);
        foundations.Remove(foundation);
        Destroy(foundation.gameObject);

        return true;
    }
}
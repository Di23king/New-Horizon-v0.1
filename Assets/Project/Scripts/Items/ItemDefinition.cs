using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "NEW HORIZON/Items/Item Definition", order = 0)]
public class ItemDefinition : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string id;
    [SerializeField] private string displayName;

    [SerializeField, TextArea(2, 5)] private string description;
    [SerializeField] private Sprite icon;

    [Header("Properties")]
    [SerializeField] protected ItemType itemType = ItemType.Resource;
    [SerializeField, Min(1)] private int maxStackSize = 20;

    public string Id => id;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public ItemType Type => itemType;
    public virtual int MaxStackSize => Mathf.Max(1, maxStackSize);

    public virtual ItemInstanceData CreateInstanceData() => null;

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (maxStackSize < 1)
            maxStackSize = 1;

        if (id != null)
            id = id.Trim();

        UnityEditor.EditorApplication.delayCall -= CheckId;
        UnityEditor.EditorApplication.delayCall += CheckId;
    }

    private void CheckId()
    {
        if (this == null)
            return;

        if (string.IsNullOrWhiteSpace(id))
        {
            Debug.LogWarning($"ItemDefinition '{name}': ID не задан.", this);
            return;
        }

        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:ItemDefinition");

        foreach (string guid in guids)
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            ItemDefinition other = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);

            if (other != null && other != this && other.id == id)
            {
                Debug.LogWarning(
                    $"ItemDefinition '{name}': ID '{id}' уже используется в '{other.name}'.",
                    this);
                return;
            }
        }
    }
#endif
}
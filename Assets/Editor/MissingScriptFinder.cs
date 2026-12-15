using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class MissingScriptFinder : EditorWindow
{
    [MenuItem("Tools/New Horizon/Find Missing Scripts")]
    public static void FindMissingScripts()
    {
        int total = 0;

        string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");

        foreach (string guid in prefabGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            GameObject prefab = PrefabUtility.LoadPrefabContents(path);

            total += CheckObject(prefab, path);

            PrefabUtility.UnloadPrefabContents(prefab);
        }

        Debug.Log($"[Missing Script Finder] Всего найдено: {total}");
    }

    private static int CheckObject(GameObject root, string source)
    {
        int count = 0;

        Transform[] transforms = root.GetComponentsInChildren<Transform>(true);

        foreach (Transform t in transforms)
        {
            Component[] components = t.GetComponents<Component>();

            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] == null)
                {
                    count++;

                    Debug.LogError(
                        $"[Missing Script] Файл: {source} | Объект: {GetPath(t)}",
                        root
                    );
                }
            }
        }

        return count;
    }

    private static string GetPath(Transform transform)
    {
        string path = transform.name;

        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "/" + path;
        }

        return path;
    }
}
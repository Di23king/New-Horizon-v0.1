// Меню быстрой установки: NEW HORIZON → Day Night.
// Ничего не удаляет и не переписывает: создаёт материал неба и объект DayNightCycle.
#if UNITY_EDITOR
using System.IO;
using System.Text;
using NewHorizon.DayNight;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NewHorizon.DayNight.EditorTools
{
    public static class DayNightSetupMenu
    {
        const string MaterialFolder = "Assets/NewHorizon/DayNight/Materials";
        const string MaterialPath = MaterialFolder + "/M_DayNightSky.mat";

        [MenuItem("NEW HORIZON/Day Night/1. Create Sky Material")]
        public static Material CreateSkyMaterial()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (existing != null)
            {
                EditorGUIUtility.PingObject(existing);
                return existing;
            }

            Shader shader = Shader.Find("NewHorizon/DayNightSky");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Day Night",
                    "Шейдер NewHorizon/DayNightSky не найден. Проверьте, что файл NH_DayNightSky.shader импортирован без ошибок (Console).", "OK");
                return null;
            }

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "NewHorizon/DayNight/Materials"));
            var mat = new Material(shader) { name = "M_DayNightSky" };
            AssetDatabase.CreateAsset(mat, MaterialPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorGUIUtility.PingObject(mat);
            return mat;
        }

        [MenuItem("NEW HORIZON/Day Night/2. Add DayNightCycle To Scene")]
        public static void AddToScene()
        {
            if (Object.FindFirstObjectByType<DayNightCycle>() != null)
            {
                EditorUtility.DisplayDialog("Day Night", "DayNightCycle уже есть в сцене. Второй не создаётся.", "OK");
                Selection.activeObject = Object.FindFirstObjectByType<DayNightCycle>();
                return;
            }

            Material mat = CreateSkyMaterial();
            if (mat == null) return;

            // Ищем существующий Directional Light — новый не создаём.
            Light sun = RenderSettings.sun;
            int directionalCount = 0;
            var report = new StringBuilder();
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                directionalCount++;
                report.AppendLine(" • " + l.name);
                if (sun == null || sun.type != LightType.Directional) sun = l;
            }

            if (sun == null)
            {
                EditorUtility.DisplayDialog("Day Night",
                    "В сцене нет Directional Light. Назначьте свет вручную в поле Sun Light после создания объекта.", "OK");
            }
            else if (directionalCount > 1)
            {
                EditorUtility.DisplayDialog("Day Night",
                    $"В сцене {directionalCount} Directional Light:\n{report}\nБудет использован '{sun.name}'. Остальные лучше отключить — иначе будут два «солнца».", "OK");
            }

            var go = new GameObject("DayNightCycle");
            Undo.RegisterCreatedObjectUndo(go, "Add DayNightCycle");
            var cycle = go.AddComponent<DayNightCycle>();

            var so = new SerializedObject(cycle);
            so.FindProperty("sunLight").objectReferenceValue = sun;
            so.FindProperty("skyMaterial").objectReferenceValue = mat;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }
    }
}
#endif

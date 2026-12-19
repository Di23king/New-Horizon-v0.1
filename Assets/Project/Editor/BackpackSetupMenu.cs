// Меню Stage 2:
//   NEW HORIZON → UI → Apply Backpack Layout (stage 2)  — достраивает UI и вешает компоненты в открытой сцене.
//   NEW HORIZON → Items → Create Sample Backpacks       — создаёт 3 тестовых рюкзака (разная ёмкость) с иконками.
// Ничего не удаляет, визуальный стиль Stage 1 не меняет. Повторный запуск безопасен.
#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace NewHorizon.UI.EditorTools
{
    public static class BackpackSetupMenu
    {
        private const string ItemsFolder = "Assets/Project/Data/Items/Backpacks";

        // Те же цвета и геометрия, что в Stage 1.
        private static readonly Color PanelFill = new Color(0.035f, 0.065f, 0.095f, 0.82f);
        private static readonly Color FrameDim = new Color(0.30f, 0.78f, 1f, 0.35f);
        private static readonly Color TextMain = new Color(0.82f, 0.94f, 1f, 1f);
        private static readonly Color TextDim = new Color(0.55f, 0.75f, 0.88f, 0.9f);

        private const float SidePad = 24f;
        private const float Cell = 72f;
        private const float Gap = 8f;
        private const int Columns = 9;
        private const float HeaderHeight = 36f;
        private const float BottomPad = 10f;
        private const float GapUnderPanel = 8f;

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private static Sprite rounded;
        private static Sprite Rounded =>
            rounded != null ? rounded : (rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));

        // ================================================================ UI

        [MenuItem("NEW HORIZON/UI/Apply Backpack Layout (stage 2)")]
        public static void ApplyLayout()
        {
            InventoryUI ui = Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
            PlayerInventory inventory = Object.FindFirstObjectByType<PlayerInventory>(FindObjectsInactive.Include);

            if (ui == null || inventory == null)
            {
                EditorUtility.DisplayDialog("Backpack Layout",
                    "Не найден InventoryUI или PlayerInventory. Откройте Ocean_Test.", "OK");
                return;
            }

            SerializedObject uiSo = new SerializedObject(ui);
            GameObject panelGo = uiSo.FindProperty("inventoryPanel").objectReferenceValue as GameObject;
            InventorySlotUI template = uiSo.FindProperty("slotPrefab").objectReferenceValue as InventorySlotUI;

            RectTransform equip = panelGo != null ? panelGo.transform.Find("EquipmentPanel") as RectTransform : null;

            if (panelGo == null || template == null || equip == null)
            {
                EditorUtility.DisplayDialog("Backpack Layout",
                    "Не найдены InventoryPanel / Slot Prefab / EquipmentPanel. Сначала примените Stage 1.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Apply Backpack Layout");
            int undoGroup = Undo.GetCurrentGroup();
            Undo.RegisterFullObjectHierarchyUndo(panelGo, "Apply Backpack Layout");

            // --- Компоненты на игроке ---
            GameObject player = inventory.gameObject;

            PlayerEquipment equipment = player.GetComponent<PlayerEquipment>();
            if (equipment == null)
                equipment = Undo.AddComponent<PlayerEquipment>(player);

            PlayerBackpack backpack = player.GetComponent<PlayerBackpack>();
            if (backpack == null)
                backpack = Undo.AddComponent<PlayerBackpack>(player);

            SerializedObject backpackSo = new SerializedObject(backpack);
            backpackSo.FindProperty("equipment").objectReferenceValue = equipment;
            backpackSo.FindProperty("inventory").objectReferenceValue = inventory;
            backpackSo.ApplyModifiedProperties();

            // --- Слоты экипировки как настоящие слоты ---
            InventorySlotUI[] equipmentSlotUIs = SetupEquipmentSlots(equip, template);

            EquipmentUI equipmentUI = equip.GetComponent<EquipmentUI>();
            if (equipmentUI == null)
                equipmentUI = Undo.AddComponent<EquipmentUI>(equip.gameObject);

            SerializedObject equipSo = new SerializedObject(equipmentUI);
            equipSo.FindProperty("equipment").objectReferenceValue = equipment;
            SerializedProperty array = equipSo.FindProperty("slotUIs");
            array.arraySize = equipmentSlotUIs.Length;
            for (int i = 0; i < equipmentSlotUIs.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = equipmentSlotUIs[i];
            equipSo.ApplyModifiedProperties();

            // --- Секция рюкзака ---
            BuildBackpackSection((RectTransform)panelGo.transform, template, backpack);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(panelGo.scene);
            Debug.Log("[BackpackLayout] Готово. Сохраните сцену (Ctrl+S). Тестовые рюкзаки: NEW HORIZON → Items → Create Sample Backpacks.");
        }

        private static InventorySlotUI[] SetupEquipmentSlots(RectTransform equip, InventorySlotUI template)
        {
            string[] names = { "HelmetSlot", "ArmorSlot", "BackpackSlot", "UtilitySlot_1", "UtilitySlot_2" };
            InventorySlotUI[] result = new InventorySlotUI[names.Length];

            Transform iconSource = template.transform.Find("ItemIcon");
            Transform quantitySource = template.transform.Find("ItemQuantity");

            if (iconSource == null || quantitySource == null)
            {
                Debug.LogError("[BackpackLayout] В шаблоне слота нет ItemIcon / ItemQuantity.");
                return result;
            }

            for (int i = 0; i < names.Length; i++)
            {
                Transform slot = equip.Find(names[i]);

                if (slot == null)
                    slot = equip.Find("UtilityEquipmentPanel/" + names[i]);

                if (slot == null)
                {
                    Debug.LogWarning($"[BackpackLayout] Слот '{names[i]}' не найден.");
                    continue;
                }

                Transform icon = EnsureChild(slot, "ItemIcon", iconSource);
                Transform quantity = EnsureChild(slot, "ItemQuantity", quantitySource);

                RectTransform iconRt = (RectTransform)icon;
                iconRt.anchorMin = Vector2.zero;
                iconRt.anchorMax = Vector2.one;
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.offsetMin = new Vector2(6f, 6f);
                iconRt.offsetMax = new Vector2(-6f, -6f);

                Image iconImage = icon.GetComponent<Image>();
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                iconImage.enabled = false;

                RectTransform quantityRt = (RectTransform)quantity;
                quantityRt.anchorMin = new Vector2(1f, 0f);
                quantityRt.anchorMax = new Vector2(1f, 0f);
                quantityRt.pivot = new Vector2(1f, 0f);
                quantityRt.anchoredPosition = new Vector2(-3f, 2f);
                quantityRt.sizeDelta = new Vector2(30f, 16f);

                TMP_Text quantityText = quantity.GetComponent<TMP_Text>();
                quantityText.fontSize = 13f;
                quantityText.raycastTarget = false;
                quantityText.text = string.Empty;

                // Порядок отрисовки: рамка → иконка → количество → подпись.
                int frameIndex = slot.Find("NHFrame") != null ? 1 : 0;
                icon.SetSiblingIndex(frameIndex);
                quantity.SetSiblingIndex(frameIndex + 1);

                InventorySlotUI slotUI = slot.GetComponent<InventorySlotUI>();
                if (slotUI == null)
                    slotUI = Undo.AddComponent<InventorySlotUI>(slot.gameObject);

                SerializedObject so = new SerializedObject(slotUI);
                so.FindProperty("itemIcon").objectReferenceValue = iconImage;
                so.FindProperty("itemQuantity").objectReferenceValue = quantityText;
                so.ApplyModifiedProperties();

                result[i] = slotUI;
            }

            return result;
        }

        private static void BuildBackpackSection(RectTransform panelRt, InventorySlotUI template, PlayerBackpack backpack)
        {
            float gridWidth = Columns * Cell + (Columns - 1) * Gap;
            float sectionWidth = SidePad * 2f + gridWidth;
            float maxRows = Mathf.Ceil(BackpackItemDefinition.MaxCapacity / (float)Columns);
            float maxHeight = HeaderHeight + maxRows * Cell + (maxRows - 1) * Gap + BottomPad;

            // --- Корень (всегда активен, прозрачен, пока рюкзака нет) ---
            RectTransform root = EnsureRect(panelRt, "BackpackSection");
            SetRect(root, TopLeft, TopLeft, TopLeft,
                new Vector2(0f, -(panelRt.rect.height + GapUnderPanel)), new Vector2(sectionWidth, maxHeight));

            CanvasGroup group = GetOrAdd<CanvasGroup>(root.gameObject);
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // --- Содержимое ---
            RectTransform content = EnsureRect(root, "Content");
            SetRect(content, TopLeft, TopLeft, TopLeft, Vector2.zero, new Vector2(sectionWidth, maxHeight));

            Image bg = GetOrAdd<Image>(content.gameObject);
            bg.sprite = Rounded;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1f;
            bg.color = PanelFill;
            bg.raycastTarget = true;
            EnsureFrame(content);

            // --- Заголовок и счётчик (клоны заголовка Stage 1) ---
            RectTransform inventoryTitle = panelRt.Find("InventoryTitle") as RectTransform;

            TMP_Text title = EnsureLabel(content, "Title", inventoryTitle, TextAlignmentOptions.MidlineLeft,
                new Vector2(0f, 1f), new Vector2(SidePad, -4f), new Vector2(400f, 30f), 18f, TextMain, "РЮКЗАК");

            TMP_Text capacity = EnsureLabel(content, "Capacity", inventoryTitle, TextAlignmentOptions.MidlineRight,
                new Vector2(1f, 1f), new Vector2(-SidePad, -4f), new Vector2(160f, 30f), 16f, TextDim, "0 / 0");

            // --- Корень сетки слотов ---
            RectTransform slots = EnsureRect(content, "Slots");
            SetRect(slots, TopLeft, TopLeft, TopLeft, new Vector2(SidePad, -HeaderHeight),
                new Vector2(gridWidth, maxHeight - HeaderHeight - BottomPad));

            GridLayoutGroup grid = GetOrAdd<GridLayoutGroup>(slots.gameObject);
            grid.cellSize = new Vector2(Cell, Cell);
            grid.spacing = new Vector2(Gap, Gap);
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;

            // --- Компонент секции ---
            BackpackSectionUI section = root.GetComponent<BackpackSectionUI>();
            if (section == null)
                section = Undo.AddComponent<BackpackSectionUI>(root.gameObject);

            SerializedObject so = new SerializedObject(section);
            so.FindProperty("playerBackpack").objectReferenceValue = backpack;
            so.FindProperty("slotTemplate").objectReferenceValue = template;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("content").objectReferenceValue = content;
            so.FindProperty("slotsRoot").objectReferenceValue = slots;
            so.FindProperty("titleLabel").objectReferenceValue = title;
            so.FindProperty("capacityLabel").objectReferenceValue = capacity;
            so.ApplyModifiedProperties();

            // Рюкзака по умолчанию нет — секция полностью скрыта.
            content.gameObject.SetActive(false);
        }

        private static TMP_Text EnsureLabel(Transform parent, string name, Transform source,
            TextAlignmentOptions alignment, Vector2 anchor, Vector2 position, Vector2 size,
            float fontSize, Color color, string text)
        {
            Transform t = parent.Find(name);

            if (t == null)
            {
                if (source == null)
                {
                    GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                    Undo.RegisterCreatedObjectUndo(go, "Create label");
                    go.transform.SetParent(parent, false);
                    t = go.transform;
                }
                else
                {
                    GameObject clone = Object.Instantiate(source.gameObject, parent);
                    clone.name = name;
                    Undo.RegisterCreatedObjectUndo(clone, "Create label");
                    t = clone.transform;
                }
            }

            SetRect((RectTransform)t, anchor, anchor, anchor, position, size);

            TMP_Text tmp = t.GetComponent<TMP_Text>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.characterSpacing = 1f;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        // ================================================================ Примеры предметов

        [MenuItem("NEW HORIZON/Items/Create Sample Backpacks")]
        public static void CreateSampleBackpacks()
        {
            EnsureFolder("Assets/Project/Data", "Items");
            EnsureFolder("Assets/Project/Data/Items", "Backpacks");

            CreateBackpack("Backpack_Small", "backpack_small", "Малый рюкзак", 8,
                "Небольшой рюкзак на 8 слотов.", new Color(0.55f, 0.42f, 0.28f));
            CreateBackpack("Backpack_Medium", "backpack_medium", "Рюкзак", 16,
                "Обычный рюкзак на 16 слотов.", new Color(0.30f, 0.52f, 0.62f));
            CreateBackpack("Backpack_Large", "backpack_large", "Большой рюкзак", 27,
                "Вместительный рюкзак на 27 слотов.", new Color(0.35f, 0.58f, 0.36f));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BackpackSetup] Тестовые рюкзаки созданы в {ItemsFolder}. " +
                      "Чтобы получить рюкзак: PlayerInventory → Debug Item = рюкзак → меню ⋮ → Debug: Add Item.");
        }

        private static void CreateBackpack(string fileName, string id, string displayName, int capacity,
            string description, Color color)
        {
            string path = $"{ItemsFolder}/{fileName}.asset";

            if (AssetDatabase.LoadAssetAtPath<BackpackItemDefinition>(path) != null)
                return;

            string iconPath = $"{ItemsFolder}/{fileName}_Icon.png";
            Sprite icon = CreateIcon(iconPath, color);

            BackpackItemDefinition asset = ScriptableObject.CreateInstance<BackpackItemDefinition>();
            AssetDatabase.CreateAsset(asset, path);

            SerializedObject so = new SerializedObject(asset);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("description").stringValue = description;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("capacity").intValue = capacity;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(asset);
        }

        // Простая процедурная иконка рюкзака (замените на свою графику в ассете предмета).
        private static Sprite CreateIcon(string path, Color body)
        {
            const int size = 64;
            Color32[] px = new Color32[size * size];
            Color dark = body * 0.65f;
            dark.a = 1f;
            Color light = Color.Lerp(body, Color.white, 0.35f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = Color.clear;

                    if (InRoundRect(x, y, 16, 6, 48, 46, 8)) c = body;
                    if (InRoundRect(x, y, 20, 36, 44, 54, 9)) c = dark;          // клапан
                    if (InRoundRect(x, y, 23, 10, 41, 24, 4)) c = dark;          // карман
                    if (InRoundRect(x, y, 29, 50, 35, 60, 3)) c = light;         // ручка
                    if (InRoundRect(x, y, 29, 34, 35, 40, 2)) c = light;         // застёжка

                    px[y * size + x] = c;
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static bool InRoundRect(int x, int y, int x0, int y0, int x1, int y1, int r)
        {
            if (x < x0 || x >= x1 || y < y0 || y >= y1)
                return false;

            int cx = Mathf.Clamp(x, x0 + r, x1 - 1 - r);
            int cy = Mathf.Clamp(y, y0 + r, y1 - 1 - r);
            int dx = x - cx;
            int dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
                AssetDatabase.CreateFolder(parent, name);
        }

        // ================================================================ Помощники

        private static Transform EnsureChild(Transform parent, string name, Transform source)
        {
            Transform t = parent.Find(name);

            if (t != null)
                return t;

            GameObject clone = Object.Instantiate(source.gameObject, parent);
            clone.name = name;
            clone.SetActive(true);
            Undo.RegisterCreatedObjectUndo(clone, "Create " + name);
            return clone.transform;
        }

        private static RectTransform EnsureRect(Transform parent, string name)
        {
            Transform t = parent.Find(name);

            if (t != null)
                return (RectTransform)t;

            GameObject go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void EnsureFrame(RectTransform parent)
        {
            Transform t = parent.Find("NHFrame");
            GameObject go;

            if (t == null)
            {
                go = new GameObject("NHFrame", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(go, "Create frame");
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = t.gameObject;
            }

            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = go.GetComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.fillCenter = false;
            img.pixelsPerUnitMultiplier = 2f;
            img.color = FrameDim;
            img.raycastTarget = false;

            go.transform.SetAsFirstSibling();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = size;
        }
    }
}
#endif

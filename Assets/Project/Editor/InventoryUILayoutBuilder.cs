// Меню: NEW HORIZON → UI → Apply Inventory Layout (stage 1).
// Перестраивает визуал инвентаря в ОТКРЫТОЙ сцене (Ocean_Test): стиль панелей, сетка 9x4,
// панель экипировки (5 слотов), затемнение фона, плавная анимация, необязательное размытие.
// Ничего не удаляет: лишние слоты экипировки только выключаются. Операция одна (Ctrl+Z откатывает),
// повторный запуск безопасен (существующие объекты переиспользуются).
#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace NewHorizon.UI.EditorTools
{
    public static class InventoryUILayoutBuilder
    {
        private const string ProfilePath = "Assets/Project/UI/Inventory/InventoryBlurProfile.asset";

        // Палитра
        private static readonly Color PanelFill = new Color(0.035f, 0.065f, 0.095f, 0.82f);
        private static readonly Color EquipFill = new Color(0.05f, 0.09f, 0.13f, 0.55f);
        private static readonly Color SlotFill = new Color(0.07f, 0.12f, 0.17f, 0.80f);
        private static readonly Color SlotFillHover = new Color(0.10f, 0.20f, 0.28f, 0.92f);
        private static readonly Color FrameDim = new Color(0.30f, 0.78f, 1f, 0.35f);
        private static readonly Color FrameHover = new Color(0.40f, 0.88f, 1f, 1f);
        private static readonly Color TextMain = new Color(0.82f, 0.94f, 1f, 1f);
        private static readonly Color TextDim = new Color(0.55f, 0.75f, 0.88f, 0.9f);
        private static readonly Color BackdropColor = new Color(0f, 0.02f, 0.04f, 0.55f);

        // Геометрия (опорное разрешение Canvas 1920x1080)
        private const float Pad = 24f;
        private const float Cell = 72f;
        private const float Gap = 8f;
        private const int Columns = 9;
        private const int Rows = 4;
        private const float EquipWidth = 148f;
        private const float EquipSlot = 52f;
        private const float EquipGap = 6f;
        private const float ContentTop = 64f;
        private const float PanelCenterY = 110f; // выше центра; хотбар внизу не перекрывается

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);

        private static Sprite rounded;
        private static Sprite Rounded =>
            rounded != null ? rounded : (rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));

        [MenuItem("NEW HORIZON/UI/Apply Inventory Layout (stage 1)")]
        public static void Apply()
        {
            InventoryUI ui = Object.FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);

            if (ui == null)
            {
                EditorUtility.DisplayDialog("Inventory Layout",
                    "InventoryUI не найден в открытой сцене. Откройте Ocean_Test.", "OK");
                return;
            }

            SerializedObject uiSo = new SerializedObject(ui);
            GameObject panelGo = uiSo.FindProperty("inventoryPanel").objectReferenceValue as GameObject;
            RectTransform gridRt = uiSo.FindProperty("slotsParent").objectReferenceValue as RectTransform;
            InventorySlotUI template = uiSo.FindProperty("slotPrefab").objectReferenceValue as InventorySlotUI;

            if (panelGo == null || gridRt == null || template == null)
            {
                EditorUtility.DisplayDialog("Inventory Layout",
                    "В InventoryUI не назначены Inventory Panel / Slots Parent / Slot Prefab.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Apply Inventory Layout");
            int undoGroup = Undo.GetCurrentGroup();
            Undo.RegisterFullObjectHierarchyUndo(panelGo, "Apply Inventory Layout");

            RectTransform panelRt = (RectTransform)panelGo.transform;
            Transform canvasTf = panelRt.parent;

            float gridW = Columns * Cell + (Columns - 1) * Gap;
            float gridH = Rows * Cell + (Rows - 1) * Gap;
            float equipX = Pad + gridW + Pad;
            float panelW = equipX + EquipWidth + Pad;
            float panelH = ContentTop + gridH + Pad;

            // --- Корневая панель ---
            SetRect(panelRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, PanelCenterY), new Vector2(panelW, panelH));
            StyleImage(GetOrAdd<Image>(panelGo), PanelFill, true);
            EnsureFrame(panelRt, FrameDim);

            // --- Заголовки ---
            RectTransform title = panelRt.Find("InventoryTitle") as RectTransform;

            if (title != null)
            {
                SetRect(title, TopLeft, TopLeft, TopLeft, new Vector2(Pad, -16f), new Vector2(400f, 36f));
                StyleText(title.GetComponent<TMP_Text>(), null, 22f, TextMain, TextAlignmentOptions.MidlineLeft, 2f);
            }

            // --- Сетка 9x4 ---
            SetRect(gridRt, TopLeft, TopLeft, TopLeft, new Vector2(Pad, -ContentTop), new Vector2(gridW, gridH));

            Image gridImage = gridRt.GetComponent<Image>();
            if (gridImage != null)
                gridImage.color = Color.clear;

            GridLayoutGroup grid = GetOrAdd<GridLayoutGroup>(gridRt.gameObject);
            grid.cellSize = new Vector2(Cell, Cell);
            grid.spacing = new Vector2(Gap, Gap);
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;

            // --- Шаблон слота (клонируется в InventoryUI.CreateSlots) ---
            StyleSlotTemplate(template.gameObject);

            // --- Экипировка ---
            BuildEquipment(panelRt, title, equipX, EquipWidth, gridH);

            // --- Затемнение, анимация, размытие ---
            CanvasGroup backdrop = EnsureBackdrop(canvasTf, panelRt);
            Volume blur = EnsureBlurVolume();

            InventoryPanelAnimator animator = panelGo.GetComponent<InventoryPanelAnimator>();
            if (animator == null)
                animator = Undo.AddComponent<InventoryPanelAnimator>(panelGo);

            SerializedObject animSo = new SerializedObject(animator);
            animSo.FindProperty("backdropGroup").objectReferenceValue = backdrop;
            animSo.FindProperty("blurVolume").objectReferenceValue = blur;
            animSo.ApplyModifiedProperties();

            uiSo.FindProperty("panelAnimator").objectReferenceValue = animator;
            uiSo.ApplyModifiedProperties();

            // --- 36 слотов (9x4) ---
            PlayerInventory inventory = Object.FindFirstObjectByType<PlayerInventory>(FindObjectsInactive.Include);

            if (inventory != null)
            {
                SerializedObject invSo = new SerializedObject(inventory);
                SerializedProperty count = invSo.FindProperty("slotCount");
                int previous = count.intValue;
                count.intValue = Columns * Rows;
                invSo.ApplyModifiedProperties();

                if (previous != Columns * Rows)
                    Debug.Log($"[InventoryLayout] PlayerInventory.slotCount: {previous} → {Columns * Rows}.", inventory);
            }
            else
            {
                Debug.LogWarning("[InventoryLayout] PlayerInventory не найден: задайте Slot Count = 36 вручную.");
            }

            // Панель должна остаться выключенной (её выключает InventoryUI в Awake, но так чище в сцене).
            panelGo.SetActive(false);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(panelGo.scene);
            Debug.Log("[InventoryLayout] Готово. Сохраните сцену (Ctrl+S) и запустите игру. Tab — открыть инвентарь.");
        }

        // ---------------------------------------------------------------- Экипировка

        private static void BuildEquipment(RectTransform panelRt, RectTransform inventoryTitle,
            float x, float width, float height)
        {
            RectTransform equip = panelRt.Find("EquipmentPanel") as RectTransform;

            if (equip == null)
            {
                Debug.LogWarning("[InventoryLayout] EquipmentPanel не найден — экипировка пропущена.");
                return;
            }

            SetRect(equip, TopLeft, TopLeft, TopLeft, new Vector2(x, -ContentTop), new Vector2(width, height));
            StyleImage(GetOrAdd<Image>(equip.gameObject), EquipFill, true);
            EnsureFrame(equip, FrameDim);

            // Заголовок панели
            RectTransform equipTitle = panelRt.Find("EquipmentTitle") as RectTransform;

            if (equipTitle == null && inventoryTitle != null)
            {
                GameObject clone = Object.Instantiate(inventoryTitle.gameObject, panelRt);
                clone.name = "EquipmentTitle";
                Undo.RegisterCreatedObjectUndo(clone, "Create EquipmentTitle");
                equipTitle = (RectTransform)clone.transform;
            }

            if (equipTitle != null)
            {
                SetRect(equipTitle, TopLeft, TopLeft, TopLeft, new Vector2(x + 4f, -16f), new Vector2(width, 36f));
                StyleText(equipTitle.GetComponent<TMP_Text>(), "ЭКИПИРОВКА", 18f, TextMain,
                    TextAlignmentOptions.MidlineLeft, 1f);
            }

            // Пять слотов сверху вниз: голова, броня, рюкзак, доп. №1, доп. №2.
            string[] paths =
            {
                "HelmetSlot",
                "ArmorSlot",
                "BackpackSlot",
                "UtilityEquipmentPanel/UtilitySlot_1",
                "UtilityEquipmentPanel/UtilitySlot_2"
            };

            string[] labels = { "ГОЛОВА", "БРОНЯ", "РЮКЗАК", "ДОП. 1", "ДОП. 2" };

            Transform labelSource = equip.Find("HelmetSlot/SlotLabel");

            for (int i = 0; i < paths.Length; i++)
            {
                Transform slot = equip.Find(paths[i]);

                if (slot == null)
                {
                    Debug.LogWarning($"[InventoryLayout] Слот экипировки '{paths[i]}' не найден.");
                    continue;
                }

                if (slot.parent != equip)
                    slot.SetParent(equip, false);

                RectTransform slotRt = (RectTransform)slot;
                SetRect(slotRt, TopLeft, TopLeft, TopLeft,
                    new Vector2(12f, -12f - i * (EquipSlot + EquipGap)), new Vector2(EquipSlot, EquipSlot));

                Image fill = GetOrAdd<Image>(slot.gameObject);
                StyleImage(fill, SlotFill, true);
                Image frame = EnsureFrame(slotRt, FrameDim);
                AttachHover(slot.gameObject, frame, fill);

                Transform label = slot.Find("SlotLabel");

                if (label == null && labelSource != null)
                {
                    GameObject clone = Object.Instantiate(labelSource.gameObject, slot);
                    clone.name = "SlotLabel";
                    Undo.RegisterCreatedObjectUndo(clone, "Create SlotLabel");
                    label = clone.transform;
                }

                if (label != null)
                {
                    SetRect((RectTransform)label, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                        new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(76f, 24f));
                    StyleText(label.GetComponent<TMP_Text>(), labels[i], 13f, TextDim,
                        TextAlignmentOptions.MidlineLeft, 1f);
                }
            }

            // Лишние плейсхолдеры (не входят в 5 слотов) только скрываем.
            DisableIfExists(equip, "BodySlot");
            DisableIfExists(equip, "PocketSlot");
            DisableIfExists(equip, "UtilityEquipmentPanel");
        }

        private static void DisableIfExists(Transform parent, string childName)
        {
            Transform t = parent.Find(childName);

            if (t != null)
                t.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Слот инвентаря

        private static void StyleSlotTemplate(GameObject template)
        {
            Undo.RegisterFullObjectHierarchyUndo(template, "Style slot template");

            Image fill = GetOrAdd<Image>(template);
            StyleImage(fill, SlotFill, true);

            Transform border = template.transform.Find("SlotBorder");
            Image frame = null;

            if (border != null)
            {
                Stretch((RectTransform)border);
                frame = border.GetComponent<Image>();

                if (frame != null)
                    ConfigureFrame(frame, FrameDim);
            }

            AttachHover(template, frame, fill);
        }

        private static void AttachHover(GameObject go, Graphic frame, Graphic fill)
        {
            InventorySlotHover hover = go.GetComponent<InventorySlotHover>();

            if (hover == null)
                hover = Undo.AddComponent<InventorySlotHover>(go);

            Undo.RecordObject(hover, "Configure slot hover");
            hover.Configure(frame, fill, FrameDim, FrameHover, SlotFill, SlotFillHover);
            EditorUtility.SetDirty(hover);
        }

        // ---------------------------------------------------------------- Фон, размытие

        private static CanvasGroup EnsureBackdrop(Transform canvasTf, RectTransform panelRt)
        {
            Transform existing = canvasTf.Find("InventoryBackdrop");
            GameObject go;

            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject("InventoryBackdrop", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
                Undo.RegisterCreatedObjectUndo(go, "Create InventoryBackdrop");
                go.transform.SetParent(canvasTf, false);
            }

            Stretch((RectTransform)go.transform);

            Image img = go.GetComponent<Image>();
            img.sprite = null;
            img.color = BackdropColor;
            img.raycastTarget = true;

            // Сразу под инвентарём, но под хотбаром и HUD: они остаются яркими и кликабельными.
            go.transform.SetSiblingIndex(panelRt.GetSiblingIndex());
            go.SetActive(false);

            return go.GetComponent<CanvasGroup>();
        }

        private static Volume EnsureBlurVolume()
        {
            GameObject go = GameObject.Find("InventoryBlurVolume");

            if (go == null)
            {
                go = new GameObject("InventoryBlurVolume");
                Undo.RegisterCreatedObjectUndo(go, "Create InventoryBlurVolume");
            }

            Volume volume = go.GetComponent<Volume>();

            if (volume == null)
                volume = Undo.AddComponent<Volume>(go);

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);

                DepthOfField dof = profile.Add<DepthOfField>(true);
                dof.mode.Override(DepthOfFieldMode.Gaussian);
                dof.gaussianStart.Override(0f);
                dof.gaussianEnd.Override(1f);
                dof.gaussianMaxRadius.Override(1.5f);
                AssetDatabase.AddObjectToAsset(dof, profile);

                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
            }

            volume.isGlobal = true;
            volume.priority = 50f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);

            return volume;
        }

        // ---------------------------------------------------------------- Помощники

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        private static void StyleImage(Image img, Color color, bool raycast)
        {
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.fillCenter = true;
            img.color = color;
            img.raycastTarget = raycast;
        }

        private static void ConfigureFrame(Image img, Color color)
        {
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.fillCenter = false;            // только контур
            img.pixelsPerUnitMultiplier = 2f;  // тонкая линия
            img.color = color;
            img.raycastTarget = false;
        }

        private static Image EnsureFrame(RectTransform parent, Color color)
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

            Stretch((RectTransform)go.transform);

            Image img = go.GetComponent<Image>();
            ConfigureFrame(img, color);
            go.transform.SetAsFirstSibling();

            return img;
        }

        private static void StyleText(TMP_Text text, string value, float size, Color color,
            TextAlignmentOptions alignment, float spacing)
        {
            if (text == null)
                return;

            if (value != null)
                text.text = value;

            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.characterSpacing = spacing;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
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

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
#endif

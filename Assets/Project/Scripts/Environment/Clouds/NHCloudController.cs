// NEW HORIZON — NH Procedural Clouds, часть 3.
// Связывает NHCloudTextureSet (текстуры) и NH_ProceduralClouds.shader (отрисовка):
//  • строит лёгкий купол облаков (1 меш, 1 материал, 1 draw call) и ведёт его за камерой;
//  • двигает 4 слоя через UV Offset (_CloudTexN_ST) с разной скоростью/масштабом;
//  • красит облака по DayNightCycle (рассвет / день / закат / ночь);
//  • Low / Medium / High.
// Unity 6 / URP 17. Не создаёт камер, текстур и Render Pass. Не меняет другие системы.

using System;
using UnityEngine;
using UnityEngine.Rendering;
using NewHorizon.DayNight;

namespace NewHorizon.Clouds
{
    public enum NHCloudQuality
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    /// <summary>Параметры одного слоя облаков.</summary>
    [Serializable]
    public class NHCloudLayerSettings
    {
        [Tooltip("Вес слоя в итоговой плотности (0 = слой выключен).")]
        [Range(0f, 2f)] public float weight = 1f;

        [Tooltip("Множитель тайлинга слоя (передаётся в _LayerScales). Больше — мельче облака.")]
        [Range(0.1f, 6f)] public float scale = 1f;

        [Tooltip("Скорость движения в единицах купола в секунду. Не зависит от Scale.")]
        [Range(0f, 0.05f)] public float speed = 0.004f;

        [Tooltip("Поворот направления слоя относительно общего ветра (градусы).")]
        [Range(-90f, 90f)] public float directionOffset = 0f;

        public NHCloudLayerSettings() { }

        public NHCloudLayerSettings(float weight, float scale, float speed, float directionOffset)
        {
            this.weight = weight;
            this.scale = scale;
            this.speed = speed;
            this.directionOffset = directionOffset;
        }
    }

    /// <summary>Пресет качества: плотность меша купола и использование 4-го слоя.</summary>
    [Serializable]
    public struct NHCloudQualityPreset
    {
        [Tooltip("Число сегментов по азимуту.")]
        [Range(8, 128)] public int domeSegments;

        [Tooltip("Число колец по высоте (плотнее у горизонта).")]
        [Range(3, 64)] public int domeRings;

        [Tooltip("Использовать 4-й слой. См. поле Cloud Material Low в контроллере.")]
        public bool useFourthLayer;

        public NHCloudQualityPreset(int segments, int rings, bool fourthLayer)
        {
            domeSegments = segments;
            domeRings = rings;
            useFourthLayer = fourthLayer;
        }
    }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)] // после DayNightCycle (-100): читаем уже обновлённое время суток
    [AddComponentMenu("NEW HORIZON/Clouds/NH Cloud Controller")]
    public sealed class NHCloudController : MonoBehaviour
    {
        const string ShaderName = "NewHorizon/Clouds/NH Procedural Clouds";
        const string KeywordDensityAlpha = "_NH_DENSITY_ALPHA";
        const int LayerCount = 4;

        // ---------- ID свойств шейдера NH_ProceduralClouds.shader ----------
        static readonly int[] TexIds =
        {
            Shader.PropertyToID("_CloudTex0"), Shader.PropertyToID("_CloudTex1"),
            Shader.PropertyToID("_CloudTex2"), Shader.PropertyToID("_CloudTex3")
        };
        static readonly int LayerWeightsId = Shader.PropertyToID("_LayerWeights");
        static readonly int LayerScalesId = Shader.PropertyToID("_LayerScales");
        static readonly int ThresholdId = Shader.PropertyToID("_Threshold");
        static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        static readonly int DensityId = Shader.PropertyToID("_Density");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int DensityFromAlphaId = Shader.PropertyToID("_DensityFromAlpha");

        static readonly string[] RequiredShaderProperties =
        {
            "_CloudTex0", "_CloudTex1", "_CloudTex2", "_CloudTex3",
            "_LayerWeights", "_LayerScales", "_Threshold", "_Softness",
            "_Density", "_Opacity", "_Color"
        };

        // ---------------- Ссылки ----------------
        [Header("Ссылки")]
        [Tooltip("Компонент NHCloudTextureSet с готовыми текстурами (часть 1–2).")]
        [SerializeField] NHCloudTextureSet textureSet;

        [Tooltip("Материал на шейдере NewHorizon/Clouds/NH Procedural Clouds (с включённым Use 4th Layer). Во время игры используется его копия.")]
        [SerializeField] Material cloudMaterial;

        [Tooltip("Необязательно. Копия материала с ВЫКЛЮЧЕННЫМ Use 4th Layer — для Low. Без неё Low лишь обнуляет вес 4-го слоя (без экономии на GPU).")]
        [SerializeField] Material cloudMaterialLow;

        [Tooltip("DayNightCycle сцены. Если пусто — будет найден автоматически.")]
        [SerializeField] DayNightCycle dayNight;

        [Tooltip("Камера игрока. Если пусто — Camera.main.")]
        [SerializeField] Camera targetCamera;

        [Tooltip("Необязательно. Если задан (например, Player), купол центрируется на нём, иначе на камере.")]
        [SerializeField] Transform followTarget;

        // ---------------- Качество ----------------
        [Header("Качество")]
        [SerializeField] NHCloudQuality quality = NHCloudQuality.Medium;

        [Tooltip("Три пресета по порядку: Low, Medium, High.")]
        [SerializeField] NHCloudQualityPreset[] presets = DefaultPresets();

        // ---------------- Купол ----------------
        [Header("Купол")]
        [Tooltip("Радиус купола. Автоматически ограничивается 95% от Far Clip камеры.")]
        [SerializeField, Min(50f)] float domeRadius = 1000f;

        [Tooltip("Смещение центра купола по вертикали относительно камеры/цели.")]
        [SerializeField] float verticalOffset = 0f;

        [Tooltip("Насколько купол опускается ниже горизонта (градусы), чтобы не было щели.")]
        [SerializeField, Range(0f, 15f)] float horizonDropDegrees = 3f;

        [Tooltip("Угол над горизонтом (градусы), на котором облака становятся полностью видимыми. Ниже — плавное затухание.")]
        [SerializeField, Range(5f, 60f)] float horizonFadeDegrees = 25f;

        [Tooltip("Смягчение перспективной проекции у горизонта. Меньше — облака сильнее «сплющиваются» к горизонту.")]
        [SerializeField, Range(0.05f, 1f)] float projectionBias = 0.2f;

        [Tooltip("Общий тайлинг облаков на куполе. Больше — мельче облака.")]
        [SerializeField, Range(0.1f, 3f)] float domeTiling = 0.6f;

        [Tooltip("Render Queue купола. 2501 = после непрозрачных и скайбокса, но раньше прозрачных (океан, частицы).")]
        [SerializeField, Min(0)] int renderQueue = 2501;

        // ---------------- Слои и ветер ----------------
        [Header("Ветер")]
        [Tooltip("Направление ветра в градусах: 0° = +X, 90° = +Z.")]
        [SerializeField, Range(0f, 360f)] float windDirectionDegrees = 35f;

        [Tooltip("Общий множитель скорости всех слоёв (0 = облака стоят).")]
        [SerializeField, Range(0f, 10f)] float windSpeedMultiplier = 1f;

        [Tooltip("Двигать облака даже при Time.timeScale = 0.")]
        [SerializeField] bool useUnscaledTime = false;

        [Header("Слои (по порядку = _CloudTex0 … _CloudTex3)")]
        [SerializeField] NHCloudLayerSettings[] layers = DefaultLayers();

        // ---------------- Плотность ----------------
        [Header("Плотность (общие параметры шейдера)")]
        [SerializeField, Range(0f, 1f)] float threshold = 0.1f;
        [SerializeField, Range(0.01f, 1f)] float softness = 0.6f;
        [SerializeField, Range(0f, 4f)] float density = 1.5f;

        [Tooltip("Общий множитель непрозрачности поверх дневной/ночной.")]
        [SerializeField, Range(0f, 1f)] float cloudOpacity = 1f;

        // ---------------- День / ночь ----------------
        [Header("Цвет по времени суток")]
        [SerializeField] Color dayColor = new Color(1f, 1f, 1f, 1f);
        [SerializeField] Color dawnColor = new Color(1f, 0.78f, 0.68f, 1f);
        [SerializeField] Color sunsetColor = new Color(1f, 0.52f, 0.24f, 1f);
        [SerializeField] Color nightColor = new Color(0.07f, 0.09f, 0.15f, 1f);

        [Header("Прозрачность по времени суток")]
        [SerializeField, Range(0f, 1f)] float dayOpacity = 1f;
        [SerializeField, Range(0f, 1f)] float dawnOpacity = 0.9f;
        [SerializeField, Range(0f, 1f)] float sunsetOpacity = 0.95f;
        [Tooltip("Ночью облака полупрозрачны, чтобы звёзды и луна оставались видны.")]
        [SerializeField, Range(0f, 1f)] float nightOpacity = 0.35f;

        [Tooltip("Сила тёплых оттенков в сумерках.")]
        [SerializeField, Range(0f, 1f)] float twilightWarmth = 1f;

        [Tooltip("Время сглаживания смены цвета (сек, реальное время). 0 — мгновенно. Скрывает скачки при SetTime/SetPhase.")]
        [SerializeField, Range(0f, 5f)] float colorSmoothing = 1f;

        [Tooltip("Дневной свет, если DayNightCycle не найден (0 — ночь, 1 — день).")]
        [SerializeField, Range(0f, 1f)] float fallbackDaylight = 1f;

        // ---------------- Состояние времени выполнения ----------------
        GameObject _domeGo;
        Transform _domeTf;
        MeshFilter _meshFilter;
        MeshRenderer _renderer;
        Mesh _mesh;

        Material _mat;
        Material _matSource;

        readonly Vector2[] _offsets = new Vector2[LayerCount];

        bool _dirty = true;
        bool _meshDirty = true;
        bool _texturesBound;
        bool _lightInit;
        bool _lightForce = true;
        bool _warnedNoTextures;
        bool _warnedShader;
        bool _warnedAlpha;
        bool _warnedTextureSet;

        Color _curColor;
        float _curOpacity;
        Color _pushedColor;
        float _pushedOpacity;
        float _appliedRadius = -1f;

        DayNightCycle _subscribedDayNight;
        NHCloudTextureSet _subscribedTextureSet;

        // ---------------- Публичный API ----------------
        public NHCloudQuality Quality
        {
            get => quality;
            set => SetQuality(value);
        }

        public bool IsVisible => _renderer != null && _renderer.enabled;

        public float WindDirectionDegrees
        {
            get => windDirectionDegrees;
            set => windDirectionDegrees = Mathf.Repeat(value, 360f);
        }

        public float WindSpeedMultiplier
        {
            get => windSpeedMultiplier;
            set => windSpeedMultiplier = Mathf.Max(0f, value);
        }

        /// <summary>Сменить качество. Вызывать по событию (меню настроек), не каждый кадр.</summary>
        public void SetQuality(NHCloudQuality value)
        {
            if (quality == value && !_dirty) return;
            quality = value;
            _dirty = true;
            _meshDirty = true;
        }

        public void SetQuality(int index) =>
            SetQuality((NHCloudQuality)Mathf.Clamp(index, 0, 2));

        /// <summary>Принудительно переприменить все параметры.</summary>
        [ContextMenu("Force Refresh")]
        public void ForceRefresh()
        {
            _dirty = true;
            _meshDirty = true;
            _lightForce = true;
        }

        // ---------------- Дефолты ----------------
        static NHCloudQualityPreset[] DefaultPresets() => new[]
        {
            new NHCloudQualityPreset(32, 10, false), // Low
            new NHCloudQualityPreset(48, 16, true),  // Medium
            new NHCloudQualityPreset(64, 24, true)   // High
        };

        static NHCloudLayerSettings[] DefaultLayers() => new[]
        {
            new NHCloudLayerSettings(1.00f, 1.00f, 0.0040f, -20f),
            new NHCloudLayerSettings(1.00f, 1.31f, 0.0065f,  10f),
            new NHCloudLayerSettings(1.00f, 0.77f, 0.0025f,  25f),
            new NHCloudLayerSettings(0.75f, 1.63f, 0.0100f,  -8f)
        };

        void EnsureArrays()
        {
            if (layers == null || layers.Length != LayerCount)
            {
                var old = layers;
                layers = DefaultLayers();
                if (old != null)
                    for (int i = 0; i < Mathf.Min(old.Length, LayerCount); i++)
                        if (old[i] != null) layers[i] = old[i];
            }
            for (int i = 0; i < LayerCount; i++)
                if (layers[i] == null) layers[i] = DefaultLayers()[i];

            if (presets == null || presets.Length != 3)
            {
                var old = presets;
                presets = DefaultPresets();
                if (old != null)
                    for (int i = 0; i < Mathf.Min(old.Length, 3); i++) presets[i] = old[i];
            }
        }

        // ---------------- Жизненный цикл ----------------
        void Reset()
        {
            layers = DefaultLayers();
            presets = DefaultPresets();
        }

        void OnValidate()
        {
            EnsureArrays();
            domeRadius = Mathf.Max(50f, domeRadius);
            _dirty = true;
            _meshDirty = true;
            _lightForce = true;
        }

        void OnEnable()
        {
            EnsureArrays();
            EnsureDome();

            if (dayNight == null) dayNight = FindFirstObjectByType<DayNightCycle>();
            SubscribeDayNight();
            SubscribeTextureSet();

            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;

            _domeGo.SetActive(true);
            _renderer.enabled = false; // включится, когда текстуры будут привязаны
            _texturesBound = false;
            _dirty = true;
            _meshDirty = true;
            _lightInit = false;
            _lightForce = true;
        }

        void Start()
        {
            // К Start все Awake отработали: NHCloudTextureSet уже сгенерировал текстуры сам.
            // Если генерация на Awake там выключена — сгенерируем один раз здесь.
            if (textureSet != null && !textureSet.IsGenerated)
                textureSet.Generate();

            if (_cam == null) ResolveCamera();
            if (_cam != null) PlaceDome(_cam);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            UnsubscribeDayNight();
            UnsubscribeTextureSet();
            if (_domeGo != null) _domeGo.SetActive(false);
        }

        void OnDestroy()
        {
            if (_domeGo != null) SafeDestroy(_domeGo);
            if (_mesh != null) SafeDestroy(_mesh);
            if (_mat != null) SafeDestroy(_mat);
            _domeGo = null; _mesh = null; _mat = null;
        }

        Camera _cam;

        void ResolveCamera() => _cam = targetCamera != null ? targetCamera : Camera.main;

        void Update()
        {
            if (_domeGo == null) return;

            if (_dirty) RefreshAll();
            if (_mat == null) return;

            if (!_texturesBound && !TryBindTextures()) return;

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (dt > 0f) AdvanceLayers(dt);

            UpdateLighting(Time.unscaledDeltaTime);
        }

        void LateUpdate()
        {
            // Страховка: положение купола в конце кадра. Точное — в OnBeginCameraRendering.
            if (_domeTf == null) return;
            if (_cam == null) ResolveCamera();
            if (_cam != null) PlaceDome(_cam);
        }

        // ---------------- Следование за камерой ----------------
        void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
        {
            if (_domeTf == null || cam == null) return;

            CameraType type = cam.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;

            // Если указана рабочая камера — вторичные Game-камеры купол не двигают.
            if (type == CameraType.Game && targetCamera != null && cam != targetCamera) return;

            PlaceDome(cam);
        }

        void PlaceDome(Camera cam)
        {
            Vector3 center = followTarget != null ? followTarget.position : cam.transform.position;
            center.y += verticalOffset;
            _domeTf.position = center;

            float far = cam.farClipPlane;
            float radius = Mathf.Max(10f, Mathf.Min(domeRadius, far * 0.95f));
            if (!Mathf.Approximately(radius, _appliedRadius))
            {
                _domeTf.localScale = new Vector3(radius, radius, radius);
                _appliedRadius = radius;
            }
        }

        // ---------------- Создание объектов ----------------
        void EnsureDome()
        {
            if (_domeGo != null) return;

            // Корневой объект (не дочерний), чтобы масштаб контроллера не влиял на купол.
            _domeGo = new GameObject("NH_CloudDome (runtime)");
            _domeGo.layer = gameObject.layer;
            _domeTf = _domeGo.transform;
            _domeTf.rotation = Quaternion.identity;

            _meshFilter = _domeGo.AddComponent<MeshFilter>();
            _renderer = _domeGo.AddComponent<MeshRenderer>();

            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _renderer.allowOcclusionWhenDynamic = false;
            _renderer.enabled = false;

            _appliedRadius = -1f;
        }

        bool EnsureMaterial()
        {
            Material src = (quality == NHCloudQuality.Low && cloudMaterialLow != null)
                ? cloudMaterialLow
                : cloudMaterial;

            if (_mat != null && _matSource == src) return true;

            if (_mat != null) { SafeDestroy(_mat); _mat = null; }

            if (src != null)
            {
                _mat = new Material(src);
            }
            else
            {
                Shader sh = Shader.Find(ShaderName);
                if (sh == null)
                {
                    if (!_warnedShader)
                    {
                        _warnedShader = true;
                        Debug.LogError("[NHCloudController] Не назначен Cloud Material и не найден шейдер '" +
                                       ShaderName + "'. Назначьте материал в инспекторе.", this);
                    }
                    return false;
                }
                _mat = new Material(sh);
            }

            _mat.name = "NH_Clouds (runtime)";
            _matSource = src;
            _renderer.sharedMaterial = _mat;
            _texturesBound = false; // новый материал — текстуры нужно привязать заново

            ValidateShaderProperties(_mat);
            return true;
        }

        void ValidateShaderProperties(Material m)
        {
            string missing = null;
            for (int i = 0; i < RequiredShaderProperties.Length; i++)
                if (!m.HasProperty(RequiredShaderProperties[i]))
                    missing += RequiredShaderProperties[i] + " ";

            if (missing != null)
                Debug.LogError("[NHCloudController] В шейдере материала нет свойств: " + missing +
                               "— проверьте, что материал использует " + ShaderName + ".", this);
        }

        // ---------------- Применение параметров ----------------
        NHCloudQualityPreset GetPreset() =>
            presets[Mathf.Clamp((int)quality, 0, presets.Length - 1)];

        void RefreshAll()
        {
            _dirty = false;

            if (!EnsureMaterial()) return;
            if (_meshDirty) RebuildMesh();

            ApplyStaticParams();
            PushOffsets();
            _lightForce = true;
        }

        void ApplyStaticParams()
        {
            NHCloudQualityPreset preset = GetPreset();

            Vector4 weights = Vector4.zero;
            Vector4 scales = Vector4.zero;
            for (int i = 0; i < LayerCount; i++)
            {
                NHCloudLayerSettings l = layers[i];
                weights[i] = l.weight;
                scales[i] = l.scale * domeTiling;
            }

            // Low без отдельного материала: слой не вносит вклад (сэмпл останется, если keyword включён).
            if (!preset.useFourthLayer) weights.w = 0f;

            _mat.SetVector(LayerWeightsId, weights);
            _mat.SetVector(LayerScalesId, scales);
            _mat.SetFloat(ThresholdId, threshold);
            _mat.SetFloat(SoftnessId, softness);
            _mat.SetFloat(DensityId, density);
            _mat.renderQueue = renderQueue;

            // Tiling в _ST держим 1: весь тайлинг идёт через _LayerScales.
            for (int i = 0; i < LayerCount; i++)
                _mat.SetTextureScale(TexIds[i], Vector2.one);
        }

        bool TryBindTextures()
        {
            if (_mat == null) return false;

            if (textureSet == null || !textureSet.IsGenerated)
            {
                if (!_warnedNoTextures)
                {
                    _warnedNoTextures = true;
                    Debug.LogWarning("[NHCloudController] Текстуры ещё не сгенерированы или не назначен NHCloudTextureSet. " +
                                     "Облака скрыты до появления текстур.", this);
                }
                _renderer.enabled = false;
                return false;
            }

            for (int i = 0; i < LayerCount; i++)
            {
                Texture2D tex = textureSet.GetTexture(i);
                if (tex == null) { _renderer.enabled = false; return false; }
                _mat.SetTexture(TexIds[i], tex);
            }

            AlignDensityKeyword();
            ValidateTextureSet();

            _texturesBound = true;
            _warnedNoTextures = false;
            _renderer.enabled = true;
            _lightForce = true;
            return true;
        }

        void AlignDensityKeyword()
        {
            // R8 -> плотность в R; RGBA32 -> в альфе. Должно совпадать с форматом текстур.
            bool wantAlpha = textureSet.Settings.format == NHCloudFormat.RGBA32;
            if (_mat.IsKeywordEnabled(KeywordDensityAlpha) == wantAlpha) return;

            if (wantAlpha) _mat.EnableKeyword(KeywordDensityAlpha);
            else _mat.DisableKeyword(KeywordDensityAlpha);
            if (_mat.HasProperty(DensityFromAlphaId)) _mat.SetFloat(DensityFromAlphaId, wantAlpha ? 1f : 0f);

            if (!_warnedAlpha)
            {
                _warnedAlpha = true;
                Debug.LogWarning("[NHCloudController] Формат текстур (" + textureSet.Settings.format +
                                 ") не совпадал с переключателем 'Density In Alpha' материала. Исправлено в рантайме; " +
                                 "в билде включите/выключите его в самом материале, иначе вариант шейдера может быть вырезан.", this);
            }
        }

        void ValidateTextureSet()
        {
            if (_warnedTextureSet) return;
            _warnedTextureSet = true;

            if (textureSet.Settings.mode != NHCloudMode.Tileable)
                Debug.LogWarning("[NHCloudController] NHCloudTextureSet использует режим Sprite (Clamp). " +
                                 "Для купола нужен Tileable (Repeat), иначе облака будут растянуты по краям.", this);

            if (textureSet.Count < LayerCount)
                Debug.LogWarning("[NHCloudController] В наборе " + textureSet.Count +
                                 " текстур(ы) — слои будут повторять текстуры. Рекомендуется Variations ≥ 4.", this);
        }

        // ---------------- Движение слоёв ----------------
        void AdvanceLayers(float dt)
        {
            if (windSpeedMultiplier <= 0f) return;

            for (int i = 0; i < LayerCount; i++)
            {
                NHCloudLayerSettings l = layers[i];
                if (l.speed <= 0f) continue;

                float angle = (windDirectionDegrees + l.directionOffset) * Mathf.Deg2Rad;

                // Умножаем на scale: видимая скорость на куполе не зависит от тайлинга слоя.
                float step = l.speed * windSpeedMultiplier * dt * l.scale * domeTiling;

                // Паттерн сдвигается по ветру => смещение сэмпла идёт в обратную сторону.
                // Repeat(…,1): текстуры тайлятся с периодом 1, а значения не растут бесконечно.
                _offsets[i].x = Mathf.Repeat(_offsets[i].x - Mathf.Cos(angle) * step, 1f);
                _offsets[i].y = Mathf.Repeat(_offsets[i].y - Mathf.Sin(angle) * step, 1f);
            }

            PushOffsets();
        }

        void PushOffsets()
        {
            if (_mat == null) return;
            for (int i = 0; i < LayerCount; i++)
                _mat.SetTextureOffset(TexIds[i], _offsets[i]);
        }

        // ---------------- Синхронизация с DayNightCycle ----------------
        void EvaluateTarget(out Color color, out float opacity)
        {
            float d;
            bool morning;

            if (dayNight != null)
            {
                d = Mathf.Clamp01(dayNight.DaylightFactor);

                // Полная ночь: используем чистые ночные значения без вычислений.
                if (dayNight.IsNight && d <= 0.001f)
                {
                    color = nightColor;
                    opacity = nightOpacity * cloudOpacity;
                    return;
                }

                switch (dayNight.Phase)
                {
                    case DayPhase.Dawn:
                    case DayPhase.Morning: morning = true; break;
                    case DayPhase.Evening:
                    case DayPhase.Sunset: morning = false; break;
                    default: morning = dayNight.TimeOfDay < 12f; break;
                }
            }
            else
            {
                d = fallbackDaylight;
                morning = true;
            }

            Color baseColor = Color.Lerp(nightColor, dayColor, d);
            float baseOpacity = Mathf.Lerp(nightOpacity, dayOpacity, d);

            // Колокол сумерек: 0 ночью и днём, максимум при d = 0.5 (солнце у горизонта).
            float twilight = 4f * d * (1f - d) * twilightWarmth;
            twilight = twilight * twilight * (3f - 2f * twilight);

            Color warm = morning ? dawnColor : sunsetColor;
            float warmOpacity = morning ? dawnOpacity : sunsetOpacity;

            color = Color.Lerp(baseColor, warm, twilight);
            opacity = Mathf.Lerp(baseOpacity, warmOpacity, twilight) * cloudOpacity;
        }

        void UpdateLighting(float realDeltaTime)
        {
            EvaluateTarget(out Color targetColor, out float targetOpacity);

            if (!_lightInit || colorSmoothing <= 0.0001f)
            {
                _curColor = targetColor;
                _curOpacity = targetOpacity;
                _lightInit = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-realDeltaTime / colorSmoothing);
                _curColor = Color.Lerp(_curColor, targetColor, k);
                _curOpacity = Mathf.Lerp(_curOpacity, targetOpacity, k);
            }

            float delta = Mathf.Abs(_curColor.r - _pushedColor.r) +
                          Mathf.Abs(_curColor.g - _pushedColor.g) +
                          Mathf.Abs(_curColor.b - _pushedColor.b) +
                          Mathf.Abs(_curOpacity - _pushedOpacity);

            if (!_lightForce && delta < 0.002f) return;

            _lightForce = false;
            _pushedColor = _curColor;
            _pushedOpacity = _curOpacity;

            // SetColor: корректная конвертация в линейное пространство для свойства типа Color.
            _mat.SetColor(ColorId, new Color(_curColor.r, _curColor.g, _curColor.b, 1f));
            _mat.SetFloat(OpacityId, _curOpacity);
        }

        void OnDayPhaseChanged(DayPhase phase)
        {
            // Цвет и так считается каждый кадр и плавно догоняется; событие лишь гарантирует
            // немедленную отправку значений в материал.
            _lightForce = true;
        }

        void OnTexturesGenerated(NHCloudTextureSet set)
        {
            // Старые текстуры уничтожены — перепривязка в ближайшем Update.
            _texturesBound = false;
            _warnedTextureSet = false;
        }

        void SubscribeDayNight()
        {
            UnsubscribeDayNight();
            if (dayNight == null) return;
            dayNight.PhaseChanged += OnDayPhaseChanged;
            _subscribedDayNight = dayNight;
        }

        void UnsubscribeDayNight()
        {
            if (_subscribedDayNight == null) return;
            _subscribedDayNight.PhaseChanged -= OnDayPhaseChanged;
            _subscribedDayNight = null;
        }

        void SubscribeTextureSet()
        {
            UnsubscribeTextureSet();
            if (textureSet == null) return;
            textureSet.Generated += OnTexturesGenerated;
            _subscribedTextureSet = textureSet;
        }

        void UnsubscribeTextureSet()
        {
            if (_subscribedTextureSet == null) return;
            _subscribedTextureSet.Generated -= OnTexturesGenerated;
            _subscribedTextureSet = null;
        }

        // ---------------- Геометрия купола ----------------
        // Единичная полусфера. UV — перспективная проекция направления на плоскость облаков:
        // uv = dir.xz / (dir.y + bias). Нет полюсов и шва, облака уходят к горизонту с перспективой.
        // Vertex color: RGB = 1, A = затухание у горизонта (шейдер умножает на IN.color).
        void RebuildMesh()
        {
            _meshDirty = false;

            NHCloudQualityPreset p = GetPreset();
            int seg = Mathf.Clamp(p.domeSegments, 8, 128);
            int rings = Mathf.Clamp(p.domeRings, 3, 64);

            int ringVerts = seg * rings;
            int vertCount = ringVerts + 1; // +1 — вершина зенита
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var cols = new Color32[vertCount];

            float startElev = -horizonDropDegrees;
            float minDen = Mathf.Max(0.05f, projectionBias * 0.5f);

            for (int r = 0; r < rings; r++)
            {
                // Кольца гуще у горизонта, где UV меняются быстрее всего.
                float t = (float)r / rings;
                float elevDeg = startElev + (90f - startElev) * Mathf.Pow(t, 1.5f);
                float elev = elevDeg * Mathf.Deg2Rad;
                float cy = Mathf.Sin(elev);
                float cr = Mathf.Cos(elev);

                float fade = Mathf.Clamp01(elevDeg / horizonFadeDegrees);
                fade = fade * fade * (3f - 2f * fade);
                byte alpha = (byte)Mathf.RoundToInt(fade * 255f);

                float den = Mathf.Max(cy + projectionBias, minDen);

                for (int s = 0; s < seg; s++)
                {
                    float az = (Mathf.PI * 2f) * s / seg;
                    float x = cr * Mathf.Cos(az);
                    float z = cr * Mathf.Sin(az);
                    int idx = r * seg + s;

                    verts[idx] = new Vector3(x, cy, z);
                    uvs[idx] = new Vector2(x / den, z / den);
                    cols[idx] = new Color32(255, 255, 255, alpha);
                }
            }

            verts[ringVerts] = new Vector3(0f, 1f, 0f);
            uvs[ringVerts] = Vector2.zero;
            cols[ringVerts] = new Color32(255, 255, 255, 255);

            int triCount = (rings - 1) * seg * 2 + seg;
            var tris = new int[triCount * 3];
            int ti = 0;

            // Порядок вершин — лицевая сторона внутрь купола (камера внутри).
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < seg; s++)
                {
                    int sn = (s + 1) % seg;
                    int a = r * seg + s;
                    int b = r * seg + sn;
                    int c = (r + 1) * seg + s;
                    int d = (r + 1) * seg + sn;

                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = d; tris[ti++] = c;
                }
            }

            int top = ringVerts;
            int lastRing = (rings - 1) * seg;
            for (int s = 0; s < seg; s++)
            {
                tris[ti++] = lastRing + s;
                tris[ti++] = lastRing + (s + 1) % seg;
                tris[ti++] = top;
            }

            // Новый меш вместо перезаписи: редкое событие (старт / смена качества), нагрузки нет.
            Mesh old = _mesh;
            _mesh = new Mesh { name = "NH_CloudDome_" + quality };
            _mesh.vertices = verts;
            _mesh.uv = uvs;
            _mesh.colors32 = cols;
            _mesh.triangles = tris;
            // Купол всегда вокруг камеры; большие bounds исключают его отсечение.
            _mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1.2f, 2.2f));

            _meshFilter.sharedMesh = _mesh;
            if (old != null) SafeDestroy(old);
        }

        // ---------------- Утилиты ----------------
        static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
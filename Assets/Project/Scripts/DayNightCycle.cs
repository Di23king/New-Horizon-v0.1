// NEW HORIZON — Beyond the Last Wave
// Система смены дня и ночи. Unity 6 / URP 17.
// Управляет: одним существующим Directional Light (солнце днём, луна ночью),
// процедурным скайбоксом, ambient-освещением, туманом.
// Не создаёт новых источников света и не трогает океан, игрока, инвентарь и выживание.

using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

namespace NewHorizon.DayNight
{
    public enum DayPhase { Dawn, Morning, Day, Evening, Sunset, Night }

    public enum AmbientSource
    {
        [InspectorName("Trilight (быстро, рекомендуется)")] Trilight,
        [InspectorName("Skybox (SH от неба, дороже)")] Skybox
    }

    [Serializable] public class DayPhaseEvent : UnityEvent<DayPhase> { }

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("NEW HORIZON/Day Night Cycle")]
    public sealed class DayNightCycle : MonoBehaviour
    {
        const float TwoPi = Mathf.PI * 2f;

        // ---------------- Ссылки ----------------
        [Header("Ссылки")]
        [Tooltip("Единственный Directional Light сцены. Если пусто — берётся RenderSettings.sun или первый Directional Light.")]
        [SerializeField] Light sunLight;
        [Tooltip("Материал на шейдере NewHorizon/DayNightSky. Во время игры используется его копия, ассет не меняется.")]
        [SerializeField] Material skyMaterial;

        // ---------------- Время ----------------
        [Header("Время")]
        [Tooltip("Сколько реальных минут длится полные игровые сутки.")]
        [SerializeField, Min(0.05f)] float dayLengthMinutes = 20f;
        [Tooltip("Стартовое время суток в часах (0–24). 8 = 08:00.")]
        [SerializeField, Range(0f, 24f)] float startTimeOfDay = 8f;
        [SerializeField] bool paused;
        [Tooltip("Множитель скорости времени (для тестов). 1 = обычная, 100 = в 100 раз быстрее.")]
        [SerializeField, Min(0f)] float timeScale = 1f;
        [Tooltip("Множитель скорости ночью (<1 — ночь длиннее, >1 — короче).")]
        [SerializeField, Min(0.05f)] float nightSpeedMultiplier = 1f;
        [Tooltip("Ширина плавного перехода скорости на границах рассвета и заката (в игровых часах).")]
        [SerializeField, Range(0f, 4f)] float nightSpeedBlendHours = 1f;
        [Tooltip("Час, когда солнце пересекает горизонт утром.")]
        [SerializeField, Range(0f, 24f)] float sunriseHour = 6f;
        [Tooltip("Час, когда солнце пересекает горизонт вечером.")]
        [SerializeField, Range(0f, 24f)] float sunsetHour = 18f;

        // ---------------- Фазы ----------------
        [Header("Фазы суток (начало, часы) — для событий и геймплея")]
        [SerializeField, Range(0f, 24f)] float dawnStartHour = 5f;
        [SerializeField, Range(0f, 24f)] float morningStartHour = 7f;
        [SerializeField, Range(0f, 24f)] float dayStartHour = 10f;
        [SerializeField, Range(0f, 24f)] float eveningStartHour = 15.5f;
        [SerializeField, Range(0f, 24f)] float sunsetStartHour = 17.5f;
        [SerializeField, Range(0f, 24f)] float nightStartHour = 19.5f;

        // ---------------- Орбиты ----------------
        [Header("Орбита солнца и луны")]
        [Tooltip("Поворот орбиты вокруг вертикали. 0 = восход на +X, закат на −X.")]
        [SerializeField, Range(-180f, 180f)] float sunYaw = 0f;
        [Tooltip("Наклон орбиты. В полдень солнце смещается на юг (−Z). 0 = ровно над головой.")]
        [SerializeField, Range(0f, 60f)] float sunTilt = 20f;
        [Tooltip("Дополнительный наклон орбиты луны относительно солнца.")]
        [SerializeField, Range(-20f, 20f)] float moonExtraTilt = 8f;
        [Tooltip("Через сколько игровых суток луна проходит полный цикл фаз.")]
        [SerializeField, Min(0.5f)] float lunarCycleDays = 8f;
        [Tooltip("Фаза луны на старте: 0 = новолуние, 0.5 = полнолуние.")]
        [SerializeField, Range(0f, 1f)] float startMoonPhase = 0.5f;

        // ---------------- Свет ----------------
        [Header("Освещение")]
        [SerializeField, Min(0f)] float sunMaxIntensity = 1.25f;
        [Tooltip("Яркость солнца (0–1) в зависимости от высоты над горизонтом (0 = горизонт, 1 = зенит).")]
        [SerializeField] AnimationCurve sunIntensityByElevation = DayNightDefaults.SunIntensity();
        [Tooltip("Цвет солнечного света по времени суток (0 = полночь, 0.25 = восход, 0.5 = полдень, 0.75 = закат).")]
        [SerializeField] Gradient sunColor = DayNightDefaults.SunColor();
        [SerializeField, ColorUsage(false)] Color moonLightColor = new Color(0.55f, 0.66f, 1f, 1f);
        [SerializeField, Min(0f)] float moonMaxIntensity = 0.22f;
        [SerializeField, Range(0f, 1f)] float shadowStrength = 1f;
        [Tooltip("Отключать Directional Light, когда он полностью тёмный (экономит тени). По умолчанию выключено: свет остаётся включённым с нулевой яркостью, чтобы не влиять на системы, читающие главный свет (например, океан).")]
        [SerializeField] bool disableLightWhenDark = false;

        // ---------------- Небо ----------------
        [Header("Небо")]
        [SerializeField] Gradient skyZenith = DayNightDefaults.Zenith();
        [SerializeField] Gradient skyHorizon = DayNightDefaults.Horizon();
        [Range(0f, 1f)] [SerializeField] float groundBrightness = 0.45f;
        [Range(0.1f, 2f)] [SerializeField] float horizonFalloff = 0.5f;
        [Range(0.1f, 10f)] [SerializeField] float sunDiscSize = 1.6f;
        [Range(0f, 60f)] [SerializeField] float sunDiscIntensity = 14f;
        [Range(0f, 3f)] [SerializeField] float sunHalo = 0.6f;
        [Range(0f, 4f)] [SerializeField] float twilightGlow = 1.3f;
        [Range(0.5f, 16f)] [SerializeField] float twilightGlowSpread = 3f;
        [Range(1f, 30f)] [SerializeField] float twilightGlowFalloff = 7f;
        [Range(0.2f, 15f)] [SerializeField] float moonDiscSize = 4f;
        [Range(0f, 20f)] [SerializeField] float moonDiscIntensity = 3f;
        [SerializeField, ColorUsage(false)] Color moonDiscColor = new Color(0.85f, 0.9f, 1f, 1f);
        [Range(0f, 6f)] [SerializeField] float starsIntensity = 1.4f;
        [Range(10f, 120f)] [SerializeField] float starsScale = 40f;
        [Range(0f, 0.5f)] [SerializeField] float starsAmount = 0.12f;
        [Range(0f, 3f)] [SerializeField] float milkyWay = 0.5f;
        [Range(0f, 4f)] [SerializeField] float skyExposure = 1f;

        // ---------------- Атмосфера ----------------
        [Header("Ambient")]
        [SerializeField] AmbientSource ambientSource = AmbientSource.Trilight;
        [SerializeField, Min(0f)] float ambientIntensity = 1f;
        [SerializeField] Gradient ambientSky = DayNightDefaults.AmbientSky();
        [SerializeField] Gradient ambientEquator = DayNightDefaults.AmbientEquator();
        [SerializeField] Gradient ambientGround = DayNightDefaults.AmbientGround();

        [Header("Туман")]
        [SerializeField] bool controlFog = true;
        [SerializeField] FogMode fogMode = FogMode.ExponentialSquared;
        [Tooltip("Базовая плотность (Exp / Exp2). Выставьте равной вашей текущей плотности тумана.")]
        [SerializeField, Min(0f)] float baseFogDensity = 0.0015f;
        [Tooltip("Множитель плотности по времени суток (утренняя дымка, вечерняя мгла).")]
        [SerializeField] AnimationCurve fogDensityByTime = DayNightDefaults.FogByTime();
        [Tooltip("Яркость тумана относительно цвета горизонта.")]
        [SerializeField, Range(0f, 1.5f)] float fogBrightness = 0.9f;
        [SerializeField, Min(0f)] float fogStartDistance = 0f;
        [SerializeField, Min(1f)] float fogEndDistance = 500f;

        [Header("Обновление окружения")]
        [Tooltip("Обновлять отражения и ambient от скайбокса (DynamicGI.UpdateEnvironment). Нужно, если океан/SSR берут цвет неба из отражений.")]
        [SerializeField] bool updateEnvironmentReflections = true;
        [Tooltip("Интервал обновления в реальных секундах. 0 = только при старте.")]
        [SerializeField, Min(0f)] float environmentUpdateInterval = 5f;

        [Header("События")]
        [SerializeField] DayPhaseEvent onPhaseChanged = new DayPhaseEvent();

        // ---------------- Shader IDs ----------------
        static readonly int ID_Zenith = Shader.PropertyToID("_ZenithColor");
        static readonly int ID_Horizon = Shader.PropertyToID("_HorizonColor");
        static readonly int ID_Ground = Shader.PropertyToID("_GroundColor");
        static readonly int ID_HorizonFalloff = Shader.PropertyToID("_HorizonFalloff");
        static readonly int ID_GlowColor = Shader.PropertyToID("_GlowColor");
        static readonly int ID_GlowStrength = Shader.PropertyToID("_GlowStrength");
        static readonly int ID_GlowPower = Shader.PropertyToID("_GlowPower");
        static readonly int ID_GlowFalloff = Shader.PropertyToID("_GlowFalloff");
        static readonly int ID_SunColor = Shader.PropertyToID("_SunColor");
        static readonly int ID_SunDir = Shader.PropertyToID("_SunDir");
        static readonly int ID_SunSize = Shader.PropertyToID("_SunSize");
        static readonly int ID_SunIntensity = Shader.PropertyToID("_SunIntensity");
        static readonly int ID_SunHalo = Shader.PropertyToID("_SunHalo");
        static readonly int ID_MoonColor = Shader.PropertyToID("_MoonColor");
        static readonly int ID_MoonDir = Shader.PropertyToID("_MoonDir");
        static readonly int ID_MoonSize = Shader.PropertyToID("_MoonSize");
        static readonly int ID_MoonIntensity = Shader.PropertyToID("_MoonIntensity");
        static readonly int ID_MoonPhase = Shader.PropertyToID("_MoonPhase");
        static readonly int ID_MoonVisibility = Shader.PropertyToID("_MoonVisibility");
        static readonly int ID_StarsIntensity = Shader.PropertyToID("_StarsIntensity");
        static readonly int ID_StarsScale = Shader.PropertyToID("_StarsScale");
        static readonly int ID_StarsAmount = Shader.PropertyToID("_StarsAmount");
        static readonly int ID_MilkyWay = Shader.PropertyToID("_MilkyWay");
        static readonly int ID_NightFactor = Shader.PropertyToID("_NightFactor");
        static readonly int ID_Exposure = Shader.PropertyToID("_Exposure");
        static readonly int ID_StarsMatrix = Shader.PropertyToID("_StarsMatrix");

        // ---------------- Состояние ----------------
        float _hour;
        int _day;
        DayPhase _phase;
        Vector3 _sunDir = Vector3.up;
        Vector3 _moonDir = Vector3.down;
        float _moonPhase;
        Material _skyInstance;
        float _envTimer;
        bool _forceEnvUpdate = true;
        bool _initialized;
        bool _timeSet;
        bool _startEventPending;
        bool _quitting;
        bool _envUpdated;
        Snapshot _snap;
        Written _w;

        // Кэш интеграла 1/множитель по суткам (для точного пропуска целых суток при ускорении).
        float _dayIntegral;
        float _cacheMult = -1f, _cacheBlend = -1f, _cacheSunrise = -1f, _cacheSunset = -1f;

        // Исходные настройки сцены, которые изменяет система (для восстановления).
        struct Snapshot
        {
            public bool renderValid;
            public Material skybox;
            public Light sun;
            public AmbientMode ambientMode;
            public Color ambientSky, ambientEquator, ambientGround;
            public float ambientIntensity;
            public bool fog;
            public FogMode fogMode;
            public Color fogColor;
            public float fogDensity, fogStart, fogEnd;

            public bool lightValid;
            public Light light;
            public Quaternion lightRotation;
            public Color lightColor;
            public float lightIntensity;
            public float lightShadowStrength;
            public bool lightEnabled;
        }

        // Что именно мы записали в RenderSettings. Восстанавливаем только то, что всё ещё «наше»:
        // если значение уже заменила другая сцена или другой код, оно не трогается.
        struct Written
        {
            public bool ambient;
            public AmbientMode ambientMode;
            public bool everTrilight, everSkyboxIntensity;
            public Color sky, equator, ground;
            public float intensity;

            public bool fog;
            public FogMode fogMode;
            public Color fogColor;
            public float fogDensity, fogStart, fogEnd;
        }

        // ---------------- Публичный API ----------------
        public event Action<DayPhase> PhaseChanged;
        public event Action<int> DayChanged;

        /// <summary>Текущее время в часах [0..24).</summary>
        public float TimeOfDay => _hour;
        public float Normalized => _hour / 24f;
        public int DayCount => _day;
        public DayPhase Phase => _phase;
        /// <summary>Ночь по текущему игровому времени (вне интервала восход–закат).</summary>
        public bool IsNight => _hour < sunriseHour || _hour > sunsetHour;
        /// <summary>0 ночью, 1 днём, плавно в сумерках.</summary>
        public float DaylightFactor => Smooth(-0.05f, 0.25f, _sunDir.y);
        public Vector3 SunDirection => _sunDir;
        public Vector3 MoonDirection => _moonDir;
        public float SunElevationDegrees => Mathf.Asin(Mathf.Clamp(_sunDir.y, -1f, 1f)) * Mathf.Rad2Deg;
        /// <summary>0 = новолуние, 0.5 = полнолуние.</summary>
        public float MoonPhase => _moonPhase;
        public bool Paused { get => paused; set => paused = value; }
        public float TimeScale { get => timeScale; set => timeScale = Mathf.Max(0f, value); }
        public float DayLengthMinutes { get => dayLengthMinutes; set => dayLengthMinutes = Mathf.Max(0.05f, value); }

        public void Pause() => paused = true;
        public void Resume() => paused = false;
        public void TogglePause() => paused = !paused;

        public void SetTime(float hour) => SetTime(hour, _day);

        /// <summary>Установить время и номер дня (для загрузки сохранения, сна, консоли).</summary>
        public void SetTime(float hour, int day)
        {
            _hour = Mathf.Repeat(hour, 24f);
            _day = Mathf.Max(0, day);
            _timeSet = true;
            if (!_initialized) return;
            UpdatePhase();
            // Пока компонент выключен, окружение сцены не трогаем.
            if (isActiveAndEnabled) ApplyAll();
        }

        public void SetPhase(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Dawn: SetTime(dawnStartHour); break;
                case DayPhase.Morning: SetTime(morningStartHour); break;
                case DayPhase.Day: SetTime(dayStartHour); break;
                case DayPhase.Evening: SetTime(eveningStartHour); break;
                case DayPhase.Sunset: SetTime(sunsetStartHour); break;
                default: SetTime(nightStartHour); break;
            }
        }

        public void ForceRefresh()
        {
            if (_initialized && isActiveAndEnabled) ApplyAll();
        }

        // ---------------- Жизненный цикл ----------------
        void Reset()
        {
            if (sunLight == null) sunLight = RenderSettings.sun;
        }

        void OnValidate()
        {
            dayLengthMinutes = Mathf.Max(0.05f, dayLengthMinutes);
            sunsetHour = Mathf.Max(sunsetHour, sunriseHour + 1f);
            if (sunsetHour > 24f) { sunsetHour = 24f; sunriseHour = Mathf.Min(sunriseHour, 23f); }
            morningStartHour = Mathf.Max(morningStartHour, dawnStartHour + 0.1f);
            dayStartHour = Mathf.Max(dayStartHour, morningStartHour + 0.1f);
            eveningStartHour = Mathf.Max(eveningStartHour, dayStartHour + 0.1f);
            sunsetStartHour = Mathf.Max(sunsetStartHour, eveningStartHour + 0.1f);
            nightStartHour = Mathf.Max(nightStartHour, sunsetStartHour + 0.1f);
            fogEndDistance = Mathf.Max(fogEndDistance, fogStartDistance + 1f);
        }

        void Awake()
        {
            if (!_timeSet)
            {
                _hour = Mathf.Repeat(startTimeOfDay, 24f);
                _day = 0;
                _timeSet = true;
            }
            _phase = EvaluatePhase(_hour);
            _startEventPending = true;
            _initialized = true;
        }

        void OnEnable()
        {
            if (!_initialized) Awake();
            _quitting = false; // на случай отключённой перезагрузки домена/сцены при входе в Play Mode

            // Порядок важен: сначала запоминаем исходные настройки, потом меняем.
            CaptureRenderSettings();
            ResolveSun();
            CaptureLight();
            CreateSkyInstance();

            _forceEnvUpdate = true;
            _envTimer = 0f;
            ApplyAll();
        }

        void Start()
        {
            // Подписчики успевают подписаться в Awake/OnEnable — сообщаем стартовую фазу (один раз).
            if (!_startEventPending) return;
            _startEventPending = false;
            PhaseChanged?.Invoke(_phase);
            onPhaseChanged?.Invoke(_phase);
        }

        // Выход из Play Mode / закрытие игры: восстанавливаем окружение, пока объекты ещё живы.
        // (Важно для Enter Play Mode Options без перезагрузки сцены — там RenderSettings сами не откатываются.)
        void OnApplicationQuit()
        {
            _quitting = true;
            RestoreEnvironment(false);
        }

        // Вызывается при: отключении компонента, деактивации объекта, Destroy компонента/объекта,
        // выгрузке сцены. Решение «восстанавливать ли» не зависит от scene.isLoaded — только от того,
        // принадлежат ли значения в RenderSettings всё ещё нам (см. RestoreEnvironment).
        void OnDisable()
        {
            if (!_quitting) RestoreEnvironment(true);

            // Уничтожаем только свою runtime-копию материала, исходные материалы не трогаем.
            if (_skyInstance != null)
            {
                Destroy(_skyInstance);
                _skyInstance = null;
            }
            _snap = default;
            _w = default;
        }

        void OnDestroy()
        {
            // Страховка: копия материала не должна пережить компонент.
            if (_skyInstance != null)
            {
                Destroy(_skyInstance);
                _skyInstance = null;
            }
        }

        void Update()
        {
            if (!paused) Advance(Time.deltaTime);
            ApplyAll();
        }

        // ---------------- Время ----------------
        void Advance(float dt)
        {
            float baseRate = 24f / (Mathf.Max(0.05f, dayLengthMinutes) * 60f) * timeScale; // игровых часов в секунду
            if (baseRate <= 0f || dt <= 0f) return;

            // Без ночного множителя скорость постоянна — считаем напрямую, любой dt и любое ускорение.
            if (Mathf.Approximately(nightSpeedMultiplier, 1f))
            {
                AddHours(baseRate * dt);
                UpdatePhase();
                return;
            }

            float remaining = dt;

            // 1) Целые сутки пропускаем аналитически: за полный круг время возвращается в ту же точку,
            //    а длительность суток в секундах = ∫ dh / (baseRate · множитель(h)) (кэшируется).
            float daySeconds = DayIntegral() / baseRate;
            if (daySeconds > 1e-6f && remaining >= daySeconds)
            {
                int days = Mathf.FloorToInt(remaining / daySeconds);
                remaining -= days * daySeconds;
                AddDays(days);
            }

            // 2) Остаток < одних суток, т.е. < 24 игровых часов → не более ~241 шагов по ≤0.1 ч.
            //    Предохранитель ниже практически недостижим и не искажает результат: остаток дорабатывается.
            int guard = 0;
            while (remaining > 1e-6f && guard++ < 2000)
            {
                float rate = baseRate * SpeedMultiplier(_hour);
                float step = Mathf.Min(remaining, 0.1f / Mathf.Max(rate, 1e-6f));
                AddHours(rate * step);
                remaining -= step;
            }
            if (remaining > 1e-6f) AddHours(baseRate * SpeedMultiplier(_hour) * remaining);

            UpdatePhase();
        }

        void AddHours(float hours)
        {
            float total = _hour + hours;
            int days = Mathf.FloorToInt(total / 24f);
            _hour = total - days * 24f;
            if (_hour >= 24f) { _hour -= 24f; days++; }
            if (_hour < 0f) _hour = 0f;
            AddDays(days);
        }

        void AddDays(int days)
        {
            for (int i = 0; i < days; i++)
            {
                _day++;
                DayChanged?.Invoke(_day);
            }
        }

        // ∫₀²⁴ dh / множитель(h) при baseRate = 1 (середины, 2880 отрезков). Пересчитывается только
        // при изменении параметров ночной скорости / восхода / заката.
        float DayIntegral()
        {
            if (Mathf.Approximately(_cacheMult, nightSpeedMultiplier) && Mathf.Approximately(_cacheBlend, nightSpeedBlendHours) &&
                Mathf.Approximately(_cacheSunrise, sunriseHour) && Mathf.Approximately(_cacheSunset, sunsetHour))
                return _dayIntegral;

            const int N = 2880;
            const float dh = 24f / N;
            double sum = 0.0;
            for (int i = 0; i < N; i++)
                sum += dh / SpeedMultiplier((i + 0.5f) * dh);

            _dayIntegral = (float)sum;
            _cacheMult = nightSpeedMultiplier; _cacheBlend = nightSpeedBlendHours;
            _cacheSunrise = sunriseHour; _cacheSunset = sunsetHour;
            return _dayIntegral;
        }

        // Множитель скорости зависит только от игрового времени и плавно меняется на границах
        // восхода/заката, поэтому скорость не «прыгает».
        float SpeedMultiplier(float hour)
        {
            if (Mathf.Approximately(nightSpeedMultiplier, 1f)) return 1f;
            return Mathf.Lerp(1f, nightSpeedMultiplier, NightWeight(hour));
        }

        // 0 = день, 1 = ночь, плавный переход шириной nightSpeedBlendHours вокруг восхода и заката.
        float NightWeight(float hour)
        {
            float blend = Mathf.Max(0.01f, nightSpeedBlendHours);
            float d; // >0 — часов до ближайшей границы внутри дня, <0 — внутри ночи
            if (hour >= sunriseHour && hour <= sunsetHour)
            {
                d = Mathf.Min(hour - sunriseHour, sunsetHour - hour);
            }
            else
            {
                float sinceSunset = hour >= sunsetHour ? hour - sunsetHour : hour + 24f - sunsetHour;
                float untilSunrise = hour < sunriseHour ? sunriseHour - hour : sunriseHour + 24f - hour;
                d = -Mathf.Min(sinceSunset, untilSunrise);
            }
            return 1f - Smooth(-blend * 0.5f, blend * 0.5f, d);
        }

        void UpdatePhase()
        {
            DayPhase p = EvaluatePhase(_hour);
            if (p == _phase) return;
            _phase = p;
            PhaseChanged?.Invoke(p);
            onPhaseChanged?.Invoke(p);
        }

        DayPhase EvaluatePhase(float h)
        {
            if (h >= nightStartHour || h < dawnStartHour) return DayPhase.Night;
            if (h >= sunsetStartHour) return DayPhase.Sunset;
            if (h >= eveningStartHour) return DayPhase.Evening;
            if (h >= dayStartHour) return DayPhase.Day;
            if (h >= morningStartHour) return DayPhase.Morning;
            return DayPhase.Dawn;
        }

        // Угол солнца: 0 = восход, π = закат, 2π = следующий восход. Учитывает длину дня.
        float SolarAngle(float hour)
        {
            float dayLen = Mathf.Max(0.5f, sunsetHour - sunriseHour);
            if (hour >= sunriseHour && hour <= sunsetHour)
                return Mathf.PI * (hour - sunriseHour) / dayLen;

            float nightLen = Mathf.Max(0.5f, 24f - dayLen);
            float sinceSunset = hour >= sunsetHour ? hour - sunsetHour : hour + 24f - sunsetHour;
            return Mathf.PI + Mathf.PI * sinceSunset / nightLen;
        }

        Vector3 Orbit(float angle, float tilt)
        {
            Vector3 d = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            d = Quaternion.AngleAxis(-tilt, Vector3.right) * d;
            d = Quaternion.AngleAxis(sunYaw, Vector3.up) * d;
            return d.normalized;
        }

        // ---------------- Применение ----------------
        void ApplyAll()
        {
            if (_quitting) return;
            float a = SolarAngle(_hour);
            // Нормализованное «солнечное» время: 0 = полночь, 0.25 = восход, 0.5 = полдень, 0.75 = закат.
            float ts = Mathf.Repeat(0.25f + a / TwoPi, 1f);

            _sunDir = Orbit(a, sunTilt);
            _moonDir = Orbit(a + Mathf.PI, sunTilt + moonExtraTilt);
            float sunY = _sunDir.y;
            float moonY = _moonDir.y;

            float totalDays = _day + _hour / 24f;
            _moonPhase = Mathf.Repeat(startMoonPhase + totalDays / Mathf.Max(0.5f, lunarCycleDays), 1f);
            float moonFull = 1f - Mathf.Abs(_moonPhase * 2f - 1f);

            float dayFactor = Smooth(-0.05f, 0.25f, sunY);
            float nightFactor = 1f - Smooth(-0.2f, 0.02f, sunY);
            float twilight = 1f - Mathf.Clamp01(Mathf.Abs(sunY + 0.03f) / 0.4f);
            twilight = twilight * twilight * (3f - 2f * twilight);

            Color sunCol = sunColor.Evaluate(ts);
            Color zenith = skyZenith.Evaluate(ts);
            Color horizon = skyHorizon.Evaluate(ts);

            ApplyLight(sunY, moonY, moonFull, sunCol);
            ApplySky(a, sunCol, zenith, horizon, twilight, dayFactor, nightFactor, moonFull);
            ApplyAmbientAndFog(ts, horizon, nightFactor, moonFull);
            UpdateEnvironment();
        }

        void ApplyLight(float sunY, float moonY, float moonFull, Color sunCol)
        {
            if (sunLight == null) return;

            bool useSun = sunY > 0f;
            Vector3 dir = useSun ? _sunDir : _moonDir;
            float intensity;
            Color color;

            if (useSun)
            {
                intensity = sunMaxIntensity * Mathf.Clamp01(sunIntensityByElevation.Evaluate(sunY));
                color = sunCol;
            }
            else
            {
                intensity = moonMaxIntensity * Smooth(0f, 0.3f, moonY) * Mathf.Lerp(0.3f, 1f, moonFull);
                color = moonLightColor;
            }

            Vector3 up = Mathf.Abs(dir.y) > 0.999f ? Vector3.forward : Vector3.up;
            sunLight.transform.rotation = Quaternion.LookRotation(-dir, up);
            sunLight.color = color;
            sunLight.intensity = intensity;
            // у горизонта тени вырождаются — плавно гасим
            sunLight.shadowStrength = shadowStrength * Mathf.Clamp01(Mathf.Max(dir.y, 0f) / 0.12f);

            if (disableLightWhenDark)
            {
                bool shouldBeOn = intensity > 0.002f;
                if (sunLight.enabled != shouldBeOn) sunLight.enabled = shouldBeOn;
            }
        }

        void ApplySky(float solarAngle, Color sunCol, Color zenith, Color horizon,
                      float twilight, float dayFactor, float nightFactor, float moonFull)
        {
            if (_skyInstance == null) return;
            Material m = _skyInstance;

            Color ground = horizon * groundBrightness;
            ground.a = 1f;

            m.SetColor(ID_Zenith, zenith);
            m.SetColor(ID_Horizon, horizon);
            m.SetColor(ID_Ground, ground);
            m.SetFloat(ID_HorizonFalloff, horizonFalloff);

            m.SetColor(ID_GlowColor, sunCol);
            m.SetFloat(ID_GlowStrength, twilightGlow * twilight + 0.04f * dayFactor);
            m.SetFloat(ID_GlowPower, twilightGlowSpread);
            m.SetFloat(ID_GlowFalloff, twilightGlowFalloff);

            m.SetColor(ID_SunColor, sunCol);
            m.SetVector(ID_SunDir, _sunDir);
            m.SetFloat(ID_SunSize, sunDiscSize);
            m.SetFloat(ID_SunIntensity, sunDiscIntensity);
            m.SetFloat(ID_SunHalo, sunHalo);

            m.SetColor(ID_MoonColor, moonDiscColor);
            m.SetVector(ID_MoonDir, _moonDir);
            m.SetFloat(ID_MoonSize, moonDiscSize);
            m.SetFloat(ID_MoonIntensity, moonDiscIntensity);
            m.SetFloat(ID_MoonPhase, _moonPhase);
            m.SetFloat(ID_MoonVisibility, 1f - Smooth(-0.05f, 0.25f, _sunDir.y));

            m.SetFloat(ID_StarsIntensity, starsIntensity);
            m.SetFloat(ID_StarsScale, starsScale);
            m.SetFloat(ID_StarsAmount, starsAmount);
            m.SetFloat(ID_MilkyWay, milkyWay);
            m.SetFloat(ID_NightFactor, nightFactor);
            m.SetFloat(ID_Exposure, skyExposure);

            // Звёзды вращаются вокруг нормали орбитальной плоскости вместе с солнцем.
            Vector3 axis = Quaternion.AngleAxis(sunYaw, Vector3.up) *
                           (Quaternion.AngleAxis(-sunTilt, Vector3.right) * Vector3.forward);
            Quaternion rot = Quaternion.AngleAxis(solarAngle * Mathf.Rad2Deg, axis);
            m.SetMatrix(ID_StarsMatrix, Matrix4x4.Rotate(Quaternion.Inverse(rot)));
        }

        void ApplyAmbientAndFog(float ts, Color horizon, float nightFactor, float moonFull)
        {
            // Ночью ambient зависит от фазы луны.
            float nightMul = Mathf.Lerp(1f, Mathf.Lerp(0.55f, 1f, moonFull), nightFactor);

            if (ambientSource == AmbientSource.Trilight)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                float k = ambientIntensity * nightMul;
                Color cs = ambientSky.Evaluate(ts) * k;
                Color ce = ambientEquator.Evaluate(ts) * k;
                Color cg = ambientGround.Evaluate(ts) * k;
                RenderSettings.ambientSkyColor = cs;
                RenderSettings.ambientEquatorColor = ce;
                RenderSettings.ambientGroundColor = cg;
                _w.ambient = true; _w.ambientMode = AmbientMode.Trilight; _w.everTrilight = true;
                _w.sky = cs; _w.equator = ce; _w.ground = cg;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                float ai = ambientIntensity * nightMul;
                RenderSettings.ambientIntensity = ai;
                _w.ambient = true; _w.ambientMode = AmbientMode.Skybox; _w.everSkyboxIntensity = true;
                _w.intensity = ai;
            }

            if (!controlFog) return;

            RenderSettings.fog = true;
            RenderSettings.fogMode = fogMode;
            Color fc = horizon * fogBrightness;
            fc.a = 1f;
            RenderSettings.fogColor = fc;

            float mult = Mathf.Max(0.01f, fogDensityByTime.Evaluate(ts));
            _w.fog = true; _w.fogMode = fogMode; _w.fogColor = fc;
            if (fogMode == FogMode.Linear)
            {
                _w.fogStart = fogStartDistance / mult;
                _w.fogEnd = fogEndDistance / mult;
                RenderSettings.fogStartDistance = _w.fogStart;
                RenderSettings.fogEndDistance = _w.fogEnd;
            }
            else
            {
                _w.fogDensity = baseFogDensity * mult;
                RenderSettings.fogDensity = _w.fogDensity;
            }
        }

        void UpdateEnvironment()
        {
            if (!updateEnvironmentReflections && ambientSource != AmbientSource.Skybox) return;

            if (_forceEnvUpdate)
            {
                _forceEnvUpdate = false;
                _envTimer = 0f;
                _envUpdated = true;
                DynamicGI.UpdateEnvironment();
                return;
            }

            if (environmentUpdateInterval <= 0f) return;
            _envTimer += Time.unscaledDeltaTime;
            if (_envTimer >= environmentUpdateInterval)
            {
                _envTimer = 0f;
                _envUpdated = true;
                DynamicGI.UpdateEnvironment();
            }
        }

        // ---------------- Инициализация ----------------
        void CaptureRenderSettings()
        {
            _snap = new Snapshot
            {
                renderValid = true,
                skybox = RenderSettings.skybox,
                sun = RenderSettings.sun,
                ambientMode = RenderSettings.ambientMode,
                ambientSky = RenderSettings.ambientSkyColor,
                ambientEquator = RenderSettings.ambientEquatorColor,
                ambientGround = RenderSettings.ambientGroundColor,
                ambientIntensity = RenderSettings.ambientIntensity,
                fog = RenderSettings.fog,
                fogMode = RenderSettings.fogMode,
                fogColor = RenderSettings.fogColor,
                fogDensity = RenderSettings.fogDensity,
                fogStart = RenderSettings.fogStartDistance,
                fogEnd = RenderSettings.fogEndDistance
            };
            _envUpdated = false;
        }

        void CaptureLight()
        {
            if (sunLight == null) return;
            Transform t = sunLight.transform;
            _snap.lightValid = true;
            _snap.light = sunLight;
            _snap.lightRotation = t.rotation;
            _snap.lightColor = sunLight.color;
            _snap.lightIntensity = sunLight.intensity;
            _snap.lightShadowStrength = sunLight.shadowStrength;
            _snap.lightEnabled = sunLight.enabled;
        }

        static bool Near(float a, float b) => Mathf.Abs(a - b) <= 0.002f + 0.002f * Mathf.Abs(a);
        static bool Near(Color a, Color b) => Near(a.r, b.r) && Near(a.g, b.g) && Near(a.b, b.b);

        bool OwnsAmbient()
        {
            if (!_w.ambient || RenderSettings.ambientMode != _w.ambientMode) return false;
            if (_w.ambientMode == AmbientMode.Trilight)
                return Near(RenderSettings.ambientSkyColor, _w.sky)
                    && Near(RenderSettings.ambientEquatorColor, _w.equator)
                    && Near(RenderSettings.ambientGroundColor, _w.ground);
            return Near(RenderSettings.ambientIntensity, _w.intensity);
        }

        bool OwnsFog()
        {
            if (!_w.fog || !RenderSettings.fog || RenderSettings.fogMode != _w.fogMode) return false;
            if (!Near(RenderSettings.fogColor, _w.fogColor)) return false;
            return _w.fogMode == FogMode.Linear
                ? Near(RenderSettings.fogStartDistance, _w.fogStart) && Near(RenderSettings.fogEndDistance, _w.fogEnd)
                : Near(RenderSettings.fogDensity, _w.fogDensity);
        }

        // Возвращает исходные настройки. Каждая настройка восстанавливается ТОЛЬКО если сейчас в
        // RenderSettings всё ещё лежит то, что записали мы. Благодаря этому:
        //  • обычное отключение / Destroy — всё возвращается;
        //  • выгрузка старой сцены, когда активны уже настройки новой — они не затираются
        //    (там другой skybox, другой sun, другие ambient/fog), и это не зависит от порядка
        //    вызовов OnDisable/загрузки и от значения scene.isLoaded;
        //  • повторный вызов (OnApplicationQuit, затем OnDisable) безопасен — после первого
        //    восстановления значения уже не «наши».
        void RestoreEnvironment(bool updateGI)
        {
            if (!_snap.renderValid) return;
            bool changed = false;

            if (_skyInstance != null && RenderSettings.skybox == _skyInstance)
            {
                RenderSettings.skybox = _snap.skybox; // исходный материал (мог быть null, если его и не было)
                changed = true;
            }

            if (sunLight != null && RenderSettings.sun == sunLight)
                RenderSettings.sun = _snap.sun;

            if (OwnsAmbient())
            {
                RenderSettings.ambientMode = _snap.ambientMode;
                if (_w.everTrilight)
                {
                    RenderSettings.ambientSkyColor = _snap.ambientSky;
                    RenderSettings.ambientEquatorColor = _snap.ambientEquator;
                    RenderSettings.ambientGroundColor = _snap.ambientGround;
                }
                if (_w.everSkyboxIntensity) RenderSettings.ambientIntensity = _snap.ambientIntensity;
                changed = true;
            }

            if (OwnsFog())
            {
                RenderSettings.fog = _snap.fog;
                RenderSettings.fogMode = _snap.fogMode;
                RenderSettings.fogColor = _snap.fogColor;
                RenderSettings.fogDensity = _snap.fogDensity;
                RenderSettings.fogStartDistance = _snap.fogStart;
                RenderSettings.fogEndDistance = _snap.fogEnd;
                changed = true;
            }

            // Свет принадлежит нам и живёт в своей сцене — возвращаем его состояние всегда.
            if (_snap.lightValid && _snap.light != null)
            {
                Light l = _snap.light;
                l.transform.rotation = _snap.lightRotation;
                l.color = _snap.lightColor;
                l.intensity = _snap.lightIntensity;
                l.shadowStrength = _snap.lightShadowStrength;
                l.enabled = _snap.lightEnabled;
            }

            // Пересчёт ambient/отражений под восстановленное небо (при выходе из игры не нужен).
            if (changed && updateGI && _envUpdated) DynamicGI.UpdateEnvironment();

            _snap = default;
            _w = default;
        }

        void ResolveSun()
        {
            if (sunLight != null && sunLight.type != LightType.Directional)
            {
                Debug.LogWarning($"[DayNightCycle] '{sunLight.name}' не Directional Light, он будет заменён.", this);
                sunLight = null;
            }

            if (sunLight == null) sunLight = RenderSettings.sun;

            if (sunLight == null || sunLight.type != LightType.Directional)
            {
                Light found = null;
                int count = 0;
                Light[] all = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].type != LightType.Directional) continue;
                    count++;
                    if (found == null) found = all[i];
                }
                sunLight = found;
                if (count > 1)
                    Debug.LogWarning($"[DayNightCycle] В сцене {count} Directional Light. Управляется только '{found.name}'. Остальные лишние — отключите их.", this);
            }

            if (sunLight == null)
            {
                Debug.LogWarning("[DayNightCycle] Directional Light не найден: освещением управлять нечем (небо, ambient и туман работают).", this);
                return;
            }

            RenderSettings.sun = sunLight;
        }

        void CreateSkyInstance()
        {
            Shader shader = skyMaterial != null ? skyMaterial.shader : Shader.Find("NewHorizon/DayNightSky");

            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[DayNightCycle] Шейдер NewHorizon/DayNightSky недоступен или не поддерживается. Skybox сцены остаётся прежним.", this);
                return;
            }

            if (skyMaterial != null && skyMaterial.shader.name != "NewHorizon/DayNightSky")
            {
                Debug.LogWarning($"[DayNightCycle] Материал '{skyMaterial.name}' использует шейдер '{skyMaterial.shader.name}', а не NewHorizon/DayNightSky. Skybox сцены остаётся прежним.", this);
                return;
            }

            // Работаем с копией: исходные материалы проекта не изменяются и не уничтожаются.
            _skyInstance = skyMaterial != null ? new Material(skyMaterial) : new Material(shader);
            _skyInstance.name = "NH_DayNightSky (Runtime)";
            RenderSettings.skybox = _skyInstance;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>Стартовые профили цветов. Все значения потом правятся в инспекторе.</summary>
    static class DayNightDefaults
    {
        // 0 = полночь, 0.25 = восход, 0.5 = полдень, 0.75 = закат.
        // До первого и после последнего ключа градиент держит ночной цвет.
        // Ключи: ночь, предрассвет, восход, утро, полдень, вечер, закат, ночь.
        public static readonly float[] KeyTimes = { 0.17f, 0.22f, 0.25f, 0.32f, 0.5f, 0.7f, 0.75f, 0.82f };

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        static Gradient Make(params Color[] c)
        {
            var g = new Gradient();
            var keys = new GradientColorKey[c.Length];
            for (int i = 0; i < c.Length; i++) keys[i] = new GradientColorKey(c[i], KeyTimes[i]);
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        public static Gradient SunColor() => Make(
            C(0.05f, 0.07f, 0.15f), C(0.30f, 0.25f, 0.40f), C(1.00f, 0.50f, 0.25f), C(1.00f, 0.85f, 0.65f),
            C(1.00f, 0.96f, 0.88f), C(1.00f, 0.82f, 0.58f), C(1.00f, 0.38f, 0.15f), C(0.05f, 0.07f, 0.15f));

        public static Gradient Zenith() => Make(
            C(0.012f, 0.020f, 0.060f), C(0.070f, 0.090f, 0.250f), C(0.220f, 0.330f, 0.620f), C(0.200f, 0.420f, 0.820f),
            C(0.100f, 0.330f, 0.800f), C(0.160f, 0.360f, 0.760f), C(0.170f, 0.200f, 0.480f), C(0.012f, 0.020f, 0.060f));

        public static Gradient Horizon() => Make(
            C(0.030f, 0.050f, 0.110f), C(0.350f, 0.270f, 0.420f), C(1.000f, 0.560f, 0.340f), C(0.720f, 0.800f, 0.900f),
            C(0.660f, 0.800f, 0.950f), C(0.850f, 0.780f, 0.700f), C(1.000f, 0.420f, 0.240f), C(0.030f, 0.050f, 0.110f));

        public static Gradient AmbientSky() => Make(
            C(0.07f, 0.09f, 0.17f), C(0.16f, 0.17f, 0.32f), C(0.42f, 0.42f, 0.62f), C(0.48f, 0.62f, 0.88f),
            C(0.52f, 0.68f, 0.98f), C(0.48f, 0.60f, 0.86f), C(0.36f, 0.32f, 0.55f), C(0.07f, 0.09f, 0.17f));

        public static Gradient AmbientEquator() => Make(
            C(0.05f, 0.06f, 0.12f), C(0.14f, 0.13f, 0.24f), C(0.62f, 0.46f, 0.42f), C(0.55f, 0.60f, 0.68f),
            C(0.55f, 0.60f, 0.64f), C(0.60f, 0.55f, 0.52f), C(0.50f, 0.30f, 0.28f), C(0.05f, 0.06f, 0.12f));

        public static Gradient AmbientGround() => Make(
            C(0.03f, 0.03f, 0.06f), C(0.07f, 0.06f, 0.10f), C(0.28f, 0.22f, 0.20f), C(0.30f, 0.28f, 0.25f),
            C(0.28f, 0.26f, 0.24f), C(0.30f, 0.26f, 0.22f), C(0.20f, 0.14f, 0.14f), C(0.03f, 0.03f, 0.06f));

        public static AnimationCurve SunIntensity()
        {
            var c = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.05f, 0.15f), new Keyframe(0.18f, 0.55f),
                new Keyframe(0.45f, 0.88f), new Keyframe(1f, 1f));
            SmoothAll(c);
            return c;
        }

        public static AnimationCurve FogByTime()
        {
            var c = new AnimationCurve(
                new Keyframe(0f, 1.0f), new Keyframe(0.2f, 1.3f), new Keyframe(0.25f, 1.9f), new Keyframe(0.32f, 1.3f),
                new Keyframe(0.5f, 0.8f), new Keyframe(0.7f, 1.0f), new Keyframe(0.75f, 1.3f), new Keyframe(0.82f, 1.0f),
                new Keyframe(1f, 1.0f));
            SmoothAll(c);
            return c;
        }

        static void SmoothAll(AnimationCurve c)
        {
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        }
    }
}

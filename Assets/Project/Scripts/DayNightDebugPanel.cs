// Необязательная отладочная панель: время, пауза, ускорение, прыжки по фазам.
// Работает только в редакторе и Development Build. Открытие/закрытие — F8.
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NewHorizon.DayNight
{
    [AddComponentMenu("NEW HORIZON/Day Night Debug Panel")]
    public sealed class DayNightDebugPanel : MonoBehaviour
    {
        [SerializeField] DayNightCycle cycle;
        [SerializeField] bool visible = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        static readonly float[] Speeds = { 1f, 10f, 50f, 200f, 1000f };

        void Awake()
        {
            if (cycle == null) cycle = FindFirstObjectByType<DayNightCycle>();
        }

        void Update()
        {
            bool toggle = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) toggle = true;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F8)) toggle = true;
#endif
            if (toggle) visible = !visible;
        }

        void OnGUI()
        {
            if (!visible || cycle == null) return;

            GUILayout.BeginArea(new Rect(12, 12, 320, 260), GUI.skin.box);
            GUILayout.Label($"День {cycle.DayCount + 1}   {FormatTime(cycle.TimeOfDay)}   [{cycle.Phase}]");
            GUILayout.Label($"Высота солнца: {cycle.SunElevationDegrees:0.0}°   Луна: {cycle.MoonPhase:0.00}");

            float h = GUILayout.HorizontalSlider(cycle.TimeOfDay, 0f, 23.99f);
            if (!Mathf.Approximately(h, cycle.TimeOfDay)) cycle.SetTime(h);

            cycle.Paused = GUILayout.Toggle(cycle.Paused, " Пауза");

            GUILayout.Label($"Скорость: x{cycle.TimeScale:0}");
            GUILayout.BeginHorizontal();
            foreach (float s in Speeds)
                if (GUILayout.Button("x" + s)) cycle.TimeScale = s;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Рассвет")) cycle.SetPhase(DayPhase.Dawn);
            if (GUILayout.Button("Утро")) cycle.SetPhase(DayPhase.Morning);
            if (GUILayout.Button("День")) cycle.SetPhase(DayPhase.Day);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Вечер")) cycle.SetPhase(DayPhase.Evening);
            if (GUILayout.Button("Закат")) cycle.SetPhase(DayPhase.Sunset);
            if (GUILayout.Button("Ночь")) cycle.SetPhase(DayPhase.Night);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static string FormatTime(float hour)
        {
            int hh = Mathf.FloorToInt(hour);
            int mm = Mathf.FloorToInt((hour - hh) * 60f);
            return $"{hh:00}:{mm:00}";
        }
#endif
    }
}

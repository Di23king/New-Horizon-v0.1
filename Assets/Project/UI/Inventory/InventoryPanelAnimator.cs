using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Плавное открытие/закрытие панели инвентаря: прозрачность, лёгкий сдвиг и масштаб,
/// затемнение фона и (необязательно) размытие через глобальный Volume.
/// Вешается на InventoryPanel. Если не подключён к InventoryUI, инвентарь работает как раньше.
/// Работает на unscaled time, поэтому не зависит от Time.timeScale.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class InventoryPanelAnimator : MonoBehaviour
{
    [Header("Фон")]
    [Tooltip("CanvasGroup полноэкранного затемнения (объект InventoryBackdrop).")]
    [SerializeField] private CanvasGroup backdropGroup;

    [Tooltip("Необязательно: глобальный Volume с Depth of Field (Gaussian) для размытия мира. Вес меняется от 0 до Max Blur Weight.")]
    [SerializeField] private Volume blurVolume;

    [Header("Анимация")]
    [SerializeField, Min(0.01f)] private float openDuration = 0.22f;
    [SerializeField, Min(0.01f)] private float closeDuration = 0.15f;
    [Tooltip("На сколько пикселей панель «выезжает» снизу при открытии.")]
    [SerializeField] private float slideOffset = 28f;
    [SerializeField, Range(0.8f, 1f)] private float closedScale = 0.97f;
    [SerializeField, Range(0f, 1f)] private float maxBlurWeight = 1f;

    private CanvasGroup group;
    private RectTransform rect;
    private Vector2 basePosition;
    private bool initialized;
    private float visibility;
    private Coroutine routine;

    public void Show()
    {
        Init();

        Apply(visibility);
        gameObject.SetActive(true);

        if (backdropGroup != null)
            backdropGroup.gameObject.SetActive(true);

        group.interactable = true;
        group.blocksRaycasts = true;

        Play(1f, openDuration);
    }

    public void Hide()
    {
        Init();

        if (!gameObject.activeInHierarchy)
        {
            ResetState();
            return;
        }

        group.interactable = false;
        group.blocksRaycasts = false;

        Play(0f, closeDuration);
    }

    private void OnDisable()
    {
        routine = null;
        ResetState();
    }

    private void Init()
    {
        if (initialized)
            return;

        group = GetComponent<CanvasGroup>();
        rect = (RectTransform)transform;
        basePosition = rect.anchoredPosition;
        visibility = 0f;
        initialized = true;
    }

    private void Play(float target, float duration)
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(Animate(target, duration));
    }

    private IEnumerator Animate(float target, float duration)
    {
        float start = visibility;
        float total = duration * Mathf.Abs(target - start);
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / total);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            visibility = Mathf.Lerp(start, target, eased);
            Apply(visibility);

            yield return null;
        }

        visibility = target;
        Apply(visibility);
        routine = null;

        if (target <= 0f)
        {
            ResetState();
            gameObject.SetActive(false);
        }
    }

    private void Apply(float v)
    {
        group.alpha = v;
        rect.localScale = Vector3.one * Mathf.Lerp(closedScale, 1f, v);
        rect.anchoredPosition = basePosition + Vector2.down * (slideOffset * (1f - v));

        if (backdropGroup != null)
            backdropGroup.alpha = v;

        if (blurVolume != null)
            blurVolume.weight = v * maxBlurWeight;
    }

    private void ResetState()
    {
        visibility = 0f;

        if (initialized)
            Apply(0f);

        if (backdropGroup != null)
            backdropGroup.gameObject.SetActive(false);

        if (blurVolume != null)
            blurVolume.weight = 0f;
    }
}

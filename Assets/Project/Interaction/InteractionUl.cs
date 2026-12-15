using TMPro;
using UnityEngine;

/// <summary>
/// Временная подсказка взаимодействия: "[E] Открыть".
/// Ничего не знает об игроке и объектах: только показывает и скрывает текст.
/// Повесьте на пустой объект внутри Canvas; текст задаётся дочерним TMP_Text.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class InteractionUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Текст подсказки (TextMeshPro - Text (UI)).")]
    [SerializeField] private TMP_Text promptText;

    [Header("Settings")]
    [Tooltip("Формат подсказки. {0} - клавиша, {1} - действие.")]
    [SerializeField] private string format = "[{0}] {1}";

    [Tooltip("Скорость появления и исчезновения (альфа в секунду). 0 = мгновенно.")]
    [SerializeField, Min(0f)] private float fadeSpeed = 12f;

    private CanvasGroup canvasGroup;
    private float targetAlpha;

    private string lastKey;
    private string lastAction;

    /// <summary>Должна ли подсказка сейчас быть видна.</summary>
    public bool IsVisible => targetAlpha > 0f;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        // Подсказка не должна перехватывать клики мыши.
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        if (promptText == null)
            promptText = GetComponentInChildren<TMP_Text>(true);

        if (promptText == null)
            Debug.LogWarning("InteractionUI: не назначен Prompt Text.", this);

        // Если Show уже вызывали до Awake, не сбрасываем состояние.
        canvasGroup.alpha = targetAlpha;
    }

    private void Update()
    {
        if (canvasGroup == null || Mathf.Approximately(canvasGroup.alpha, targetAlpha))
            return;

        if (fadeSpeed <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            return;
        }

        canvasGroup.alpha = Mathf.MoveTowards(
            canvasGroup.alpha,
            targetAlpha,
            fadeSpeed * Time.unscaledDeltaTime
        );
    }

    /// <summary>
    /// Показывает подсказку. Текст пересобирается только при изменении,
    /// поэтому вызывать метод каждый кадр безопасно.
    /// </summary>
    public void Show(string keyLabel, string actionText)
    {
        targetAlpha = 1f;

        if (promptText == null)
            return;

        if (keyLabel == lastKey && actionText == lastAction)
            return;

        lastKey = keyLabel;
        lastAction = actionText;

        promptText.text = BuildText(keyLabel, actionText);
    }

    /// <summary>Плавно скрывает подсказку.</summary>
    public void Hide()
    {
        targetAlpha = 0f;
    }

    private string BuildText(string keyLabel, string actionText)
    {
        try
        {
            return string.Format(format, keyLabel, actionText);
        }
        catch (System.FormatException)
        {
            // Ошибка в строке формата из Inspector не должна ломать игру.
            return "[" + keyLabel + "] " + actionText;
        }
    }
}
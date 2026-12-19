using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Голубая подсветка слота при наведении курсора. Чисто визуальный компонент:
/// не трогает данные инвентаря и перетаскивание.
/// </summary>
public class InventorySlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Graphic frame;
    [SerializeField] private Graphic fill;
    [SerializeField] private Color frameNormal = new Color(0.30f, 0.78f, 1f, 0.35f);
    [SerializeField] private Color frameHover = new Color(0.40f, 0.88f, 1f, 1f);
    [SerializeField] private Color fillNormal = new Color(0.07f, 0.12f, 0.17f, 0.80f);
    [SerializeField] private Color fillHover = new Color(0.10f, 0.20f, 0.28f, 0.92f);

    public void Configure(Graphic frameGraphic, Graphic fillGraphic,
        Color frameNormalColor, Color frameHoverColor,
        Color fillNormalColor, Color fillHoverColor)
    {
        frame = frameGraphic;
        fill = fillGraphic;
        frameNormal = frameNormalColor;
        frameHover = frameHoverColor;
        fillNormal = fillNormalColor;
        fillHover = fillHoverColor;
    }

    private void OnEnable() => SetHover(false);

    public void OnPointerEnter(PointerEventData eventData) => SetHover(true);

    public void OnPointerExit(PointerEventData eventData) => SetHover(false);

    private void SetHover(bool hover)
    {
        if (frame != null)
            frame.color = hover ? frameHover : frameNormal;

        if (fill != null)
            fill.color = hover ? fillHover : fillNormal;
    }
}

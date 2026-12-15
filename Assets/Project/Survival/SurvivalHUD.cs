using UnityEngine;
using UnityEngine.UI;

public class SurvivalHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerSurvival playerSurvival;

    [Header("Survival Bars")]
    [SerializeField] private Image healthFill;
    [SerializeField] private Image hungerFill;
    [SerializeField] private Image thirstFill;

    [Header("Stamina")]
    [SerializeField] private GameObject staminaBar;
    [SerializeField] private Image staminaFill;
    [SerializeField] private float staminaDisplayDuration = 2f;

    private float staminaDisplayTimer;
    private float previousStamina;

    private void OnEnable()
    {
        if (playerSurvival != null)
            playerSurvival.OnSurvivalChanged += UpdateHUD;
    }

    private void Start()
    {
        if (playerSurvival == null)
        {
            Debug.LogError("[SurvivalHUD] PlayerSurvival не назначен!", this);
            return;
        }

        previousStamina = playerSurvival.CurrentStamina;

        if (staminaBar != null)
            staminaBar.SetActive(false);

        UpdateHUD();
    }

    private void OnDisable()
    {
        if (playerSurvival != null)
            playerSurvival.OnSurvivalChanged -= UpdateHUD;
    }

    private void Update()
    {
        if (staminaDisplayTimer > 0f)
        {
            staminaDisplayTimer -= Time.deltaTime;

            if (staminaDisplayTimer <= 0f && staminaBar != null)
                staminaBar.SetActive(false);
        }
    }

    private void UpdateHUD()
    {
        if (playerSurvival == null)
            return;

        UpdateFill(healthFill,
            playerSurvival.CurrentHealth,
            playerSurvival.MaxHealth);

        UpdateFill(hungerFill,
            playerSurvival.CurrentHunger,
            playerSurvival.MaxHunger);

        UpdateFill(thirstFill,
            playerSurvival.CurrentThirst,
            playerSurvival.MaxThirst);

        UpdateFill(staminaFill,
            playerSurvival.CurrentStamina,
            playerSurvival.MaxStamina);

        float currentStamina = playerSurvival.CurrentStamina;

        if (!Mathf.Approximately(currentStamina, previousStamina))
        {
            ShowStamina();
            previousStamina = currentStamina;
        }
    }

    private void UpdateFill(Image fill, float current, float maximum)
    {
        if (fill == null || maximum <= 0f)
            return;

        fill.fillAmount = Mathf.Clamp01(current / maximum);
    }

    private void ShowStamina()
    {
        if (staminaBar == null)
            return;

        staminaBar.SetActive(true);
        staminaDisplayTimer = staminaDisplayDuration;
    }
}
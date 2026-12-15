using System;
using UnityEngine;

public class PlayerSurvival : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;

    [Header("Hunger")]
    [SerializeField] private float maxHunger = 100f;
    [SerializeField] private float currentHunger = 100f;
    [SerializeField] private float hungerDrainRate = 0.15f;

    [Header("Thirst")]
    [SerializeField] private float maxThirst = 100f;
    [SerializeField] private float currentThirst = 100f;
    [SerializeField] private float thirstDrainRate = 0.25f;

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float currentStamina = 100f;
    [SerializeField] private float staminaDrainRate = 20f;
    [SerializeField] private float staminaRegenRate = 15f;
    [SerializeField] private float staminaRegenDelay = 1f;

    [Header("Starvation")]
    [SerializeField] private float starvationDamage = 2f;
    [SerializeField] private float starvationDamageInterval = 2f;

    [Header("Dehydration")]
    [SerializeField] private float dehydrationDamage = 3f;
    [SerializeField] private float dehydrationDamageInterval = 2f;

    [Header("Health Regeneration")]
    [Tooltip("Включить пассивную регенерацию здоровья.")]
    [SerializeField] private bool enableHealthRegen = true;
    [Tooltip("Регенерация идёт, только пока голод СТРОГО выше этого значения (в % от максимума).")]
    [SerializeField, Range(0f, 100f)] private float regenMinHungerPercent = 75f;
    [Tooltip("Регенерация идёт, только пока жажда СТРОГО выше этого значения (в % от максимума).")]
    [SerializeField, Range(0f, 100f)] private float regenMinThirstPercent = 75f;
    [Tooltip("Сколько HP восстанавливается за один тик.")]
    [SerializeField, Min(0f)] private float regenAmount = 1f;
    [Tooltip("Интервал между тиками регенерации, секунды.")]
    [SerializeField, Min(0.1f)] private float regenInterval = 4f;
    [Tooltip("Пауза регенерации после получения урона, секунды.")]
    [SerializeField, Min(0f)] private float regenDelayAfterDamage = 5f;

    private float starvationTimer;
    private float dehydrationTimer;
    private float staminaRegenTimer;
    private float regenTimer;
    private float regenPauseTimer;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;

    public float MaxHunger => maxHunger;
    public float CurrentHunger => currentHunger;

    public float MaxThirst => maxThirst;
    public float CurrentThirst => currentThirst;

    public float MaxStamina => maxStamina;
    public float CurrentStamina => currentStamina;

    public float StaminaDrainRate => staminaDrainRate;
    public float StaminaRegenRate => staminaRegenRate;

    public bool CanSprint => currentStamina > 0f;
    public bool IsDead => currentHealth <= 0f;

    // Нужны ли игроку восстановление этих показателей (используется при применении предметов).
    public bool NeedsHealth => !IsDead && currentHealth < maxHealth;
    public bool NeedsHunger => currentHunger < maxHunger;
    public bool NeedsThirst => currentThirst < maxThirst;
    public bool NeedsStamina => currentStamina < maxStamina;

    /// <summary>Выполняются ли сейчас условия пассивной регенерации здоровья (без учёта паузы после урона).</summary>
    public bool MeetsHealthRegenConditions =>
        enableHealthRegen &&
        NeedsHealth &&
        maxHunger > 0f && maxThirst > 0f &&
        currentHunger / maxHunger * 100f > regenMinHungerPercent &&
        currentThirst / maxThirst * 100f > regenMinThirstPercent;

    public event Action OnSurvivalChanged;
    public event Action OnPlayerDied;

    private void Start()
    {
        NotifyChanged();
    }

    private void Update()
    {
        if (IsDead)
            return;

        UpdateHunger();
        UpdateThirst();
        UpdateStamina();
        UpdateStarvation();
        UpdateDehydration();
        UpdateHealthRegen();
    }

    private void UpdateHunger()
    {
        if (currentHunger <= 0f)
            return;

        currentHunger = Mathf.Max(
            0f,
            currentHunger - hungerDrainRate * Time.deltaTime
        );

        NotifyChanged();
    }

    private void UpdateThirst()
    {
        if (currentThirst <= 0f)
            return;

        currentThirst = Mathf.Max(
            0f,
            currentThirst - thirstDrainRate * Time.deltaTime
        );

        NotifyChanged();
    }

    private void UpdateStamina()
    {
        if (staminaRegenTimer > 0f)
        {
            staminaRegenTimer -= Time.deltaTime;
            return;
        }

        if (currentStamina >= maxStamina)
            return;

        currentStamina = Mathf.Min(
            maxStamina,
            currentStamina + staminaRegenRate * Time.deltaTime
        );

        NotifyChanged();
    }

    private void UpdateStarvation()
    {
        if (currentHunger > 0f)
        {
            starvationTimer = 0f;
            return;
        }

        starvationTimer += Time.deltaTime;

        if (starvationTimer >= starvationDamageInterval)
        {
            starvationTimer = 0f;
            TakeDamage(starvationDamage);
        }
    }

    private void UpdateDehydration()
    {
        if (currentThirst > 0f)
        {
            dehydrationTimer = 0f;
            return;
        }

        dehydrationTimer += Time.deltaTime;

        if (dehydrationTimer >= dehydrationDamageInterval)
        {
            dehydrationTimer = 0f;
            TakeDamage(dehydrationDamage);
        }
    }

    private void UpdateHealthRegen()
    {
        // Пауза после урона: таймер тика не копится.
        if (regenPauseTimer > 0f)
        {
            regenPauseTimer -= Time.deltaTime;
            regenTimer = 0f;
            return;
        }

        if (!MeetsHealthRegenConditions)
        {
            regenTimer = 0f;
            return;
        }

        regenTimer += Time.deltaTime;

        if (regenTimer >= regenInterval)
        {
            regenTimer -= regenInterval;
            Heal(regenAmount);
        }
    }

    public void DrainStamina(float amount)
    {
        if (IsDead || amount <= 0f || currentStamina <= 0f)
            return;

        currentStamina = Mathf.Max(0f, currentStamina - amount);
        staminaRegenTimer = staminaRegenDelay;

        NotifyChanged();
    }

    public void RestoreStamina(float amount)
    {
        if (IsDead || amount <= 0f)
            return;

        currentStamina = Mathf.Min(
            maxStamina,
            currentStamina + amount
        );

        NotifyChanged();
    }

    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f)
            return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);

        // Урон сбрасывает регенерацию и ставит её на паузу.
        regenPauseTimer = regenDelayAfterDamage;
        regenTimer = 0f;

        NotifyChanged();

        if (IsDead)
        {
            OnPlayerDied?.Invoke();
            Debug.Log("[Survival] Игрок погиб.");
        }
    }

    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f)
            return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        NotifyChanged();
    }

    public void RestoreHunger(float amount)
    {
        if (amount <= 0f)
            return;

        currentHunger = Mathf.Min(maxHunger, currentHunger + amount);
        NotifyChanged();
    }

    public void RestoreThirst(float amount)
    {
        if (amount <= 0f)
            return;

        currentThirst = Mathf.Min(maxThirst, currentThirst + amount);
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        OnSurvivalChanged?.Invoke();
    }
}
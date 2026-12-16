using UnityEngine;

public class BuildablePiece : MonoBehaviour
{
    [Header("Durability")]
    [SerializeField] private float maxHealth = 100f;

    private float currentHealth;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;

    public float HealthNormalized =>
        maxHealth > 0f ? currentHealth / maxHealth : 0f;

    public bool NeedsRepair => currentHealth < maxHealth;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void Initialize(float health = -1f)
    {
        currentHealth = health < 0f
            ? maxHealth
            : Mathf.Clamp(health, 0f, maxHealth);
    }

    public bool Repair(float amount)
    {
        if (amount <= 0f || !NeedsRepair)
            return false;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);

        return true;
    }

    public bool TakeDamage(float amount)
    {
        if (amount <= 0f)
            return false;

        currentHealth = Mathf.Max(currentHealth - amount, 0f);

        return currentHealth <= 0f;
    }
    [ContextMenu("TEST: Take 50 Damage")]
    private void TestDamage()
    {
        TakeDamage(50f);
        Debug.Log($"[BuildablePiece] Объект: {name} | Позиция: {transform.position} | HP: {CurrentHealth}/{MaxHealth}", this);
    }
}
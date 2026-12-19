using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ХП игрока. Реализует IDamageable — рыбы с FishAttack наносят по нему урон.
/// При 0 HP игрок умирает: отключается управление и гарпун, летит событие OnDied.
/// События нужны будущему UI (полоска ХП).
/// </summary>
public class PlayerHealth : MonoBehaviour, IDamageable
{
    [Header("Здоровье")]
    public int maxHealth = 100;
    [SerializeField] private int currentHealth;

    [Header("Получение урона")]
    [Tooltip("Секунды неуязвимости после удара — чтобы не съедали за один кадр.")]
    public float invulnerabilityTime = 0.8f;
    [Tooltip("Сила отталкивания от источника урона (нужен Rigidbody2D). 0 — без отталкивания.")]
    public float knockbackForce = 6f;

    [Header("Смерть")]
    [Tooltip("Эти компоненты выключаются при смерти (перетащи PlayerMovement, HarpoonGun и т.п.).")]
    public Behaviour[] disableOnDeath;
    public bool reloadSceneOnDeath = false;
    public float reloadDelay = 2f;

    [Header("Неуязвимость")]
    [Tooltip("Пока включено — TakeDamage полностью игнорируется. Ставит GameEnding после победного " +
             "финала (достиг дна), чтобы случайно заагрившаяся рыба не портила концовку.")]
    public bool invincible = false;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsDead { get; private set; }
    public bool IsInvulnerable => invulnTimer > 0f;

    /// <summary>(текущее HP, максимум) — при любом изменении.</summary>
    public event Action<int, int> OnHealthChanged;
    /// <summary>(полученный урон, позиция источника) — при успешном ударе.</summary>
    public event Action<int, Vector2> OnDamaged;
    public event Action OnDied;

    private float invulnTimer;
    private Rigidbody2D rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (currentHealth <= 0 || currentHealth > maxHealth)
            currentHealth = maxHealth;
    }

    void Start()
    {
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    void Update()
    {
        if (invulnTimer > 0f)
            invulnTimer -= Time.deltaTime;
    }

    public void TakeDamage(int amount, Vector2 sourcePosition)
    {
        if (IsDead || IsInvulnerable || invincible || amount <= 0)
            return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        invulnTimer = invulnerabilityTime;

        if (knockbackForce > 0f && rb != null)
        {
            Vector2 dir = ((Vector2)transform.position - sourcePosition).normalized;
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector2.up;
            rb.AddForce(dir * knockbackForce, ForceMode2D.Impulse);
        }

        Debug.Log($"[PlayerHealth] -{amount}  ->  {currentHealth}/{maxHealth}");
        OnDamaged?.Invoke(amount, sourcePosition);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (currentHealth == 0)
            Die();
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0)
            return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    private void Die()
    {
        if (IsDead)
            return;

        IsDead = true;
        Debug.Log("[PlayerHealth] Игрок погиб.");

        if (disableOnDeath != null)
        {
            foreach (var b in disableOnDeath)
                if (b != null)
                    b.enabled = false;
        }

        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        OnDied?.Invoke();

        if (reloadSceneOnDeath)
            Invoke(nameof(ReloadScene), reloadDelay);
    }

    private void ReloadScene()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OnValidate()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth == 0 ? maxHealth : currentHealth, 0, maxHealth);
    }
}

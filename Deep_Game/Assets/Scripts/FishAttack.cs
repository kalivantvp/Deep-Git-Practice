using UnityEngine;

/// <summary>
/// Реализуется на игроке (позже — на системе ХП), чтобы существа могли наносить урон.
/// Пока не реализовано нигде — FishAttack просто пишет укус в консоль.
/// </summary>
public interface IDamageable
{
    void TakeDamage(int amount, Vector2 sourcePosition);
}

/// <summary>
/// Дополнение к FishMovement: делает вид рыбы хищным.
/// Игрок в радиусе Aggro → рыба перехватывает управление движением и преследует,
/// в упор — кусает с кулдауном и коротким отскоком. Игрок ушёл за Lose Range → рыба возвращается к блужданию.
/// Вешать вручную только на нужные виды.
/// </summary>
[RequireComponent(typeof(FishMovement))]
public class FishAttack : MonoBehaviour
{
    [Header("Цель")]
    [Tooltip("Тег игрока. Если тег не найден — ищется PlayerMovement в сцене.")]
    public string playerTag = "Player";

    [Header("Агрессия")]
    public float aggroRange = 4f;
    [Tooltip("Дальше этого расстояния рыба теряет интерес. Должно быть больше Aggro Range.")]
    public float loseRange = 7f;
    [Tooltip("Множитель к крейсерской скорости во время преследования.")]
    public float chaseSpeedMultiplier = 2f;

    [Header("Атака")]
    public int damage = 10;
    public float attackRange = 0.6f;
    public float attackCooldown = 1.5f;
    [Tooltip("Сколько секунд рыба отходит назад после укуса.")]
    public float recoilTime = 0.5f;

    public bool IsEngaged { get; private set; }

    private FishMovement movement;
    private Transform player;
    private float cooldownTimer;
    private float recoilTimer;

    void Awake()
    {
        movement = GetComponent<FishMovement>();

        // Хищника нельзя поймать гарпуном. Спавнер, снимая с рыбы агрессию,
        // вернёт catchable обратно в true.
        var fish = GetComponent<Fish>();
        if (fish != null)
            fish.catchable = false;
    }

    void Start()
    {
        AcquirePlayer();
        if (player == null)
            Debug.LogWarning($"{name}: FishAttack не нашёл игрока (тег '{playerTag}').");
    }

    void Update()
    {
        if (player == null)
        {
            AcquirePlayer();
            return;
        }

        float dt = Time.deltaTime;
        cooldownTimer -= dt;
        recoilTimer -= dt;

        Vector2 selfPos = transform.position;
        Vector2 playerPos = player.position;
        float dist = Vector2.Distance(selfPos, playerPos);

        // гистерезис: заводимся на aggroRange, отпускаем только на loseRange
        if (!IsEngaged && dist <= aggroRange)
            IsEngaged = true;
        else if (IsEngaged && dist > loseRange)
        {
            IsEngaged = false;
            movement.ClearExternalControl();
        }

        if (!IsEngaged)
            return;

        if (recoilTimer > 0f)
        {
            Vector2 away = (selfPos - playerPos).sqrMagnitude > 0.0001f
                ? (selfPos - playerPos).normalized
                : Vector2.up;
            movement.SetChaseTarget(selfPos + away * 2f, chaseSpeedMultiplier);
            return;
        }

        movement.SetChaseTarget(playerPos, chaseSpeedMultiplier);

        if (dist <= attackRange && cooldownTimer <= 0f)
        {
            cooldownTimer = attackCooldown;
            recoilTimer = recoilTime;

            var target = player.GetComponentInParent<IDamageable>();
            if (target != null)
                target.TakeDamage(damage, selfPos);
            else
                Debug.Log($"{name} кусает игрока на {damage} (IDamageable ещё нет — ХП не реализовано).");
        }
    }

    private void AcquirePlayer()
    {
        GameObject go = null;

        if (!string.IsNullOrEmpty(playerTag))
        {
            try { go = GameObject.FindGameObjectWithTag(playerTag); }
            catch { go = null; }   // такого тега нет в проекте — не страшно
        }

        if (go == null)
        {
            var pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null)
                go = pm.gameObject;
        }

        if (go != null)
            player = go.transform;
    }

    void OnDisable()
    {
        if (movement != null)
            movement.ClearExternalControl();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
        Gizmos.color = new Color(1f, 0.9f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, loseRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}

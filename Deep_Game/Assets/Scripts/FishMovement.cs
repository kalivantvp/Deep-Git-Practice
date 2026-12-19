using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Естественное случайное плавание рыб и морских существ.
/// Рыба выбирает точку курса в своей зоне обитания, плавно доворачивает к ней и плывёт,
/// периодически меняя цель. Скорость слегка колеблется (Perlin) для живости.
/// FishAttack может временно перехватывать управление через SetChaseTarget().
/// </summary>
[DisallowMultipleComponent]
public class FishMovement : MonoBehaviour
{
    public enum FacingMode { None, Rotate, FlipX }

    [Header("Скорость")]
    public float cruiseSpeed = 2f;
    [Tooltip("Как быстро набирается/сбрасывается модуль скорости (ед/сек²).")]
    public float acceleration = 4f;
    [Tooltip("Скорость доворота ТРАЕКТОРИИ к курсу, град/сек. Рыба поворачивает, не теряя " +
             "скорости, поэтому не 'зависает', разворачиваясь на месте.")]
    public float steerSpeed = 150f;
    [Tooltip("Скорость доворота СПРАЙТА к курсу, град/сек (для FacingMode.Rotate). " +
             "Держите не ниже steerSpeed, чтобы спрайт успевал за траекторией.")]
    public float turnSpeed = 200f;

    [Header("Блуждание")]
    [Tooltip("Радиус, в котором выбирается следующая точка курса.")]
    public float wanderRadius = 2.5f;
    public float repathIntervalMin = 1.5f;
    public float repathIntervalMax = 4f;
    [Tooltip("На каком расстоянии точка считается достигнутой.")]
    public float arriveDistance = 0.4f;
    [Range(0f, 0.5f)]
    [Tooltip("Случайные колебания скорости для живости (0 = ровный ход).")]
    public float speedJitter = 0.15f;
    [Range(0f, 1f)]
    [Tooltip("Вероятность, что следующая точка курса — в произвольном месте зоны, а не " +
             "рядом с рыбой. Держит рыб распределёнными по всей зоне, а не в центре.")]
    public float roamChance = 0.4f;

    [Header("Расталкивание (против скоплений)")]
    [Tooltip("Рыба мягко отплывает от соседей, чтобы стаи не схлопывались в одну точку. " +
             "Работает и при обычном блуждании, и когда рыбу ведёт FishAttack / FishLightReaction.")]
    public bool avoidCrowding = true;
    [Tooltip("Радиус, в котором рыба замечает соседей. Небольшой — расталкивание работает " +
             "как соблюдение дистанции, а не как отпугивание.")]
    public float separationRadius = 1.5f;
    [Range(0f, 3f)]
    [Tooltip("Сила расталкивания. Меняет НАПРАВЛЕНИЕ курса рыбы, но не заставляет её тормозить, " +
             "поэтому рыбы обходят друг друга, а не дёргаются на месте.")]
    public float separationStrength = 1.1f;
    [Tooltip("Сглаживание вектора расталкивания, сек. Больше — плавнее (но медленнее реакция).")]
    public float separationSmoothing = 0.15f;

    [Header("Зона обитания")]
    public bool limitToArea = true;
    [Tooltip("Взять центр зоны из стартовой позиции объекта.")]
    public bool areaCenterIsStart = true;
    public Vector2 areaCenter;
    public Vector2 areaSize = new Vector2(6f, 6f);

    [Header("Ориентация спрайта")]
    public FacingMode facing = FacingMode.Rotate;
    [Tooltip("Куда 'смотрит' спрайт в исходном состоянии (для Rotate).")]
    public Vector2 spriteForward = Vector2.right;

    // --- внешнее управление (FishAttack); не сериализуется ---
    [System.NonSerialized] public bool externalControl;
    [System.NonSerialized] public Vector2 externalTarget;
    [System.NonSerialized] public float externalSpeedMultiplier = 1f;

    private Vector2 velocity;
    private Vector2 wanderTarget;
    private float repathTimer;
    private float noiseSeed;
    private SpriteRenderer sr;

    // расталкивание соседей
    private static readonly List<Collider2D> crowdBuffer = new List<Collider2D>(24);
    private static readonly ContactFilter2D crowdFilter = new ContactFilter2D
    {
        useTriggers = true,
        useLayerMask = false,
        useDepth = false,
    };
    private Vector2 cachedSeparation;

    void Start()
    {
        if (areaCenterIsStart)
            areaCenter = transform.position;

        sr = GetComponentInChildren<SpriteRenderer>();
        noiseSeed = Random.value * 100f;

        PickWanderTarget();
        velocity = ((wanderTarget - (Vector2)transform.position).normalized) * cruiseSpeed * 0.6f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector2 pos = transform.position;

        Vector2 target;
        float speed;

        // вектор «оттолкнуться от соседей» — считаем один раз за кадр
        Vector2 sep = (avoidCrowding && separationStrength > 0f) ? ComputeSeparation(pos) : Vector2.zero;

        if (externalControl)
        {
            // FishAttack / FishLightReaction ведут рыбу в точку (игрок, фонарик);
            // расталкивание ниже (heading += sep) разносит преследователей в кольцо.
            target = externalTarget;
            speed = cruiseSpeed * externalSpeedMultiplier;
        }
        else
        {
            repathTimer -= dt;
            if (repathTimer <= 0f || Vector2.Distance(pos, wanderTarget) <= arriveDistance)
                PickWanderTarget();

            target = wanderTarget;

            float n = Mathf.PerlinNoise(noiseSeed, Time.time * 0.5f) - 0.5f;
            speed = cruiseSpeed * (1f + n * 2f * speedJitter);
        }

        // курс к цели
        Vector2 seek = target - pos;
        Vector2 heading = seek.sqrMagnitude > 0.0001f ? seek.normalized
            : (velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.right);

        // расталкивание меняет НАПРАВЛЕНИЕ курса, а не факт движения: рыба всегда плывёт
        // со своей скоростью, просто обходит соседей — поэтому не «дёргается на месте»
        heading += sep * separationStrength;
        heading = heading.sqrMagnitude > 0.0001f ? heading.normalized
            : (velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.right);

        // поворот траектории — угловой, с сохранением модуля скорости (не проходим через ноль)
        float curSpeed = velocity.magnitude;
        Vector2 curDir = curSpeed > 0.001f ? velocity / curSpeed : heading;
        float curAng = Mathf.Atan2(curDir.y, curDir.x) * Mathf.Rad2Deg;
        float tgtAng = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg;
        float newAng = Mathf.MoveTowardsAngle(curAng, tgtAng, steerSpeed * dt) * Mathf.Deg2Rad;

        float newSpeed = Mathf.MoveTowards(curSpeed, speed, acceleration * dt);
        velocity = new Vector2(Mathf.Cos(newAng), Mathf.Sin(newAng)) * newSpeed;

        pos += velocity * dt;

        if (limitToArea && !externalControl)
            pos = ClampToArea(pos, ref velocity);

        transform.position = pos;
        ApplyFacing(velocity);
    }

    private void PickWanderTarget()
    {
        repathTimer = Random.Range(repathIntervalMin, repathIntervalMax);

        Vector2 pos = transform.position;
        // новая точка курса всегда заметно дальше, чем arriveDistance, — иначе рыба
        // «долетает» до неё за кадр, тут же выбирает следующую и крутится на месте
        float minStep = Mathf.Max(arriveDistance * 4f, wanderRadius * 0.35f);

        Vector2 dir = Random.insideUnitCircle;
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;

        if (limitToArea)
        {
            Vector2 half = areaSize * 0.5f;

            Vector2 p;
            if (Random.value < roamChance)
            {
                // произвольная точка зоны — чтобы рыбы расплывались по всей площади
                p = areaCenter + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
                if ((p - pos).sqrMagnitude < minStep * minStep)
                    p = pos + dir * minStep;
            }
            else
            {
                p = pos + dir * Random.Range(minStep, Mathf.Max(minStep + 0.1f, wanderRadius));
            }

            p.x = Mathf.Clamp(p.x, areaCenter.x - half.x, areaCenter.x + half.x);
            p.y = Mathf.Clamp(p.y, areaCenter.y - half.y, areaCenter.y + half.y);

            // рыба у края: после клампа точка прилипла к ней — уводим внутрь зоны
            if ((p - pos).sqrMagnitude < (minStep * 0.5f) * (minStep * 0.5f))
                p = Vector2.MoveTowards(pos, areaCenter, minStep);

            wanderTarget = p;
            return;
        }

        wanderTarget = pos + dir * Mathf.Max(minStep, wanderRadius * Random.Range(0.5f, 1f));
    }

    private Vector2 ClampToArea(Vector2 pos, ref Vector2 vel)
    {
        Vector2 half = areaSize * 0.5f;
        Vector2 min = areaCenter - half;
        Vector2 max = areaCenter + half;

        bool hit = false;
        if (pos.x < min.x) { pos.x = min.x; vel.x = Mathf.Abs(vel.x); hit = true; }
        else if (pos.x > max.x) { pos.x = max.x; vel.x = -Mathf.Abs(vel.x); hit = true; }

        if (pos.y < min.y) { pos.y = min.y; vel.y = Mathf.Abs(vel.y); hit = true; }
        else if (pos.y > max.y) { pos.y = max.y; vel.y = -Mathf.Abs(vel.y); hit = true; }

        // упёрлись в край, а точка курса за краем — рыба будет тереться о стенку и вертеться.
        // Берём новую цель (обычно внутрь зоны).
        if (hit && (wanderTarget.x < min.x || wanderTarget.x > max.x
                 || wanderTarget.y < min.y || wanderTarget.y > max.y))
            PickWanderTarget();

        return pos;
    }

    /// <summary>
    /// Плавный вектор «оттягивания от соседних рыб». Сырой толчок считается каждый кадр,
    /// но экспоненциально сглаживается (separationSmoothing), чтобы курс не дёргался.
    /// Длина результата ограничена 1.
    /// </summary>
    private Vector2 ComputeSeparation(Vector2 pos)
    {
        Vector2 raw = Vector2.zero;
        int neighbours = 0;
        float r = Mathf.Max(0.05f, separationRadius);
        int n = Physics2D.OverlapCircle(pos, r, crowdFilter, crowdBuffer);

        for (int i = 0; i < n; i++)
        {
            Collider2D col = crowdBuffer[i];
            if (col == null) continue;

            FishMovement other = col.GetComponentInParent<FishMovement>();
            if (other == null || other == this) continue;

            Vector2 away = pos - (Vector2)other.transform.position;
            float d = away.magnitude;
            if (d >= r) continue;

            Vector2 dir;
            if (d < 0.0001f)
            {
                // ровно наложились — стабильное направление по особи (не случайное каждый кадр)
                float ov = noiseSeed * 12.9898f;
                dir = new Vector2(Mathf.Cos(ov), Mathf.Sin(ov));
                d = 0.05f;
            }
            else dir = away / d;

            float t = 1f - d / r;
            raw += dir * (t * t);   // вес растёт к нулю дистанции — по сути «держим дистанцию»
            neighbours++;
        }

        // зажаты со всех сторон, толчки взаимно погасились — ломаем симметрию
        // постоянным для этой особи направлением
        if (neighbours >= 3 && raw.magnitude < 0.3f)
        {
            float a = noiseSeed * 78.233f;
            raw += new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f;
        }

        if (raw.sqrMagnitude > 1f)
            raw.Normalize();

        // экспоненциальное сглаживание, независимое от частоты кадров
        float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, separationSmoothing));
        cachedSeparation = Vector2.Lerp(cachedSeparation, raw, k);
        return cachedSeparation;
    }

    private void ApplyFacing(Vector2 vel)
    {
        // страховка от NaN на самом старте; в норме скорость рыбы всегда ~cruiseSpeed
        if (vel.sqrMagnitude < 0.01f)
            return;

        switch (facing)
        {
            case FacingMode.Rotate:
                float targetAng = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg
                                  - Mathf.Atan2(spriteForward.y, spriteForward.x) * Mathf.Rad2Deg;
                float ang = Mathf.MoveTowardsAngle(transform.eulerAngles.z, targetAng, turnSpeed * Time.deltaTime);
                transform.rotation = Quaternion.Euler(0f, 0f, ang);
                break;

            case FacingMode.FlipX:
                if (sr != null && Mathf.Abs(vel.x) > 0.01f)
                    sr.flipX = vel.x < 0f;
                break;
        }
    }

    /// <summary>Перехватить управление и плыть к точке. Зовётся из FishAttack каждый кадр преследования.</summary>
    public void SetChaseTarget(Vector2 worldPos, float speedMultiplier)
    {
        externalControl = true;
        externalTarget = worldPos;
        externalSpeedMultiplier = Mathf.Max(0.1f, speedMultiplier);
    }

    /// <summary>Вернуть рыбу к обычному блужданию.</summary>
    public void ClearExternalControl()
    {
        externalControl = false;
        repathTimer = 0f;   // сразу выбрать новую точку рядом
    }

    void OnDrawGizmosSelected()
    {
        Vector2 c = Application.isPlaying || !areaCenterIsStart ? areaCenter : (Vector2)transform.position;

        if (limitToArea)
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(c, new Vector3(areaSize.x, areaSize.y, 0f));
        }

        if (Application.isPlaying)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(wanderTarget, 0.15f);
        }
    }
}

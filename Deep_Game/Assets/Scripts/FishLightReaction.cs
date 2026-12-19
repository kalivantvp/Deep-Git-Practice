using UnityEngine;

/// <summary>
/// Дополнение к FishMovement: делает рыбу чувствительной к свету фонарика.
/// Flee — рыба удирает подальше, пока её освещают. Attract — наоборот, плывёт на свет.
/// Как и FishAttack, перехватывает движение через FishMovement.SetChaseTarget().
/// Вешать вручную только на нужные виды.
/// </summary>
[RequireComponent(typeof(FishMovement))]
public class FishLightReaction : MonoBehaviour
{
    public enum ReactionMode { Flee, Attract }

    [Header("Реакция на свет")]
    public ReactionMode mode = ReactionMode.Flee;
    [Tooltip("Множитель к крейсерской скорости во время реакции на свет.")]
    public float reactionSpeedMultiplier = 1.6f;
    [Tooltip("Сколько секунд рыба ещё реагирует после того, как свет ушёл — чтобы не дёргалась на границе луча.")]
    public float releaseDelay = 0.3f;

    [Header("Flee")]
    [Tooltip("На какое расстояние рыба старается отплыть от источника света.")]
    public float fleeDistance = 3f;

    [Header("Attract")]
    [Tooltip("На каком расстоянии от фонарика рыба останавливается, не заплывая прямо в луч.")]
    public float keepDistance = 1f;
    [Tooltip("Разброс дистанции подхода: каждой рыбе достаётся своя точка на кольце вокруг " +
             "фонарика в диапазоне [keepDistance .. keepDistance + attractSpread]. " +
             "Не даёт всем привлечённым рыбам слипнуться в одну точку у луча.")]
    public float attractSpread = 2f;

    /// <summary>true, пока рыба реагирует на свет (освещена или ещё не истёк releaseDelay).</summary>
    public bool IsReacting { get; private set; }

    private FishMovement movement;
    private Flashlight flashlight;
    private float sinceLastLit;

    // персональная точка на кольце вокруг фонарика (для режима Attract)
    private Vector2 attractDir;
    private float attractRing;

    void Awake()
    {
        movement = GetComponent<FishMovement>();

        float ang = Random.value * Mathf.PI * 2f;
        attractDir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        attractRing = keepDistance + Random.value * Mathf.Max(0f, attractSpread);
    }

    void Start()
    {
        AcquireFlashlight();
        sinceLastLit = releaseDelay;
    }

    void Update()
    {
        if (flashlight == null)
        {
            AcquireFlashlight();
            if (flashlight == null)
                return;
        }

        Vector2 selfPos = transform.position;
        bool lit = flashlight.IsPositionLit(selfPos);

        sinceLastLit = lit ? 0f : sinceLastLit + Time.deltaTime;
        IsReacting = sinceLastLit < releaseDelay;

        if (!IsReacting)
        {
            movement.ClearExternalControl();
            return;
        }

        Vector2 lightPos = flashlight.Position;
        Vector2 target = mode == ReactionMode.Flee
            ? ComputeFleeTarget(selfPos, lightPos)
            : ComputeAttractTarget(selfPos, lightPos);

        movement.SetChaseTarget(target, reactionSpeedMultiplier);
    }

    private Vector2 ComputeFleeTarget(Vector2 selfPos, Vector2 lightPos)
    {
        Vector2 away = selfPos - lightPos;
        if (away.sqrMagnitude < 0.0001f)
            away = Random.insideUnitCircle;

        return selfPos + away.normalized * fleeDistance;
    }

    private Vector2 ComputeAttractTarget(Vector2 selfPos, Vector2 lightPos)
    {
        // у каждой рыбы своя точка на кольце вокруг фонарика — рыбы собираются
        // облаком, а не одной кучей в ближайшей к лучу точке
        Vector2 anchor = lightPos + attractDir * attractRing;
        if (Vector2.Distance(selfPos, anchor) <= 0.15f)
            return selfPos;

        return anchor;
    }

    private void AcquireFlashlight()
    {
        flashlight = FindFirstObjectByType<Flashlight>();
    }

    void OnDisable()
    {
        if (movement != null)
            movement.ClearExternalControl();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = mode == ReactionMode.Flee ? new Color(0f, 0.6f, 1f, 0.8f) : new Color(1f, 0.2f, 0.7f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, mode == ReactionMode.Flee ? fleeDistance : keepDistance);
    }
}

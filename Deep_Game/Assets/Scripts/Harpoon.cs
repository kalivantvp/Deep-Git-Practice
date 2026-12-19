using System;
using UnityEngine;

/// <summary>
/// Снаряд-гарпун. Летит от лодки в заданном направлении до maxDistance,
/// потом возвращается. Если по пути коснулся рыбы — тащит её обратно.
/// Создаётся и настраивается из HarpoonGun через Launch().
/// </summary>
[RequireComponent(typeof(LineRenderer))]
public class Harpoon : MonoBehaviour
{
    [Tooltip("Радиус наконечника для проверки попадания. Чуть больше спрайта — прощает неточный прицел.")]
    public float tipRadius = 0.22f;
    [Tooltip("По каким слоям ищем рыбу. По умолчанию — все слои.")]
    public LayerMask hitMask = ~0;

    private enum State { Extending, Retracting }
    private State state;

    /// <summary>Чем закончился заход гарпуна — передаётся в колбэк по возвращении.</summary>
    public enum Outcome
    {
        /// <summary>Вернулся пустым — не задел рыбу.</summary>
        ReturnedEmpty,
        /// <summary>Рыба поймана и притащена к лодке.</summary>
        Caught,
        /// <summary>Силы примерно равны, но не повезло — сорвалась.</summary>
        BrokeFree,
        /// <summary>Рыба заметно сильнее гарпуна — поймать невозможно.</summary>
        TooStrong
    }

    // --- модель «схватки»: шанс удержать рыбу по отношению сил гарпуна и рыбы ---
    // ratio = сила гарпуна / сила рыбы.
    //   ratio >= 1                  — рыба поймана гарантированно;
    //   CatchWall < ratio < 1       — схватка: шанс плавно растёт от CatchMinChance до 1
    //                                 (не повезло — «сорвалась», можно пробовать ещё);
    //   ratio <= CatchWall          — рыба заметно сильнее, поймать нельзя («слишком сильная»).
    // Даёт: со старта ловится заметно чаще, но у части рыб уходит несколько попыток,
    // а совсем сильные всё равно требуют прокачки гарпуна.
    private const float CatchWall = 0.45f;
    private const float CatchMinChance = 0.05f;
    private const float CatchCurveEase = 1.6f;

    private static float CatchChance(float ratio)
    {
        if (ratio >= 1f) return 1f;
        if (ratio <= CatchWall) return 0f;
        float t = (ratio - CatchWall) / (1f - CatchWall);
        return CatchMinChance + (1f - CatchMinChance) * Mathf.Pow(t, CatchCurveEase);
    }

    private Transform origin;
    private Vector2 dir;
    private float maxDistance;
    private float speed;
    private float retractSpeed;
    private float strength;
    private float travelled;
    private Fish caught;
    private Fish contact;        // рыба, которую задели (пойманная или сорвавшаяся)
    private Vector3 contactPoint; // где именно гарпун коснулся рыбы — для всплывающей надписи
    private bool brokeFree;
    private bool tooStrong;
    private Action<Outcome, Fish, Vector3> onFinished;

    private LineRenderer line;
    private static Sprite squareSprite;

    void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.positionCount = 2;
        line.useWorldSpace = true;
        if (line.sharedMaterial == null)
            line.material = new Material(Shader.Find("Sprites/Default"));
        line.textureMode = LineTextureMode.Tile;
        line.startWidth = line.endWidth = 0.06f;
        line.startColor = line.endColor = Color.white;
        line.sortingOrder = 10;

        // наконечник — маленький белый квадрат, чтобы гарпун было видно
        if (GetComponent<SpriteRenderer>() == null)
        {
            var sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = GetSquareSprite();
            sr.sortingOrder = 11;
            transform.localScale = new Vector3(0.25f, 0.12f, 1f);
        }
    }

    /// <param name="strength">Сила гарпуна. Рыбу с большей силой сопротивления (Fish.strength) он не удержит.</param>
    /// <param name="onFinished">Вызывается, когда гарпун вернулся: (чем закончилось, задетая рыба или null, точка касания в мире).</param>
    public void Launch(Transform origin, Vector2 dir, float maxDistance,
                       float speed, float retractSpeed, float strength, Action<Outcome, Fish, Vector3> onFinished)
    {
        this.origin = origin;
        this.dir = dir.normalized;
        this.maxDistance = maxDistance;
        this.speed = speed;
        this.retractSpeed = retractSpeed;
        this.strength = strength;
        this.onFinished = onFinished;

        caught = null;
        contact = null;
        contactPoint = origin != null ? origin.position : transform.position;
        brokeFree = false;
        tooStrong = false;

        state = State.Extending;
        travelled = 0f;
        transform.position = origin.position;
        UpdateVisuals(this.dir);
    }

    void Update()
    {
        if (origin == null)          // лодку уничтожили — просто убираем гарпун
        {
            Destroy(gameObject);
            return;
        }

        if (state == State.Extending)
            Extend();
        else
            Retract();
    }

    private void Extend()
    {
        float step = speed * Time.deltaTime;

        RaycastHit2D hit = Physics2D.CircleCast(transform.position, tipRadius, dir, step, hitMask);
        if (hit.collider != null)
        {
            Fish fish = hit.collider.GetComponentInParent<Fish>();
            if (fish != null && !fish.IsCaught && fish.catchable)
            {
                transform.position = hit.point;
                contact = fish;
                contactPoint = hit.point;

                float ratio = fish.strength > 0.0001f ? strength / fish.strength : 999f;
                float chance = CatchChance(ratio);

                if (chance >= 1f || UnityEngine.Random.value < chance)
                {
                    caught = fish;
                    fish.Catch();
                }
                else if (ratio > CatchWall)
                {
                    brokeFree = true;   // шанс был — не повезло, «сорвалась» (пробуй ещё)
                }
                else
                {
                    tooStrong = true;   // рыба заметно сильнее — «слишком сильная»
                }

                state = State.Retracting;
                return;
            }
            // не рыба (стена и т.п.) — пока просто пролетаем насквозь
        }

        transform.position += (Vector3)(dir * step);
        travelled += step;
        UpdateVisuals(dir);

        if (travelled >= maxDistance)
            state = State.Retracting;
    }

    private void Retract()
    {
        Vector2 toOrigin = (Vector2)origin.position - (Vector2)transform.position;
        float step = retractSpeed * Time.deltaTime;

        if (toOrigin.magnitude <= step)
        {
            Outcome outcome = caught != null ? Outcome.Caught
                            : tooStrong ? Outcome.TooStrong
                            : brokeFree ? Outcome.BrokeFree
                            : Outcome.ReturnedEmpty;
            onFinished?.Invoke(outcome, caught != null ? caught : contact, contactPoint);
            Destroy(gameObject);
            return;
        }

        Vector2 move = toOrigin.normalized;
        transform.position += (Vector3)(move * step);
        if (caught != null)
            caught.transform.position = transform.position;

        UpdateVisuals(move);
    }

    private void UpdateVisuals(Vector2 facing)
    {
        if (facing.sqrMagnitude > 0.0001f)
            transform.right = facing;

        line.SetPosition(0, origin.position);
        line.SetPosition(1, transform.position);
    }

    private static Sprite GetSquareSprite()
    {
        if (squareSprite != null)
            return squareSprite;

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return squareSprite;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, tipRadius);
    }
}

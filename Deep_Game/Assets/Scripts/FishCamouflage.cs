using UnityEngine;

/// <summary>
/// Маскировка: рыба почти не видна и не ловится гарпуном, пока её не осветит фонарик.
/// Каждый кадр проверяет Flashlight.IsPositionLit() и плавно проявляет/прячет спрайт,
/// заодно отключая коллайдер в тени, чтобы гарпун пролетал сквозь неё.
/// Вешать вручную только на маскирующиеся виды.
/// </summary>
public class FishCamouflage : MonoBehaviour
{
    [Header("Маскировка")]
    [Tooltip("Прозрачность спрайта, когда рыба в тени.")]
    [Range(0f, 1f)] public float hiddenAlpha = 0f;
    [Tooltip("Прозрачность спрайта под светом фонарика.")]
    [Range(0f, 1f)] public float visibleAlpha = 1f;
    [Tooltip("Скорость перехода между видимым и скрытым состоянием.")]
    public float fadeSpeed = 6f;
    [Tooltip("Отключать коллайдер в тени, чтобы гарпун не мог поймать рыбу, пока она не освещена.")]
    public bool disableColliderWhenHidden = true;

    /// <summary>true, если рыба сейчас освещена фонариком.</summary>
    public bool IsRevealed { get; private set; }

    private SpriteRenderer sr;
    private Collider2D col;
    private Flashlight flashlight;
    private float currentAlpha;

    void Start()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        AcquireFlashlight();

        currentAlpha = hiddenAlpha;
        ApplyAlpha();
    }

    void Update()
    {
        if (flashlight == null)
        {
            AcquireFlashlight();
            if (flashlight == null)
                return;
        }

        IsRevealed = flashlight.IsPositionLit(transform.position);

        float target = IsRevealed ? visibleAlpha : hiddenAlpha;
        currentAlpha = Mathf.MoveTowards(currentAlpha, target, fadeSpeed * Time.deltaTime);
        ApplyAlpha();

        if (col != null && disableColliderWhenHidden)
            col.enabled = IsRevealed;
    }

    private void ApplyAlpha()
    {
        if (sr == null)
            return;

        Color c = sr.color;
        c.a = currentAlpha;
        sr.color = c;
    }

    private void AcquireFlashlight()
    {
        flashlight = FindFirstObjectByType<Flashlight>();
    }
}

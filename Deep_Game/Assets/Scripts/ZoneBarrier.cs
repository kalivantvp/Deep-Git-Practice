using System.Collections;
using UnityEngine;

/// <summary>
/// Барьер между двумя зонами. Пока закрыт — физически блокирует лодку (сплошной Collider2D)
/// и виден на сцене как процедурное "энергетическое поле" (генерируется в рантайме, без
/// правки спрайтов в сцене). Открытие пока делается только вручную через Open()/SetOpen() —
/// вызывается системой прокачки лодки (ZoneManager), когда игрок выполнит нужное условие.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ZoneBarrier : MonoBehaviour
{
    [Tooltip("Открыт ли барьер на старте. Пока нет прокачки — всегда false: все барьеры закрыты изначально.")]
    public bool startsOpen = false;

    [Tooltip("Что скрывать/показывать вместе с барьером. Если пусто — берётся SpriteRenderer с этого объекта.")]
    public SpriteRenderer visual;

    [Tooltip("Полностью скрыть визуал (поле + свечение) — коллайдер продолжает блокировать проход как обычно. " +
             "Для постоянного \"невидимого потолка\" (Zone_1), который никогда не открывается прокачкой.")]
    public bool hideVisual = false;

    [Header("Звук")]
    [Tooltip("Звук исчезновения барьера при открытии. Если не назначить вручную — подхватится автоматически из Resources/Audio/BarrierOpen.")]
    public AudioClip openSound;
    [Range(0f, 1f)]
    public float openVolume = 1f;

    /// <summary>true, если барьер сейчас открыт и не блокирует проход.</summary>
    public bool IsOpen { get; private set; }

    private const float GlowBaseScaleY = 2.4f;
    private const float OpenEffectDuration = 0.4f;

    private static Sprite fieldSprite;
    private static Sprite glowSprite;

    private Collider2D col;
    private AudioSource audioSource;
    private SpriteRenderer glow;
    private Coroutine openEffectRoutine;
    private bool transitioning;
    private bool hasInitialized;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        if (visual == null)
            visual = GetComponent<SpriteRenderer>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;

        if (openSound == null)
            openSound = Resources.Load<AudioClip>("Audio/BarrierOpen");

        if (hideVisual)
        {
            // Коллайдер остаётся как есть — только гасим рендер и дальше считаем, что визуала нет,
            // чтобы SetOpen/IdlePulse/PlayOpenEffect его больше не трогали и не включили обратно.
            if (visual != null)
                visual.enabled = false;
            visual = null;
        }
        else
        {
            SetupVisual();
        }

        SetOpen(startsOpen);
        hasInitialized = true;

        StartCoroutine(IdlePulse());
    }

    /// <summary>Открыть барьер. Будет вызываться системой прокачки, когда условие открытия зоны выполнено.</summary>
    public void Open() => SetOpen(true);

    /// <summary>Закрыть барьер обратно.</summary>
    public void Close() => SetOpen(false);

    // Пока нет системы прокачки, которая по-настоящему открывает барьеры — правым кликом
    // по компоненту в инспекторе (во время Play) можно вызвать это вручную, чтобы проверить
    // звук/анимацию открытия, не дожидаясь готовой прогрессии.
    [ContextMenu("Открыть (тест)")]
    private void DebugOpen() => Open();

    [ContextMenu("Закрыть (тест)")]
    private void DebugClose() => Close();

    public void SetOpen(bool open)
    {
        bool wasOpen = IsOpen;
        IsOpen = open;
        col.enabled = !open;

        bool realOpenTransition = hasInitialized && open && !wasOpen;

        if (openEffectRoutine != null)
        {
            StopCoroutine(openEffectRoutine);
            openEffectRoutine = null;
            transitioning = false;
        }

        if (realOpenTransition)
        {
            openEffectRoutine = StartCoroutine(PlayOpenEffect());
        }
        else
        {
            if (visual != null)
            {
                visual.enabled = !open;
                visual.color = Color.white;
            }
            if (glow != null)
            {
                glow.enabled = !open;
                glow.transform.localScale = new Vector3(1f, GlowBaseScaleY, 1f);
            }
        }

        // Звук исчезновения — только при реальном переходе закрыт -> открыт,
        // и не при начальной инициализации в Awake().
        if (hasInitialized && open && !wasOpen && audioSource != null && openSound != null)
            audioSource.PlayOneShot(openSound, openVolume);
    }

    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (c == null)
            return;

        Gizmos.color = IsOpen ? new Color(0.3f, 0.9f, 0.3f, 0.6f) : new Color(0.9f, 0.3f, 0.3f, 0.6f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }

    // ---------------------------------------------------------------- визуал

    private void SetupVisual()
    {
        if (visual == null)
            return;

        visual.sprite = FieldSprite;
        visual.color = Color.white;

        if (glow == null)
        {
            var go = new GameObject("BarrierGlow");
            go.transform.SetParent(visual.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(1f, GlowBaseScaleY, 1f);

            glow = go.AddComponent<SpriteRenderer>();
            glow.sprite = GlowSprite;
            glow.color = UITheme.Cyan;
            glow.sortingLayerID = visual.sortingLayerID;
            glow.sortingOrder = visual.sortingOrder - 1;
        }
    }

    /// <summary>Медленное "дыхание" поля, пока барьер закрыт — не мёртвая плоская стена, а живое поле.</summary>
    private IEnumerator IdlePulse()
    {
        while (true)
        {
            if (!transitioning && !IsOpen)
            {
                float k = (Mathf.Sin(Time.unscaledTime * 1.6f) + 1f) * 0.5f;

                if (visual != null)
                {
                    float b = Mathf.Lerp(0.82f, 1f, k);
                    visual.color = new Color(b, b, b, 1f);
                }
                if (glow != null)
                {
                    var c = UITheme.Cyan;
                    c.a = Mathf.Lerp(0.28f, 0.55f, k);
                    glow.color = c;
                }
            }
            yield return null;
        }
    }

    /// <summary>Яркая вспышка и растворение поля при открытии — вместо мгновенного исчезновения.</summary>
    private IEnumerator PlayOpenEffect()
    {
        transitioning = true;

        if (visual != null)
            visual.enabled = true;
        if (glow != null)
            glow.enabled = true;

        float t = 0f;
        while (t < OpenEffectDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / OpenEffectDuration);
            float fade = 1f - k;

            if (visual != null)
            {
                float b = Mathf.Lerp(2f, 0.8f, k);
                visual.color = new Color(b, b, b, fade);
            }
            if (glow != null)
            {
                var c = UITheme.Cyan;
                c.a = Mathf.Lerp(0.9f, 0f, k);
                glow.color = c;
                glow.transform.localScale = new Vector3(1f, Mathf.Lerp(GlowBaseScaleY, GlowBaseScaleY * 1.6f, k), 1f);
            }
            yield return null;
        }

        if (visual != null)
            visual.enabled = false;
        if (glow != null)
            glow.enabled = false;

        transitioning = false;
        openEffectRoutine = null;
    }

    // ---------------------------------------------------------------- процедурные спрайты
    //
    // Квадратные текстуры 128x128 при PPU=128 дают базовый спрайт ровно 1x1 мировая единица —
    // как и у исходного Unity Square, чтобы существующее растягивание через localScale в сцене
    // (например 62x2) продолжало работать без изменений. Узор зависит только от Y (высоты
    // барьера), потому что по X барьеры растянуты в десятки раз — любой узор, зависящий от X,
    // размазался бы до полос-артефактов.

    private static Sprite FieldSprite => fieldSprite != null ? fieldSprite : (fieldSprite = BuildFieldSprite());
    private static Sprite GlowSprite => glowSprite != null ? glowSprite : (glowSprite = BuildGlowSprite());

    private static Sprite BuildFieldSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color core = new Color(0.10f, 0.32f, 0.42f, 0.93f);
        Color rim = new Color(0.55f, 0.92f, 1f, 0.95f);
        Color vein = new Color(0.95f, 0.80f, 0.45f, 0.6f);
        float[] veinPositions = { 0.28f, 0.5f, 0.72f };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float t = y / (float)(size - 1);
            float edge = Mathf.Min(t, 1f - t) * 2f;
            float fadeIn = Mathf.Clamp01(edge / 0.12f);
            float rimGlow = 1f - Mathf.Clamp01(edge / 0.22f);

            Color c = Color.Lerp(core, rim, rimGlow);
            c.a *= fadeIn;

            for (int i = 0; i < veinPositions.Length; i++)
            {
                float d = Mathf.Abs(t - veinPositions[i]);
                float k = Mathf.Clamp01(1f - d / 0.035f);
                c = Color.Lerp(c, vein, k * vein.a * fadeIn);
            }

            Color32 c32 = c;
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = c32;
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size,
            0, SpriteMeshType.FullRect, Vector4.zero);
        sprite.name = "ZoneBarrier_Field";
        return sprite;
    }

    private static Sprite BuildGlowSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float t = y / (float)(size - 1);
            float d = Mathf.Abs(t - 0.5f) * 2f;
            float alpha = Mathf.Clamp01(Mathf.Pow(1f - d, 2f));

            Color32 c32 = new Color(1f, 1f, 1f, alpha);
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = c32;
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size,
            0, SpriteMeshType.FullRect, Vector4.zero);
        sprite.name = "ZoneBarrier_Glow";
        return sprite;
    }
}

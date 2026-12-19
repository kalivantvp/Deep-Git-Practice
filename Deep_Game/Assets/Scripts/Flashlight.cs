using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Фонарик на лодке. Кнопка E — вкл/выкл, с плавным разгоранием.
/// Работает через URP 2D Light2D (Point). Если свет не назначен — создаётся дочерним объектом.
/// Темнота вокруг делается низкой интенсивностью "Global Light 2D" в сцене.
/// </summary>
public class Flashlight : MonoBehaviour
{
    [Header("Ссылки")]
    [Tooltip("Light2D фонарика. Если пусто — создаётся автоматически как дочерний объект.")]
    public Light2D lightSource;

    [Header("Свет")]
    public float radius = 5f;
    public float intensity = 1f;
    public Color color = new Color(1f, 0.96f, 0.8f);
    [Range(0f, 360f)]
    [Tooltip("360 = светит во все стороны вокруг лодки. Меньше — конус (тогда есть смысл в Aim At Mouse).")]
    public float coneAngle = 360f;
    [Tooltip("Направлять конус на курсор мыши (только когда coneAngle < 360).")]
    public bool aimAtMouse = false;

    [Header("Поведение")]
    [Tooltip("Включён ли фонарик на старте.")]
    public bool startOn = false;
    [Tooltip("Скорость плавного вкл/выкл. Больше = резче.")]
    public float fadeSpeed = 8f;

    [Header("Звук")]
    [Tooltip("Щелчок при включении/выключении фонарика. Если не назначить вручную — подхватится автоматически из Resources/Audio/FlashlightClick.")]
    public AudioClip toggleSound;
    [Range(0f, 1f)]
    public float toggleVolume = 1f;

    public bool IsOn { get; private set; }

    private Camera cam;
    private AudioSource audioSource;

    void Awake()
    {
        cam = Camera.main;

        if (lightSource == null)
        {
            var go = new GameObject("Flashlight Light2D");
            go.transform.SetParent(transform, false);
            lightSource = go.AddComponent<Light2D>();
            lightSource.lightType = Light2D.LightType.Point;
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;

        if (toggleSound == null)
            toggleSound = Resources.Load<AudioClip>("Audio/FlashlightClick");

        ApplyStaticSettings();

        IsOn = startOn;
        lightSource.intensity = IsOn ? intensity : 0f;
        lightSource.enabled = IsOn;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame)
            Toggle();

        if (aimAtMouse && coneAngle < 359f)
            AimAtMouse();

        FadeStep();
    }

    public void Toggle() => SetOn(!IsOn);

    public void SetOn(bool value)
    {
        if (value == IsOn)
            return;

        IsOn = value;
        if (IsOn)
            lightSource.enabled = true;      // гасим уже после плавного затухания

        if (audioSource != null && toggleSound != null)
            audioSource.PlayOneShot(toggleSound, toggleVolume);
    }

    private void FadeStep()
    {
        float target = IsOn ? intensity : 0f;
        lightSource.intensity = Mathf.MoveTowards(lightSource.intensity, target, fadeSpeed * Time.deltaTime);

        if (!IsOn && lightSource.enabled && Mathf.Approximately(lightSource.intensity, 0f))
            lightSource.enabled = false;      // выключенный свет не должен нагружать рендер
    }

    private void AimAtMouse()
    {
        if (cam == null)
            cam = Camera.main;

        Vector2 screen = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        Vector3 world = cam.ScreenToWorldPoint(
            new Vector3(screen.x, screen.y, Mathf.Abs(cam.transform.position.z)));

        Vector2 dir = (Vector2)world - (Vector2)lightSource.transform.position;
        if (dir.sqrMagnitude > 0.0001f)
            lightSource.transform.right = dir;   // конус Light2D идёт вдоль локальной оси X
    }

    /// <summary>Мировая позиция источника света (для расчётов в других скриптах).</summary>
    public Vector2 Position => lightSource != null ? (Vector2)lightSource.transform.position : (Vector2)transform.position;

    /// <summary>
    /// Освещена ли точка фонариком: свет включён, точка в радиусе и (если конус не круговой) внутри конуса.
    /// Использует уже сглаженную intensity — во время разгорания/затухания свет "недоделан".
    /// </summary>
    public bool IsPositionLit(Vector2 worldPos)
    {
        if (!IsOn || lightSource == null || lightSource.intensity <= 0.01f)
            return false;

        Vector2 toPoint = worldPos - Position;
        float dist = toPoint.magnitude;
        if (dist > radius)
            return false;

        if (coneAngle < 359f && dist > 0.0001f)
        {
            float angle = Vector2.Angle(lightSource.transform.right, toPoint);
            if (angle > coneAngle * 0.5f)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Пере-применить radius/intensity/color/coneAngle к Light2D.
    /// Зовёт система прокачки после того, как увеличила radius («свет светит дальше»).
    /// </summary>
    public void RefreshLightSettings() => ApplyStaticSettings();

    private void ApplyStaticSettings()
    {
        if (lightSource == null)
            return;

        lightSource.color = color;
        lightSource.pointLightOuterRadius = radius;
        lightSource.pointLightInnerRadius = radius * 0.35f;
        lightSource.pointLightOuterAngle = coneAngle;
        lightSource.pointLightInnerAngle = Mathf.Max(0f, coneAngle - 20f);
    }

    void OnValidate()
    {
        ApplyStaticSettings();
    }
}

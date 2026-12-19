using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Полноэкранное меню игры плюс экран смерти с перезапуском сцены.
///
/// Состояния:
///  • Главное меню — показывается при первом запуске (игра на паузе). «Играть» / «Выход».
///  • Пауза — по Esc во время игры. «Продолжить» / «Начать заново» / «Выход».
///  • Смерть — по событию PlayerHealth.OnDied. Показывает «ВЫ ПОГИБЛИ» (с красным свечением и
///    лёгкой пульсацией), полоску обратного отсчёта и сам перезапускает сцену через restartDelay
///    секунд, либо сразу по кнопке.
///
/// UI целиком строится в рантайме на uGUI — как UpgradeShopUI / Notice / MissionSystem, —
/// поэтому отдельная разметка в сцене не нужна. Компонент сам создаётся при загрузке сцены,
/// если его там нет. Между перезагрузками сцены намерение («открыть меню» или «сразу играть»)
/// переносится статическим полем. Оформление — единая тема UITheme (скруглённые панели,
/// виньетка, поп-анимации на unscaled-времени, поэтому всё видно и на паузе).
/// </summary>
[DisallowMultipleComponent]
public class GameMenu : MonoBehaviour
{
    [Header("Перезапуск при смерти")]
    [Tooltip("Через сколько секунд после смерти сцена перезапускается сама. 0 — только по кнопке.")]
    [Min(0f)] public float restartDelay = 4f;

    [Header("Тексты главного меню")]
    public string gameTitle = "🌊 БЕЗДНА";
    public string tagline = "Погружайся. Лови. Выживай.";
    public string versionLabel = "прототип v0.3";

    // переживает SceneManager.LoadScene: true — после загрузки показать главное меню
    private static bool openMenuOnLoad = true;

    private enum Screen { None, Main, Pause, Death }
    private Screen screen = Screen.None;

    private Canvas canvas;
    private GameObject backdrop;
    private Image vignetteImg;
    private GameObject window;
    private GameObject titleRow;
    private GameObject deathGlow;
    private Image titleGlowImg;
    private GameObject buttonBox;
    private GameObject progressBg;
    private Image progressFillImg;
    private Text titleLabel, bodyLabel, hintLabel;
    private readonly List<GameObject> spawnedButtons = new List<GameObject>();
    private Font font;

    private RectTransform bubblesLayer;
    private RectTransform[] bubbleRects;
    private float[] bubbleSpeeds;

    private Color vignetteBaseColor;

    private PlayerHealth health;
    private float deathTimer;
    private bool restarting;
    private Coroutine pulseRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GameMenu>() == null)
            new GameObject("GameMenu").AddComponent<GameMenu>();
    }

    void Awake()
    {
        EnsureEventSystem();
        BuildUI();
        ShowScreen(Screen.None);
    }

    void Start()
    {
        AcquireHealth();

        if (openMenuOnLoad)
            ShowScreen(Screen.Main);
        else
            ResumeGameplay();   // перезапуск «сразу в игру» — снять паузу, спрятать окно
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= HandleDeath;
        if (screen != Screen.None) Time.timeScale = 1f;   // не оставляем игру на паузе
    }

    void Update()
    {
        if (health == null) AcquireHealth();

        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (screen == Screen.None) ShowScreen(Screen.Pause);
            else if (screen == Screen.Pause) ResumeGameplay();
        }

        if (screen == Screen.Death && !restarting && restartDelay > 0f)
        {
            deathTimer -= Time.unscaledDeltaTime;
            int left = Mathf.Max(0, Mathf.CeilToInt(deathTimer));
            bodyLabel.text = $"Лодка не вернулась на поверхность.\nПерезапуск через {left}…";

            if (progressFillImg != null)
            {
                float frac = Mathf.Clamp01(deathTimer / restartDelay);
                progressFillImg.fillAmount = frac;
                progressFillImg.color = Color.Lerp(UITheme.Danger, UITheme.Accent, frac);
            }

            if (deathTimer <= 0f)
                Restart(toMenu: false);
        }

        if (screen != Screen.None)
        {
            AnimateBubbles();
            AnimateVignette();
        }
    }

    private void AnimateVignette()
    {
        if (vignetteImg == null) return;
        float k = (Mathf.Sin(Time.unscaledTime * 0.8f) + 1f) * 0.5f;
        var c = vignetteBaseColor;
        c.a = Mathf.Clamp01(c.a * Mathf.Lerp(0.85f, 1.15f, k));
        vignetteImg.color = c;
    }

    private void AnimateBubbles()
    {
        if (bubbleRects == null || bubblesLayer == null) return;

        float h = bubblesLayer.rect.height;
        if (h <= 0f) return;

        for (int i = 0; i < bubbleRects.Length; i++)
        {
            var rt = bubbleRects[i];
            if (rt == null) continue;

            var pos = rt.anchoredPosition;
            pos.y += bubbleSpeeds[i] * Time.unscaledDeltaTime;
            if (pos.y > h * 0.5f)
                pos.y -= h;
            rt.anchoredPosition = pos;
        }
    }

    private void AcquireHealth()
    {
        if (health != null) return;

        health = FindFirstObjectByType<PlayerHealth>();
        if (health != null)
        {
            health.OnDied -= HandleDeath;
            health.OnDied += HandleDeath;
        }
    }

    private void HandleDeath()
    {
        if (screen == Screen.Death) return;
        deathTimer = restartDelay;
        ShowScreen(Screen.Death);
    }

    // ---------------------------------------------------------------- переходы

    private void ResumeGameplay()
    {
        openMenuOnLoad = false;
        Time.timeScale = 1f;
        ShowScreen(Screen.None);
    }

    private void Restart(bool toMenu)
    {
        if (restarting) return;
        restarting = true;
        openMenuOnLoad = toMenu;
        Time.timeScale = 1f;   // LoadScene не сбрасывает timeScale — иначе новая сцена «замёрзнет»
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ---------------------------------------------------------------- экраны

    private void ShowScreen(Screen s)
    {
        screen = s;
        bool visible = s != Screen.None;

        backdrop.SetActive(visible);
        window.SetActive(visible);

        if (!visible)
            return;

        Time.timeScale = 0f;
        ClearButtons();

        var back = backdrop.GetComponent<Image>();

        if (pulseRoutine != null) { StopCoroutine(pulseRoutine); pulseRoutine = null; }
        titleLabel.rectTransform.localScale = Vector3.one;
        progressBg.SetActive(false);
        StartCoroutine(UITheme.PopIn((RectTransform)window.transform));

        switch (s)
        {
            case Screen.Main:
                back.color = new Color(0.02f, 0.04f, 0.07f, 0.97f);
                vignetteBaseColor = new Color(0.05f, 0.16f, 0.22f, 0.55f);
                titleLabel.text = gameTitle;
                titleLabel.color = UITheme.TextPrimary;
                bodyLabel.text = tagline;
                SetTitleGlow(UITheme.Cyan, 0.30f, 460f);
                pulseRoutine = StartCoroutine(UITheme.Pulse(titleLabel.rectTransform, 0.02f, 1.4f));
                AddButton("ИГРАТЬ", UITheme.Good, () => ResumeGameplay());
                AddButton("ВЫХОД", UITheme.Ghost, QuitGame);
                hintLabel.text = "WASD — движение · ЛКМ/Пробел — гарпун · E — фонарь · Tab — улучшения · Q — энциклопедия · Esc — пауза";
                break;

            case Screen.Pause:
                back.color = new Color(0.02f, 0.04f, 0.07f, 0.70f);
                vignetteBaseColor = new Color(0.05f, 0.16f, 0.22f, 0.40f);
                titleLabel.text = "ПАУЗА";
                titleLabel.color = UITheme.TextPrimary;
                bodyLabel.text = "";
                SetTitleGlow(UITheme.Cyan, 0.22f, 420f);
                pulseRoutine = StartCoroutine(UITheme.Pulse(titleLabel.rectTransform, 0.015f, 1.4f));
                AddButton("ПРОДОЛЖИТЬ", UITheme.Good, () => ResumeGameplay());
                AddButton("НАЧАТЬ ЗАНОВО", UITheme.Ghost, () => Restart(toMenu: false));
                AddButton("ВЫХОД", UITheme.Ghost, QuitGame);
                hintLabel.text = "Esc — вернуться в игру";
                break;

            case Screen.Death:
                back.color = new Color(0.06f, 0.015f, 0.02f, 0.93f);
                vignetteBaseColor = new Color(0.45f, 0.03f, 0.03f, 0.62f);
                titleLabel.text = "💀 ВЫ ПОГИБЛИ";
                titleLabel.color = new Color(0.95f, 0.36f, 0.32f);
                bodyLabel.text = "Лодка не вернулась на поверхность.";
                SetTitleGlow(new Color(0.85f, 0.16f, 0.12f), 0.40f, 420f);
                progressBg.SetActive(restartDelay > 0f);
                if (progressFillImg != null)
                {
                    progressFillImg.fillAmount = 1f;
                    progressFillImg.color = UITheme.Accent;
                }
                pulseRoutine = StartCoroutine(UITheme.Pulse(titleLabel.rectTransform, 0.045f, 2.4f));
                AddButton("НАЧАТЬ ЗАНОВО", UITheme.Good, () => Restart(toMenu: false));
                AddButton("ВЫЙТИ В МЕНЮ", UITheme.Ghost, () => Restart(toMenu: true));
                hintLabel.text = "";
                break;
        }

        vignetteImg.color = vignetteBaseColor;
        StartCoroutine(StaggerButtonsIn());
    }

    /// <summary>Свечение под заголовком — на каждом экране свой цвет/размер (тревожный красный на смерти, спокойный бирюзовый иначе).</summary>
    private void SetTitleGlow(Color color, float alpha, float size)
    {
        deathGlow.SetActive(true);
        color.a = alpha;
        titleGlowImg.color = color;
        ((RectTransform)deathGlow.transform).sizeDelta = new Vector2(size, size);
    }

    /// <summary>Кнопки не выскакивают все разом, а появляются по очереди — чуть живее, чем мгновенный layout.</summary>
    private IEnumerator StaggerButtonsIn()
    {
        var buttons = new List<GameObject>(spawnedButtons);
        foreach (var b in buttons)
            if (b != null) ((RectTransform)b.transform).localScale = Vector3.zero;

        foreach (var b in buttons)
        {
            if (b != null)
                StartCoroutine(UITheme.PopIn((RectTransform)b.transform));
            yield return new WaitForSecondsRealtime(0.06f);
        }
    }

    // ---------------------------------------------------------------- построение UI

    private void BuildUI()
    {
        font = UITheme.Font;

        var canvasGo = new GameObject("GameMenuCanvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;   // выше Notice(200) / Mission(150) / Shop(100)
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // затемнение на весь экран — заодно перехватывает клики мимо кнопок
        backdrop = new GameObject("Backdrop", typeof(RectTransform));
        backdrop.transform.SetParent(canvasGo.transform, false);
        FullScreen((RectTransform)backdrop.transform);
        backdrop.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.08f, 0.98f);

        // мягкая радиальная виньетка поверх заливки — цвет и интенсивность меняются по экрану
        var vignetteGo = new GameObject("Vignette", typeof(RectTransform));
        vignetteGo.transform.SetParent(backdrop.transform, false);
        FullScreen((RectTransform)vignetteGo.transform);
        vignetteImg = vignetteGo.AddComponent<Image>();
        vignetteImg.sprite = UITheme.Vignette;
        vignetteImg.raycastTarget = false;

        // медленно дрейфующие пузырьки за карточкой — та же атмосфера, что и в UnderwaterBackground
        BuildBubbles(backdrop.transform);

        // центральная карточка с заголовком и кнопками — скруглённая панель темы
        window = new GameObject("Window", typeof(RectTransform));
        window.transform.SetParent(canvasGo.transform, false);
        var wrt = (RectTransform)window.transform;
        wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f);
        wrt.sizeDelta = new Vector2(760f, 0f);

        var windowImg = window.AddComponent<Image>();
        windowImg.sprite = UITheme.PanelSprite;
        windowImg.type = Image.Type.Sliced;
        windowImg.color = UITheme.PanelDark;

        // декоративные золотые уголки-скобки по краям окна — не участвуют в VerticalLayoutGroup ниже
        BuildCornerAccents(window.transform);

        var wv = window.AddComponent<VerticalLayoutGroup>();
        wv.childAlignment = TextAnchor.MiddleCenter;
        wv.spacing = 18f;
        wv.padding = new RectOffset(32, 32, 30, 30);
        wv.childControlWidth = wv.childControlHeight = true;
        wv.childForceExpandWidth = true;
        wv.childForceExpandHeight = false;
        window.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // строка заголовка: под текстом лежит свечение — цвет и размер задаёт SetTitleGlow() под каждый экран
        titleRow = new GameObject("TitleRow", typeof(RectTransform));
        titleRow.transform.SetParent(window.transform, false);
        FixedHeight(titleRow, 100f);

        deathGlow = new GameObject("Glow", typeof(RectTransform));
        deathGlow.transform.SetParent(titleRow.transform, false);
        var glowImg = deathGlow.AddComponent<Image>();
        glowImg.sprite = UITheme.Dot;
        glowImg.color = new Color(0.85f, 0.16f, 0.12f, 0.4f);
        glowImg.raycastTarget = false;
        var grt = (RectTransform)deathGlow.transform;
        grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f);
        grt.sizeDelta = new Vector2(420f, 420f);
        deathGlow.SetActive(false);

        titleGlowImg = glowImg;

        titleLabel = NewText(titleRow.transform, "Title", "", 78, TextAnchor.MiddleCenter);
        titleLabel.fontStyle = FontStyle.Bold;
        FullScreen(titleLabel.rectTransform);

        // акцентная линия под заголовком
        var rule = new GameObject("Rule", typeof(RectTransform));
        rule.transform.SetParent(window.transform, false);
        rule.AddComponent<Image>().color = new Color(UITheme.Accent.r, UITheme.Accent.g, UITheme.Accent.b, 0.9f);
        var rle = rule.AddComponent<LayoutElement>();
        rle.minHeight = rle.preferredHeight = 3f;
        rle.preferredWidth = 240f;

        bodyLabel = NewText(window.transform, "Body", "", 26, TextAnchor.MiddleCenter);
        bodyLabel.color = UITheme.TextMuted;
        FixedHeight(bodyLabel.gameObject, 80f);

        // полоска обратного отсчёта — видна только на экране смерти
        progressBg = new GameObject("ProgressBg", typeof(RectTransform));
        progressBg.transform.SetParent(window.transform, false);
        var pbImg = progressBg.AddComponent<Image>();
        pbImg.sprite = UITheme.ButtonSprite;
        pbImg.type = Image.Type.Sliced;
        pbImg.color = new Color(1f, 1f, 1f, 0.12f);
        pbImg.raycastTarget = false;
        var pble = progressBg.AddComponent<LayoutElement>();
        pble.minHeight = pble.preferredHeight = 10f;

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.transform.SetParent(progressBg.transform, false);
        progressFillImg = fillGo.AddComponent<Image>();
        // без спрайта — сплошной прямоугольник: Filled-заливка искажает скруглённые углы
        // ButtonSprite при растяжении в тонкую полоску (Sliced с Filled не сочетаются).
        progressFillImg.type = Image.Type.Filled;
        progressFillImg.fillMethod = Image.FillMethod.Horizontal;
        progressFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        progressFillImg.color = UITheme.Accent;
        progressFillImg.raycastTarget = false;
        FullScreen((RectTransform)fillGo.transform);
        progressBg.SetActive(false);

        buttonBox = new GameObject("Buttons", typeof(RectTransform));
        buttonBox.transform.SetParent(window.transform, false);
        var bv = buttonBox.AddComponent<VerticalLayoutGroup>();
        bv.childAlignment = TextAnchor.MiddleCenter;
        bv.spacing = 14f;
        bv.childControlWidth = bv.childControlHeight = true;
        bv.childForceExpandWidth = false;
        bv.childForceExpandHeight = false;
        buttonBox.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        hintLabel = NewText(window.transform, "Hint", "", 18, TextAnchor.MiddleCenter);
        hintLabel.color = new Color(1f, 1f, 1f, 0.4f);
        FixedHeight(hintLabel.gameObject, 30f);

        var ver = NewText(canvasGo.transform, "Version", versionLabel, 16, TextAnchor.LowerRight);
        ver.color = new Color(1f, 1f, 1f, 0.25f);
        var vrt = ver.rectTransform;
        vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(1f, 0f);
        vrt.anchoredPosition = new Vector2(-20f, 16f);
        vrt.sizeDelta = new Vector2(320f, 26f);
    }

    /// <summary>Золотые уголки-скобки по углам окна — чисто декоративная "HUD"-рамка, вне VerticalLayoutGroup.</summary>
    private void BuildCornerAccents(Transform parent)
    {
        Color tint = new Color(UITheme.Accent.r, UITheme.Accent.g, UITheme.Accent.b, 0.55f);
        Vector2[] corners = { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f) };

        foreach (var corner in corners)
        {
            float sx = corner.x > 0.5f ? -1f : 1f;
            float sy = corner.y > 0.5f ? -1f : 1f;
            var offset = new Vector2(sx * 14f, sy * 14f);

            MakeCornerTick(parent, corner, offset, new Vector2(26f, 3f), tint);
            MakeCornerTick(parent, corner, offset, new Vector2(3f, 26f), tint);
        }
    }

    private static void MakeCornerTick(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject("CornerTick", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        go.AddComponent<LayoutElement>().ignoreLayout = true;

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private void BuildBubbles(Transform parent)
    {
        const int count = 16;

        var layer = new GameObject("Bubbles", typeof(RectTransform));
        layer.transform.SetParent(parent, false);
        bubblesLayer = (RectTransform)layer.transform;
        FullScreen(bubblesLayer);

        bubbleRects = new RectTransform[count];
        bubbleSpeeds = new float[count];

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Bubble", typeof(RectTransform));
            go.transform.SetParent(layer.transform, false);
            var img = go.AddComponent<Image>();
            img.sprite = UITheme.Dot;
            img.color = new Color(0.75f, 0.92f, 1f, Random.Range(0.05f, 0.15f));
            img.raycastTarget = false;

            var rt = (RectTransform)go.transform;
            float size = Random.Range(10f, 32f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchorMin = rt.anchorMax = new Vector2(Random.value, Random.value);
            rt.anchoredPosition = Vector2.zero;

            bubbleRects[i] = rt;
            bubbleSpeeds[i] = Random.Range(12f, 34f);
        }
    }

    private void AddButton(string label, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var btn = UITheme.MakeButton(buttonBox.transform, label, color, onClick);
        var le = btn.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = 440f;
        le.minHeight = le.preferredHeight = 58f;
        spawnedButtons.Add(btn.gameObject);
    }

    private void ClearButtons()
    {
        foreach (var b in spawnedButtons)
            if (b != null) Destroy(b);
        spawnedButtons.Clear();
    }

    // ---------------------------------------------------------------- helpers

    private Text NewText(Transform parent, string name, string text, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        return t;
    }

    private static void FixedHeight(GameObject go, float h)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = h;
    }

    private static RectTransform FullScreen(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (FindFirstObjectByType<EventSystem>() != null) return;

        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }
}

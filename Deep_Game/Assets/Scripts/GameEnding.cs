using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Победное завершение игры. Условия (нужны ОБА):
///  1) все три ветки прокачки (гарпун / броня / фонарь) доведены до максимума;
///  2) игрок физически коснулся самой нижней границы последней (самой глубокой) зоны —
///     невидимая/золотистая полоска "дно", которую этот скрипт сам ставит под последним
///     FishSpawner'ом (у кого самый большой zoneIndex).
///
/// Как только условие 1 выполняется впервые — приходит уведомление-подсказка ("можно
/// попытаться достичь дна"). Если игрок коснётся дна ДО того, как прокачался — ничего не
/// происходит (кроме напоминания тостом). Как только выполнены оба условия — гарпуны
/// отключаются, спавнеры замолкают, по центру экрана всплывает баннер «Вы достигли дна».
///
/// Один экземпляр на игру, создаётся сам при старте сцены (как Notice/MissionSystem).
/// </summary>
public class GameEnding : MonoBehaviour
{
    [Header("Подсказка после полной прокачки")]
    [TextArea]
    public string readyHint = "🏆 Снаряжение прокачано до предела!\nДоплыви до самого дна последней зоны, чтобы завершить путешествие.";
    [Tooltip("Тост, если игрок трогает дно ДО того, как прокачка завершена.")]
    [TextArea]
    public string notReadyHint = "Тут ещё рано — сначала прокачай гарпун, броню и фонарь до предела (Tab).";

    [Header("Баннер финала")]
    public string title = "🏁 ВЫ ДОСТИГЛИ ДНА";
    [TextArea]
    public string subtitle = "Снаряжение прокачано до предела, и ты долетел до самого дна. Спасибо, что играли!";

    [Header("Граница дна (ставится автоматически под последней зоной)")]
    [Tooltip("Толщина полоски-границы, которую нужно коснуться.")]
    public float goalThickness = 2f;
    public Color goalColor = new Color(1f, 0.85f, 0.3f, 0.35f);

    private static GameEnding instance;

    private UpgradeSystem upgrades;
    private BoxCollider2D goalCollider;
    private bool upgradesMaxed;
    private bool ended;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GameEnding>() == null)
            new GameObject("GameEnding").AddComponent<GameEnding>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
    }

    void Start()
    {
        upgrades = FindFirstObjectByType<UpgradeSystem>();
        if (upgrades == null)
        {
            Debug.LogWarning("[GameEnding] UpgradeSystem не найден — победное условие отключено.");
            enabled = false;
            return;
        }

        upgrades.OnChanged += CheckUpgrades;
        BuildBottomGoal();
        CheckUpgrades();   // вдруг прокачка уже максимальна (сохранённый прогресс)
    }

    void OnDestroy()
    {
        if (upgrades != null)
            upgrades.OnChanged -= CheckUpgrades;
        if (instance == this)
            instance = null;
    }

    private void CheckUpgrades()
    {
        if (ended || upgradesMaxed || upgrades == null)
            return;

        foreach (var t in upgrades.Tracks)
            if (!t.IsMaxed)
                return;

        upgradesMaxed = true;
        Notice.Show(readyHint, 6f);

        // вдруг игрок в этот самый момент уже стоит на дне (например, зашёл в магазин
        // прямо там и купил последний уровень) — не заставляем его отплывать и возвращаться
        if (goalCollider != null)
        {
            var player = FindFirstObjectByType<PlayerMovement>();
            if (player != null && goalCollider.bounds.Contains(player.transform.position))
                TriggerEnding();
        }
    }

    /// <summary>Зовётся из GameEndingBottomTrigger, когда что-то коснулось полоски-дна.</summary>
    public void NotifyBottomTouched(Collider2D other)
    {
        if (ended) return;
        if (other.GetComponentInParent<PlayerMovement>() == null)
            return;   // это не игрок (рыба, гарпун и т.п.)

        if (!upgradesMaxed)
        {
            Notice.Show(notReadyHint, 3f);
            return;
        }

        TriggerEnding();
    }

    private void TriggerEnding()
    {
        if (ended) return;
        ended = true;

        Debug.Log("[GameEnding] Дно достигнуто — игра завершена.");

        // Финал: гарпуны больше не стреляют, спавнеры замолкают.
        foreach (var gun in FindObjectsByType<HarpoonGun>(FindObjectsSortMode.None))
            gun.enabled = false;
        foreach (var spawner in FindObjectsByType<FishSpawner>(FindObjectsSortMode.None))
            spawner.enabled = false;

        // Игрок неуязвим — заагрившаяся рядом рыба не должна портить победную концовку.
        var health = FindFirstObjectByType<PlayerHealth>();
        if (health != null)
            health.invincible = true;

        ShowBanner();
    }

    // ---------------------------------------------------------------- граница дна

    private void BuildBottomGoal()
    {
        FishSpawner deepest = null;
        foreach (var sp in FindObjectsByType<FishSpawner>(FindObjectsSortMode.None))
        {
            if (deepest == null
                || sp.zoneIndex > deepest.zoneIndex
                || (sp.zoneIndex == deepest.zoneIndex && sp.transform.position.y < deepest.transform.position.y))
                deepest = sp;
        }

        if (deepest == null)
        {
            Debug.LogWarning("[GameEnding] Не нашёл ни одного FishSpawner — не могу поставить границу дна.");
            return;
        }

        Vector2 center = deepest.transform.position;
        float bottomY = center.y - deepest.areaSize.y * 0.5f;
        float width = Mathf.Max(deepest.areaSize.x, 4f);

        var go = new GameObject("BottomGoal (дно)");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(center.x, bottomY, 0f);
        go.transform.localScale = new Vector3(width, goalThickness, 1f);

        goalCollider = go.AddComponent<BoxCollider2D>();
        goalCollider.isTrigger = true;
        goalCollider.size = Vector2.one;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        sr.color = goalColor;
        sr.sortingOrder = -4;

        var trigger = go.AddComponent<GameEndingBottomTrigger>();
        trigger.owner = this;
    }

    private static Sprite squareSprite;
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

    // ---------------------------------------------------------------- баннер

    private void ShowBanner()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGo = new GameObject("EndingCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;   // поверх всего, включая карточки пойманной рыбы (Notice, 200)
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // затемнение всего экрана
        var dimGo = new GameObject("Dim", typeof(RectTransform));
        dimGo.transform.SetParent(canvasGo.transform, false);
        var dimRt = (RectTransform)dimGo.transform;
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = dimRt.offsetMax = Vector2.zero;
        var dimImg = dimGo.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0f);   // включаем через анимацию
        dimImg.raycastTarget = false;

        // сама карточка по центру
        var panelGo = new GameObject("Panel", typeof(RectTransform));
        panelGo.transform.SetParent(canvasGo.transform, false);
        var panelRt = (RectTransform)panelGo.transform;
        panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(760f, 0f);

        var panelGroup = panelGo.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;

        var panelImg = panelGo.AddComponent<Image>();
        panelImg.sprite = UITheme.PanelSprite;
        panelImg.type = Image.Type.Sliced;
        panelImg.color = UITheme.PanelDark;

        var vlg = panelGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(48, 48, 40, 40);
        vlg.spacing = 14f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        panelGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var titleGo = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(panelGo.transform, false);
        var titleTxt = titleGo.AddComponent<Text>();
        titleTxt.font = font;
        titleTxt.text = title;
        titleTxt.fontSize = 46;
        titleTxt.fontStyle = FontStyle.Bold;
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.color = UITheme.Accent;
        titleTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        titleTxt.verticalOverflow = VerticalWrapMode.Overflow;
        titleTxt.raycastTarget = false;

        var ruleGo = new GameObject("Rule", typeof(RectTransform));
        ruleGo.transform.SetParent(panelGo.transform, false);
        ruleGo.AddComponent<Image>().color = new Color(UITheme.Accent.r, UITheme.Accent.g, UITheme.Accent.b, 0.9f);
        var ruleLe = ruleGo.AddComponent<LayoutElement>();
        ruleLe.minHeight = ruleLe.preferredHeight = 3f;
        ruleLe.preferredWidth = 200f;

        var subGo = new GameObject("Subtitle", typeof(RectTransform));
        subGo.transform.SetParent(panelGo.transform, false);
        var subTxt = subGo.AddComponent<Text>();
        subTxt.font = font;
        subTxt.text = subtitle;
        subTxt.fontSize = 22;
        subTxt.alignment = TextAnchor.MiddleCenter;
        subTxt.color = new Color(0.92f, 0.92f, 0.94f);
        subTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        subTxt.verticalOverflow = VerticalWrapMode.Overflow;
        subTxt.raycastTarget = false;

        StartCoroutine(PopIn(panelGo.transform, panelGroup, dimImg));
    }

    private static IEnumerator PopIn(Transform panel, CanvasGroup group, Image dim)
    {
        const float duration = 0.6f;
        float t = 0f;
        panel.localScale = Vector3.one * 0.85f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            float eased = 1f - Mathf.Pow(1f - k, 3f);   // ease-out cubic

            group.alpha = eased;
            panel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, eased);

            var c = dim.color;
            c.a = Mathf.Lerp(0f, 0.55f, eased);
            dim.color = c;

            yield return null;
        }

        group.alpha = 1f;
        panel.localScale = Vector3.one;
        var final = dim.color;
        final.a = 0.55f;
        dim.color = final;
    }
}

/// <summary>Мелкий компонент на самой полоске-дне: просто пересылает вход триггера владельцу.</summary>
internal class GameEndingBottomTrigger : MonoBehaviour
{
    public GameEnding owner;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (owner != null)
            owner.NotifyBottomTouched(other);
    }
}

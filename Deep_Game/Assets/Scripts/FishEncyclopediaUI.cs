using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Энциклопедия рыб: по Q открывается окно с сеткой карточек — по одной на каждый вид
/// из FishCodex. Вид, которого игрок хотя бы раз поймал (см. FishCodexProgress), показан
/// своей картинкой и названием; непойманный — плашкой "???" вместо того и другого. Клик по
/// уже открытой карточке разворачивает полное описание. Оформление — единая тема UITheme,
/// как у UpgradeShopUI и GameMenu, поэтому окно выглядит частью того же интерфейса.
///
/// Картинки видов не хранятся отдельно: при открытии окна энциклопедия сама обходит все
/// FishSpawner на сцене и забирает спрайт с SpriteRenderer каждого префаба рыбы. Так виды,
/// уже отмеченные пойманными в прошлой сессии (прогресс сохраняется в PlayerPrefs), сразу
/// показываются с картинкой, даже если в этом заплыве такая рыба ещё не попадалась.
///
/// Один экземпляр на игру, создаётся сам при старте сцены (как Notice/UpgradeShopUI).
/// </summary>
[DisallowMultipleComponent]
public class FishEncyclopediaUI : MonoBehaviour
{
    [Header("Клавиша открытия/закрытия")]
    public Key toggleKey = Key.Q;
    [Tooltip("Ставить игру на паузу (Time.timeScale = 0), пока энциклопедия открыта.")]
    public bool pauseWhileOpen = true;

    private const int Columns = 6;
    private const float CellWidth = 132f;
    private const float CellHeight = 150f;

    private Font font;
    private GameObject panelRoot;
    private RectTransform content;
    private Text countLabel;

    private GameObject detailRoot;
    private RectTransform detailCard;
    private Image detailIcon;
    private Text detailTitle;
    private Text detailDescription;

    private bool open;
    private bool detailOpen;

    private readonly List<Cell> cells = new List<Cell>();
    private readonly Dictionary<string, Sprite> spriteByKey =
        new Dictionary<string, Sprite>(System.StringComparer.OrdinalIgnoreCase);

    private class Cell
    {
        public string key;
        public FishCodex.Entry entry;
        public Image background;
        public Image icon;
        public GameObject question;
        public Text nameLabel;
        public Button button;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<FishEncyclopediaUI>() == null)
            new GameObject("FishEncyclopediaUI").AddComponent<FishEncyclopediaUI>();
    }

    void Start()
    {
        font = UITheme.Font;
        CollectSprites();
        EnsureEventSystem();
        Build();
        SetOpen(false);
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb[toggleKey].wasPressedThisFrame)
        {
            SetOpen(!open);
        }
        else if (open && kb.escapeKey.wasPressedThisFrame)
        {
            if (detailOpen) CloseDetail();
            else SetOpen(false);
        }
    }

    void OnDestroy()
    {
        if (pauseWhileOpen && open) Time.timeScale = 1f;   // не оставляем игру на паузе
    }

    public void SetOpen(bool value)
    {
        open = value;
        if (!value) CloseDetail();
        if (panelRoot != null) panelRoot.SetActive(value);
        if (pauseWhileOpen) Time.timeScale = value ? 0f : 1f;
        if (value) Refresh();
    }

    // ---------------------------------------------------------------- картинки видов

    /// <summary>Собирает спрайт каждого вида со всех FishSpawner на сцене — по одному разу на ключ.</summary>
    private void CollectSprites()
    {
        foreach (var spawner in FindObjectsByType<FishSpawner>(FindObjectsSortMode.None))
        {
            TryAddSprite(spawner.fishPrefab);

            if (spawner.species == null) continue;
            foreach (var species in spawner.species)
                if (species != null) TryAddSprite(species.prefab);
        }
    }

    private void TryAddSprite(GameObject prefab)
    {
        if (prefab == null) return;

        string key = FishCodex.KeyFor(prefab);
        if (string.IsNullOrEmpty(key) || spriteByKey.ContainsKey(key)) return;

        var renderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
        if (renderer != null && renderer.sprite != null)
            spriteByKey[key] = renderer.sprite;
    }

    // ---------------------------------------------------------------- обновление

    private void Refresh()
    {
        int caughtCount = 0;

        foreach (var cell in cells)
        {
            bool caught = FishCodexProgress.IsCaught(cell.key);
            if (caught) caughtCount++;

            bool hasSprite = caught && cell.icon.sprite != null;
            cell.icon.enabled = hasSprite;
            cell.question.SetActive(!caught);
            cell.nameLabel.text = caught ? cell.entry.Title : "???";
            cell.nameLabel.color = caught ? UITheme.TextPrimary : UITheme.TextMuted;
            cell.background.color = caught
                ? Color.Lerp(UITheme.PanelDark, UITheme.Accent, 0.08f)
                : UITheme.Ghost;
            cell.button.interactable = caught;
        }

        if (countLabel != null)
            countLabel.text = $"Поймано видов: {caughtCount} / {cells.Count}";
    }

    private void OpenDetail(string key, FishCodex.Entry entry)
    {
        if (!FishCodexProgress.IsCaught(key)) return;

        detailOpen = true;
        detailRoot.SetActive(true);
        detailTitle.text = entry.Title;
        detailDescription.text = entry.Description;

        spriteByKey.TryGetValue(key, out var sprite);
        detailIcon.sprite = sprite;
        detailIcon.enabled = sprite != null;

        StartCoroutine(UITheme.PopIn(detailCard, 0.2f));
    }

    private void CloseDetail()
    {
        if (!detailOpen) return;
        detailOpen = false;
        detailRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- построение UI

    private void Build()
    {
        var canvasGo = new GameObject("EncyclopediaCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;   // над магазином (100), под карточками улова и меню (200/300)
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // всегда видимая подсказка — строкой выше подсказки магазина (Tab), чтобы не перекрывались
        var hint = NewText(canvasGo.transform, "Hint", "Q — энциклопедия", font, 22, TextAnchor.LowerLeft);
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        var hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0f, 0f);
        hrt.anchoredPosition = new Vector2(24f, 64f);
        hrt.sizeDelta = new Vector2(420f, 40f);

        panelRoot = new GameObject("Panel", typeof(RectTransform));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        FullScreen((RectTransform)panelRoot.transform);
        panelRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

        var window = new GameObject("Window", typeof(RectTransform));
        window.transform.SetParent(panelRoot.transform, false);
        var wrt = (RectTransform)window.transform;
        wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f);
        wrt.sizeDelta = new Vector2(940f, 760f);
        var windowImg = window.AddComponent<Image>();
        windowImg.sprite = UITheme.PanelSprite;
        windowImg.type = Image.Type.Sliced;
        windowImg.color = UITheme.PanelDark;

        var wv = window.AddComponent<VerticalLayoutGroup>();
        wv.padding = new RectOffset(28, 28, 24, 20);
        wv.spacing = 12f;
        wv.childControlWidth = wv.childControlHeight = true;
        wv.childForceExpandWidth = true;
        wv.childForceExpandHeight = false;

        var header = NewText(window.transform, "Header", "ЭНЦИКЛОПЕДИЯ", font, 34, TextAnchor.MiddleCenter);
        header.fontStyle = FontStyle.Bold;
        FixedHeight(header.gameObject, 44f);

        countLabel = NewText(window.transform, "Count", "", font, 20, TextAnchor.MiddleCenter);
        countLabel.color = new Color(1f, 0.85f, 0.3f);
        FixedHeight(countLabel.gameObject, 28f);

        BuildGridScroll(window.transform);

        var foot = NewText(window.transform, "Foot",
            "Q / Esc — закрыть  ·  клик по карточке — описание", font, 16, TextAnchor.MiddleCenter);
        foot.color = new Color(1f, 1f, 1f, 0.5f);
        FixedHeight(foot.gameObject, 22f);

        BuildDetailPopup(canvasGo.transform);
    }

    private void BuildGridScroll(Transform parent)
    {
        var scrollGo = new GameObject("Scroll", typeof(RectTransform));
        scrollGo.transform.SetParent(parent, false);
        var scrollLe = scrollGo.AddComponent<LayoutElement>();
        scrollLe.flexibleHeight = 1f;
        scrollLe.preferredHeight = 560f;

        var viewportGo = new GameObject("Viewport", typeof(RectTransform));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        FullScreen((RectTransform)viewportGo.transform);
        viewportGo.AddComponent<RectMask2D>();

        var contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewportGo.transform, false);
        content = (RectTransform)contentGo.transform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;

        var grid = contentGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CellWidth, CellHeight);
        grid.spacing = new Vector2(14f, 14f);
        grid.padding = new RectOffset(6, 6, 6, 6);
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = scrollGo.AddComponent<ScrollRect>();
        scroll.viewport = (RectTransform)viewportGo.transform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;

        BuildGrid();
    }

    private void BuildGrid()
    {
        foreach (var key in FishCodex.AllKeys)
            BuildCell(key, FishCodex.GetByKey(key));
    }

    private void BuildCell(string key, FishCodex.Entry entry)
    {
        var go = new GameObject("Cell_" + key, typeof(RectTransform));
        go.transform.SetParent(content, false);

        var bg = go.AddComponent<Image>();
        bg.sprite = UITheme.PanelSprite;
        bg.type = Image.Type.Sliced;

        var button = go.AddComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        go.AddComponent<UITheme.HoverPop>();

        var vlg = go.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(10, 10, 12, 8);
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var iconBox = new GameObject("IconBox", typeof(RectTransform));
        iconBox.transform.SetParent(go.transform, false);
        var iconLe = iconBox.AddComponent<LayoutElement>();
        iconLe.preferredHeight = iconLe.minHeight = 100f;

        // мягкое пятно за картинкой/знаком — та же деталь, что у бликов и пузырьков UITheme
        var glowGo = new GameObject("Glow", typeof(RectTransform));
        glowGo.transform.SetParent(iconBox.transform, false);
        var glowImg = glowGo.AddComponent<Image>();
        glowImg.sprite = UITheme.Dot;
        glowImg.color = new Color(1f, 1f, 1f, 0.06f);
        glowImg.raycastTarget = false;
        FullScreen((RectTransform)glowGo.transform);

        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(iconBox.transform, false);
        var icon = iconGo.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        spriteByKey.TryGetValue(key, out var sprite);
        icon.sprite = sprite;
        FullScreen((RectTransform)iconGo.transform);

        var questionGo = new GameObject("Question", typeof(RectTransform));
        questionGo.transform.SetParent(iconBox.transform, false);
        var question = questionGo.AddComponent<Text>();
        question.font = font;
        question.text = "?";
        question.fontSize = 46;
        question.fontStyle = FontStyle.Bold;
        question.alignment = TextAnchor.MiddleCenter;
        question.color = UITheme.TextMuted;
        question.raycastTarget = false;
        FullScreen((RectTransform)questionGo.transform);

        var nameGo = new GameObject("Name", typeof(RectTransform));
        nameGo.transform.SetParent(go.transform, false);
        var nameTxt = nameGo.AddComponent<Text>();
        nameTxt.font = font;
        nameTxt.fontSize = 15;
        nameTxt.fontStyle = FontStyle.Bold;
        nameTxt.alignment = TextAnchor.UpperCenter;
        nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        nameTxt.verticalOverflow = VerticalWrapMode.Overflow;
        nameTxt.raycastTarget = false;
        var nameLe = nameGo.AddComponent<LayoutElement>();
        nameLe.preferredHeight = 40f;

        string capturedKey = key;
        FishCodex.Entry capturedEntry = entry;
        button.onClick.AddListener(() => OpenDetail(capturedKey, capturedEntry));

        cells.Add(new Cell
        {
            key = key,
            entry = entry,
            background = bg,
            icon = icon,
            question = questionGo,
            nameLabel = nameTxt,
            button = button
        });
    }

    private void BuildDetailPopup(Transform parent)
    {
        detailRoot = new GameObject("Detail", typeof(RectTransform));
        detailRoot.transform.SetParent(parent, false);
        FullScreen((RectTransform)detailRoot.transform);

        var scrim = detailRoot.AddComponent<Image>();
        scrim.color = new Color(0f, 0f, 0f, 0.55f);
        var scrimButton = detailRoot.AddComponent<Button>();
        scrimButton.transition = Selectable.Transition.None;
        scrimButton.onClick.AddListener(CloseDetail);

        var cardGo = new GameObject("Card", typeof(RectTransform));
        cardGo.transform.SetParent(detailRoot.transform, false);
        detailCard = (RectTransform)cardGo.transform;
        detailCard.anchorMin = detailCard.anchorMax = detailCard.pivot = new Vector2(0.5f, 0.5f);
        detailCard.sizeDelta = new Vector2(620f, 0f);

        var cardImg = cardGo.AddComponent<Image>();
        cardImg.sprite = UITheme.PanelSprite;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = UITheme.PanelDark;   // непрозрачная карточка сама перехватывает клик и не даёт закрыть попап

        var cv = cardGo.AddComponent<VerticalLayoutGroup>();
        cv.padding = new RectOffset(32, 32, 26, 26);
        cv.spacing = 14f;
        cv.childAlignment = TextAnchor.UpperCenter;
        cv.childControlWidth = cv.childControlHeight = true;
        cv.childForceExpandWidth = true;
        cv.childForceExpandHeight = false;
        cardGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var iconGo = new GameObject("Icon", typeof(RectTransform));
        iconGo.transform.SetParent(cardGo.transform, false);
        detailIcon = iconGo.AddComponent<Image>();
        detailIcon.preserveAspect = true;
        detailIcon.raycastTarget = false;
        var ile = iconGo.AddComponent<LayoutElement>();
        ile.preferredHeight = ile.minHeight = 160f;

        detailTitle = NewText(cardGo.transform, "Title", "", font, 30, TextAnchor.MiddleCenter);
        detailTitle.fontStyle = FontStyle.Bold;

        detailDescription = NewText(cardGo.transform, "Description", "", font, 19, TextAnchor.UpperCenter);
        detailDescription.color = UITheme.TextMuted;

        var closeHint = NewText(cardGo.transform, "CloseHint",
            "нажми в любом месте, чтобы закрыть", font, 15, TextAnchor.MiddleCenter);
        closeHint.color = new Color(1f, 1f, 1f, 0.4f);

        detailRoot.SetActive(false);
    }

    // ---------------------------------------------------------------- helpers

    private Text NewText(Transform parent, string name, string text, Font f, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = f;
        t.text = text;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = UITheme.TextPrimary;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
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

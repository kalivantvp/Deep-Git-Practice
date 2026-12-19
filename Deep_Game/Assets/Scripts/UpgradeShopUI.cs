using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Экранное меню прокачки: монеты + три улучшения (гарпун / броня / фонарь).
/// Строится целиком в рантайме на uGUI — отдельная разметка в сцене не нужна.
/// Tab / Esc — открыть-закрыть, 1 / 2 / 3 — быстрая покупка. Данные и покупки идут через UpgradeSystem.
/// Обычно создаётся автоматически из UpgradeSystem, но можно и просто повесить на объект в сцене.
/// </summary>
[DisallowMultipleComponent]
public class UpgradeShopUI : MonoBehaviour
{
    [Tooltip("Клавиша открытия/закрытия магазина.")]
    public Key toggleKey = Key.Tab;
    [Tooltip("Ставить игру на паузу (Time.timeScale = 0), пока магазин открыт.")]
    public bool pauseWhileOpen = true;
    public bool startOpen = false;

    private UpgradeSystem system;
    private PlayerWallet wallet;
    private ZoneManager zones;

    private GameObject panelRoot;
    private Text moneyText;
    private Text gateText;
    private bool open;
    private readonly List<Row> rows = new List<Row>();

    private class Row
    {
        public UpgradeKind kind;
        public Text stat;
        public Text pips;
        public Text cost;
        public Button button;
        public Text label;
        public Image buttonImage;
    }

    private static readonly Color Affordable = new Color(0.20f, 0.55f, 0.30f);
    private static readonly Color TooPricey = new Color(0.32f, 0.32f, 0.36f);
    private static readonly Color MaxedOut = new Color(0.24f, 0.36f, 0.52f);

    /// <summary>Зовётся создателем (UpgradeSystem), чтобы не искать ссылки заново.</summary>
    public void Bind(UpgradeSystem sys, PlayerWallet w)
    {
        system = sys;
        wallet = w;
    }

    void Start()
    {
        if (system == null) system = FindFirstObjectByType<UpgradeSystem>();
        if (system == null)
        {
            Debug.LogWarning("[UpgradeShopUI] UpgradeSystem не найден — меню отключено.");
            enabled = false;
            return;
        }
        if (wallet == null)
            wallet = system.wallet != null ? system.wallet : FindFirstObjectByType<PlayerWallet>();
        if (zones == null)
            zones = FindFirstObjectByType<ZoneManager>();

        EnsureEventSystem();
        Build();

        system.OnChanged += Refresh;
        if (wallet != null) wallet.OnMoneyChanged += OnMoney;
        if (zones != null) zones.OnZoneUnlocked += OnZoneUnlocked;

        SetOpen(startOpen);
        Refresh();
    }

    void OnDestroy()
    {
        if (system != null) system.OnChanged -= Refresh;
        if (wallet != null) wallet.OnMoneyChanged -= OnMoney;
        if (zones != null) zones.OnZoneUnlocked -= OnZoneUnlocked;
        if (pauseWhileOpen && open) Time.timeScale = 1f;   // не оставляем игру на паузе
    }

    private void OnMoney(int _) => Refresh();
    private void OnZoneUnlocked(int _) => Refresh();

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb[toggleKey].wasPressedThisFrame)
            SetOpen(!open);
        else if (open && kb.escapeKey.wasPressedThisFrame)
            SetOpen(false);

        if (!open) return;

        if (kb.digit1Key.wasPressedThisFrame) system.TryBuy(UpgradeKind.Harpoon);
        if (kb.digit2Key.wasPressedThisFrame) system.TryBuy(UpgradeKind.Armor);
        if (kb.digit3Key.wasPressedThisFrame) system.TryBuy(UpgradeKind.Light);
    }

    public void SetOpen(bool value)
    {
        open = value;
        if (panelRoot != null) panelRoot.SetActive(value);
        if (pauseWhileOpen) Time.timeScale = value ? 0f : 1f;
        if (value) Refresh();
    }

    // ---------------------------------------------------------------- построение UI

    private void Build()
    {
        var font = GetFont();

        var canvasGo = new GameObject("UpgradeCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // всегда видимая подсказка
        var hint = NewText(canvasGo.transform, "Hint", "TAB — улучшения", font, 22, TextAnchor.LowerLeft);
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        var hrt = hint.rectTransform;
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0f, 0f);
        hrt.anchoredPosition = new Vector2(24f, 20f);
        hrt.sizeDelta = new Vector2(420f, 40f);

        // затемнение фона (ловит клики мимо окна)
        panelRoot = new GameObject("Panel", typeof(RectTransform));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        FullScreen((RectTransform)panelRoot.transform);
        panelRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

        // окно
        var windowGo = new GameObject("Window", typeof(RectTransform));
        windowGo.transform.SetParent(panelRoot.transform, false);
        var wrt = (RectTransform)windowGo.transform;
        wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f);
        wrt.sizeDelta = new Vector2(560f, 0f);
        var windowImg = windowGo.AddComponent<Image>();
        windowImg.sprite = UITheme.PanelSprite;
        windowImg.type = Image.Type.Sliced;
        windowImg.color = UITheme.PanelDark;

        var vlg = windowGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(28, 28, 24, 24);
        vlg.spacing = 14f;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        windowGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var header = NewText(windowGo.transform, "Header", "УЛУЧШЕНИЯ", font, 34, TextAnchor.MiddleCenter);
        header.fontStyle = FontStyle.Bold;
        FixedHeight(header.gameObject, 44f);

        moneyText = NewText(windowGo.transform, "Money", "Монеты: 0", font, 24, TextAnchor.MiddleCenter);
        moneyText.color = new Color(1f, 0.85f, 0.3f);
        FixedHeight(moneyText.gameObject, 32f);

        BuildRow(windowGo.transform, font, UpgradeKind.Harpoon, "1 · ГАРПУН");
        BuildRow(windowGo.transform, font, UpgradeKind.Armor, "2 · БРОНЯ");
        BuildRow(windowGo.transform, font, UpgradeKind.Light, "3 · ФОНАРЬ");

        gateText = NewText(windowGo.transform, "Gate", "", font, 17, TextAnchor.MiddleCenter);
        gateText.color = new Color(0.6f, 0.85f, 1f);
        FixedHeight(gateText.gameObject, 24f);

        var foot = NewText(windowGo.transform, "Foot", "Tab / Esc — закрыть", font, 18, TextAnchor.MiddleCenter);
        foot.color = new Color(1f, 1f, 1f, 0.5f);
        FixedHeight(foot.gameObject, 24f);
    }

    private string GateLine()
    {
        if (zones == null) return "";

        int b = zones.NextLockedBarrier;
        if (b == 0) return "Все барьеры открыты";

        string missing = zones.MissingForNextBarrier();
        int req = zones.RequiredLevelForBarrier(b);
        return string.IsNullOrEmpty(missing)
            ? $"Барьер {b} открывается…"
            : $"До барьера {b} (все ветки до ур. {req}):  {missing}";
    }

    private void BuildRow(Transform parent, Font font, UpgradeKind kind, string titleText)
    {
        var rowGo = new GameObject(kind + "Row", typeof(RectTransform));
        rowGo.transform.SetParent(parent, false);
        var rowImg = rowGo.AddComponent<Image>();
        rowImg.sprite = UITheme.ButtonSprite;
        rowImg.type = Image.Type.Sliced;
        rowImg.color = UITheme.PanelRow;
        var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childControlWidth = hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        FixedHeight(rowGo, 78f);

        // левая колонка: название + параметр + «пипсы» уровней
        var left = new GameObject("Info", typeof(RectTransform));
        left.transform.SetParent(rowGo.transform, false);
        var lv = left.AddComponent<VerticalLayoutGroup>();
        lv.spacing = 2f;
        lv.padding = new RectOffset(10, 6, 6, 6);
        lv.childControlWidth = lv.childControlHeight = true;
        lv.childForceExpandWidth = true;
        lv.childForceExpandHeight = false;
        var lle = left.AddComponent<LayoutElement>();
        lle.flexibleWidth = 1f;
        lle.minWidth = 300f;

        var title = NewText(left.transform, "Title", titleText, font, 22, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        var stat = NewText(left.transform, "Stat", "", font, 17, TextAnchor.MiddleLeft);
        stat.color = new Color(0.8f, 0.9f, 1f);
        var pips = NewText(left.transform, "Pips", "", font, 16, TextAnchor.MiddleLeft);
        pips.color = new Color(1f, 0.85f, 0.3f);

        // правая колонка: цена + кнопка
        var right = new GameObject("Buy", typeof(RectTransform));
        right.transform.SetParent(rowGo.transform, false);
        var rv = right.AddComponent<VerticalLayoutGroup>();
        rv.spacing = 4f;
        rv.childAlignment = TextAnchor.MiddleCenter;
        rv.childControlWidth = rv.childControlHeight = true;
        rv.childForceExpandWidth = true;
        rv.childForceExpandHeight = false;
        var rle = right.AddComponent<LayoutElement>();
        rle.minWidth = rle.preferredWidth = 150f;

        var cost = NewText(right.transform, "Cost", "", font, 18, TextAnchor.MiddleCenter);
        cost.fontStyle = FontStyle.Bold;

        var btnGo = new GameObject("Button", typeof(RectTransform));
        btnGo.transform.SetParent(right.transform, false);
        var btnImage = btnGo.AddComponent<Image>();
        btnImage.sprite = UITheme.ButtonSprite;
        btnImage.type = Image.Type.Sliced;
        btnImage.color = TooPricey;
        var button = btnGo.AddComponent<Button>();
        button.targetGraphic = btnImage;
        button.transition = Selectable.Transition.None;   // цвет кнопки красим сами
        btnGo.AddComponent<UITheme.HoverPop>();
        var ble = btnGo.AddComponent<LayoutElement>();
        ble.minHeight = ble.preferredHeight = 40f;

        var label = NewText(btnGo.transform, "Label", "КУПИТЬ", font, 18, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
        FullScreen(label.rectTransform);

        var captured = kind;
        button.onClick.AddListener(() => system.TryBuy(captured));

        rows.Add(new Row
        {
            kind = kind,
            stat = stat,
            pips = pips,
            cost = cost,
            button = button,
            label = label,
            buttonImage = btnImage
        });
    }

    // ---------------------------------------------------------------- обновление

    private void Refresh()
    {
        if (moneyText != null && wallet != null)
            moneyText.text = "Монеты: " + wallet.Money;

        if (gateText != null)
            gateText.text = GateLine();

        foreach (var row in rows)
        {
            var t = system.GetTrack(row.kind);
            if (t == null) continue;

            row.pips.text = Pips(t.level, t.maxLevel);

            if (t.IsMaxed)
            {
                row.stat.text = $"{system.StatName(row.kind)}: {system.StatValue(row.kind, t.level)}";
                row.cost.text = "";
                row.label.text = "МАКС";
                row.buttonImage.color = MaxedOut;
                row.button.interactable = false;
            }
            else
            {
                string cur = system.StatValue(row.kind, t.level);
                string next = system.StatValue(row.kind, t.level + 1);
                row.stat.text = $"{system.StatName(row.kind)}: {cur} → {next}";
                row.cost.text = t.NextCost + " мон.";
                row.label.text = "КУПИТЬ";

                bool can = system.CanBuy(row.kind);
                row.buttonImage.color = can ? Affordable : TooPricey;
                row.button.interactable = can;
            }
        }
    }

    private static string Pips(int level, int max)
    {
        var sb = new StringBuilder(max);
        for (int i = 0; i < max; i++)
            sb.Append(i < level ? '●' : '○');
        return sb.ToString();
    }

    // ---------------------------------------------------------------- helpers

    private static Text NewText(Transform parent, string name, string text, Font font, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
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

    private static Font GetFont()
    {
        var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }
}

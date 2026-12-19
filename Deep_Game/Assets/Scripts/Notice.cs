using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Сообщения игроку поверх экрана. Три вида:
///  • Show(...)     — стопка тостов сверху по центру (события вроде «барьер открыт»);
///  • ShowAt(...)   — всплывающая надпись у точки в мире (уплывает вверх и гаснет),
///                    напр. «Рыба поймана!» рядом с местом, где была рыба;
///  • ShowFish(...) — карточка о пойманной рыбе (название + описание) в правом верхнем
///                    углу экрана, на серо-полупрозрачном фоне (как магазин). Вызывается
///                    только когда рыба реально поймана, см. HarpoonGun.OnHarpoonReturned.
/// Единственный экземпляр, создаётся сам при первом вызове. Анимация по unscaled-времени,
/// поэтому видно и на паузе.
/// </summary>
[DisallowMultipleComponent]
public class Notice : MonoBehaviour
{
    /// <summary>Тост в стопке сверху экрана.</summary>
    public static void Show(string message, float seconds = 4.5f)
    {
        if (quitting || string.IsNullOrEmpty(message)) return;
        Instance.AddStacked(message, seconds);
    }

    /// <summary>Всплывающая надпись у точки worldPos в мире.</summary>
    public static void ShowAt(string message, Vector3 worldPos, Color color, float seconds = 1.8f)
    {
        if (quitting || string.IsNullOrEmpty(message)) return;
        Instance.AddWorld(message, worldPos, color, seconds);
    }

    /// <summary>
    /// Карточка о пойманной рыбе в правом верхнем углу: название жирным сверху,
    /// под ним — описание/интересный факт. Появляется ТОЛЬКО когда рыба реально поймана
    /// (не при промахе, срыве или "слишком сильная").
    /// </summary>
    public static void ShowFish(string name, string description, int value = 0, float seconds = 6.5f)
    {
        if (quitting || string.IsNullOrEmpty(name)) return;
        Instance.AddFishCard(name, description, value, seconds);
    }

    private static Notice instance;
    private static bool quitting;

    private static Notice Instance
    {
        get
        {
            if (instance == null)
                instance = new GameObject("Notice").AddComponent<Notice>();
            return instance;
        }
    }

    private RectTransform stack;      // контейнер тостов сверху (VerticalLayoutGroup)
    private RectTransform freeLayer;  // родитель мировых надписей (позиционируем вручную)
    private RectTransform fishStack;  // контейнер карточек пойманной рыбы (справа сверху)
    private Font font;
    private Camera cam;

    private readonly List<Item> items = new List<Item>();

    private class Item
    {
        public GameObject go;
        public RectTransform rt;
        public CanvasGroup group;
        public float life;
        public float age;
        public bool world;
        public Vector3 worldPos;
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;

        font = UITheme.Font;

        var canvasGo = new GameObject("NoticeCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;   // выше магазина (100)
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var stackGo = new GameObject("Stack", typeof(RectTransform));
        stackGo.transform.SetParent(canvasGo.transform, false);
        stack = (RectTransform)stackGo.transform;
        stack.anchorMin = stack.anchorMax = new Vector2(0.5f, 1f);
        stack.pivot = new Vector2(0.5f, 1f);
        stack.anchoredPosition = new Vector2(0f, -40f);
        stack.sizeDelta = new Vector2(1000f, 0f);

        var vlg = stackGo.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        stackGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var freeGo = new GameObject("World", typeof(RectTransform));
        freeGo.transform.SetParent(canvasGo.transform, false);
        freeLayer = (RectTransform)freeGo.transform;
        freeLayer.anchorMin = Vector2.zero;
        freeLayer.anchorMax = Vector2.one;
        freeLayer.offsetMin = freeLayer.offsetMax = Vector2.zero;

        var fishGo = new GameObject("FishStack", typeof(RectTransform));
        fishGo.transform.SetParent(canvasGo.transform, false);
        fishStack = (RectTransform)fishGo.transform;
        fishStack.anchorMin = fishStack.anchorMax = fishStack.pivot = new Vector2(1f, 1f);
        fishStack.anchoredPosition = new Vector2(-28f, -28f);
        fishStack.sizeDelta = new Vector2(380f, 0f);

        var fvlg = fishGo.AddComponent<VerticalLayoutGroup>();
        fvlg.spacing = 10f;
        fvlg.childAlignment = TextAnchor.UpperRight;
        fvlg.childControlWidth = fvlg.childControlHeight = true;
        fvlg.childForceExpandWidth = false;
        fvlg.childForceExpandHeight = false;
        fishGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private void AddStacked(string message, float seconds)
    {
        var go = new GameObject("Toast", typeof(RectTransform));
        go.transform.SetParent(stack, false);

        var toastBg = go.AddComponent<Image>();
        toastBg.sprite = UITheme.ButtonSprite;
        toastBg.type = Image.Type.Sliced;
        toastBg.color = new Color(0.07f, 0.10f, 0.14f, 0.95f);
        var group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        go.AddComponent<LayoutElement>().minHeight = 52f;

        var hl = go.AddComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(24, 24, 12, 12);
        hl.childAlignment = TextAnchor.MiddleCenter;
        hl.childControlWidth = hl.childControlHeight = true;

        var txtGo = new GameObject("Text", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var txt = txtGo.AddComponent<Text>();
        txt.font = font;
        txt.text = message;
        txt.fontSize = 24;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = new Color(1f, 0.95f, 0.8f);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        items.Add(new Item
        {
            go = go,
            rt = (RectTransform)go.transform,
            group = group,
            life = Mathf.Max(0.5f, seconds),
            world = false
        });
    }

    private void AddWorld(string message, Vector3 worldPos, Color color, float seconds)
    {
        var go = new GameObject("FloatLabel", typeof(RectTransform));
        go.transform.SetParent(freeLayer, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(420f, 60f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);

        var group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        var txt = go.AddComponent<Text>();
        txt.font = font;
        txt.text = message;
        txt.fontSize = 26;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);

        items.Add(new Item
        {
            go = go,
            rt = rt,
            group = group,
            life = Mathf.Max(0.3f, seconds),
            world = true,
            worldPos = worldPos
        });
    }

    private void AddFishCard(string name, string description, int value, float seconds)
    {
        Color rarity = UITheme.RarityColor(value);

        var go = new GameObject("FishCard", typeof(RectTransform));
        go.transform.SetParent(fishStack, false);

        // тёмная карточка "полевого справочника" в тон остальному UI, с золотистым/цветным
        // акцентом по редкости (см. UITheme.RarityColor) — тонированная скруглённая панель темы.
        var bg = go.AddComponent<Image>();
        bg.sprite = UITheme.PanelSprite;
        bg.type = Image.Type.Sliced;
        bg.color = Color.Lerp(UITheme.PanelDark, rarity, 0.10f);

        var group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 360f;

        var vlg = go.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 14, 16);
        vlg.spacing = 4f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var tagGo = new GameObject("Tag", typeof(RectTransform));
        tagGo.transform.SetParent(go.transform, false);
        var tagTxt = tagGo.AddComponent<Text>();
        tagTxt.font = font;
        tagTxt.text = "ПОЙМАНА · " + UITheme.RarityLabel(value);
        tagTxt.fontSize = 13;
        tagTxt.fontStyle = FontStyle.Bold;
        tagTxt.alignment = TextAnchor.UpperLeft;
        tagTxt.color = rarity;
        tagTxt.raycastTarget = false;

        var nameGo = new GameObject("Name", typeof(RectTransform));
        nameGo.transform.SetParent(go.transform, false);
        var nameTxt = nameGo.AddComponent<Text>();
        nameTxt.font = font;
        nameTxt.text = name;
        nameTxt.fontSize = 23;
        nameTxt.fontStyle = FontStyle.Bold;
        nameTxt.alignment = TextAnchor.UpperLeft;
        nameTxt.color = UITheme.TextPrimary;
        nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        nameTxt.verticalOverflow = VerticalWrapMode.Overflow;
        nameTxt.raycastTarget = false;

        var descGo = new GameObject("Description", typeof(RectTransform));
        descGo.transform.SetParent(go.transform, false);
        var descTxt = descGo.AddComponent<Text>();
        descTxt.font = font;
        descTxt.text = description;
        descTxt.fontSize = 16;
        descTxt.alignment = TextAnchor.UpperLeft;
        descTxt.color = new Color(0.88f, 0.92f, 0.95f);
        descTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
        descTxt.verticalOverflow = VerticalWrapMode.Overflow;
        descTxt.raycastTarget = false;

        if (value > 0)
        {
            var valueGo = new GameObject("Value", typeof(RectTransform));
            valueGo.transform.SetParent(go.transform, false);
            var valueTxt = valueGo.AddComponent<Text>();
            valueTxt.font = font;
            valueTxt.text = $"💰 +{value} монет";
            valueTxt.fontSize = 15;
            valueTxt.fontStyle = FontStyle.Bold;
            valueTxt.alignment = TextAnchor.UpperLeft;
            valueTxt.color = new Color(1f, 0.85f, 0.35f);
            valueTxt.raycastTarget = false;
            var vle = valueGo.AddComponent<LayoutElement>();
            vle.minHeight = vle.preferredHeight = 22f;
        }

        items.Add(new Item
        {
            go = go,
            rt = (RectTransform)go.transform,
            group = group,
            life = Mathf.Max(1f, seconds),
            world = false
        });

        StartCoroutine(UITheme.PopIn((RectTransform)go.transform, 0.24f));
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        float dt = Time.unscaledDeltaTime;

        for (int i = items.Count - 1; i >= 0; i--)
        {
            var it = items[i];
            if (it.go == null) { items.RemoveAt(i); continue; }

            it.age += dt;
            it.life -= dt;

            // прозрачность: быстрый вход, плавный выход
            float a = Mathf.Clamp01(it.age / 0.15f);
            if (it.life < 0.5f)
                a *= Mathf.Clamp01(it.life / 0.5f);

            if (it.world)
            {
                if (cam != null)
                {
                    Vector3 sp = cam.WorldToScreenPoint(it.worldPos);
                    if (sp.z <= 0f)
                    {
                        a = 0f;                       // точка за спиной камеры
                    }
                    else
                    {
                        sp.z = 0f;
                        sp.y += 40f + it.age * 45f;   // надпись уплывает вверх
                        it.rt.position = sp;
                    }
                }
            }

            it.group.alpha = a;

            if (it.life <= 0f)
            {
                Destroy(it.go);
                items.RemoveAt(i);
            }
        }
    }

    void OnApplicationQuit() => quitting = true;
}

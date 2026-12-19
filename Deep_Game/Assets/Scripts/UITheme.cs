using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Общая "глубоководная" визуальная тема для всего рантайм-UI (GameMenu, Notice,
/// UpgradeShopUI, GameEnding). Единая палитра, переиспользуемые процедурные спрайты
/// (скруглённые панели, мягкое радиальное пятно) и мелкие корутины-анимации — чтобы
/// разные экраны, построенные в рантайме разными скриптами, не расходились по стилю.
/// Спрайты генерируются один раз и кэшируются статически (белые, тонируются через
/// Image.color/SpriteRenderer.color под конкретный экран).
/// </summary>
public static class UITheme
{
    // ---------------------------------------------------------------- палитра
    public static readonly Color PanelDark   = new Color(0.055f, 0.10f, 0.15f, 0.97f);
    public static readonly Color PanelRow    = new Color(1f, 1f, 1f, 0.045f);
    public static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.40f);

    public static readonly Color Accent      = new Color(0.90f, 0.73f, 0.35f);   // золото
    public static readonly Color Cyan        = new Color(0.42f, 0.85f, 0.92f);
    public static readonly Color Good        = new Color(0.22f, 0.58f, 0.34f);
    public static readonly Color Danger      = new Color(0.80f, 0.28f, 0.26f);
    public static readonly Color Ghost       = new Color(0.20f, 0.24f, 0.30f);

    public static readonly Color TextPrimary = new Color(0.93f, 0.96f, 1f);
    public static readonly Color TextMuted   = new Color(0.68f, 0.79f, 0.88f);

    private static Sprite panelSprite;
    private static Sprite buttonSprite;
    private static Sprite vignetteSprite;
    private static Sprite dotSprite;
    private static Font font;

    public static Sprite PanelSprite  => panelSprite  != null ? panelSprite  : (panelSprite  = RoundedRect(128, 24));
    public static Sprite ButtonSprite => buttonSprite != null ? buttonSprite : (buttonSprite = RoundedRect(64, 16));

    /// <summary>Радиальная виньетка: центр прозрачный, к краю — непрозрачный (тонируется цветом).</summary>
    public static Sprite Vignette => vignetteSprite != null ? vignetteSprite : (vignetteSprite = RadialBlob(256, 0.35f, 1.6f, invert: false));

    /// <summary>Мягкое непрозрачное пятно в центре, гаснущее к краю. Для пузырьков, лучей света, свечения.</summary>
    public static Sprite Dot => dotSprite != null ? dotSprite : (dotSprite = RadialBlob(32, 0f, 1f, invert: true));

    public static Font Font
    {
        get
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return font;
        }
    }

    // ---------------------------------------------------------------- редкость пойманной рыбы

    public static Color RarityColor(int value)
    {
        if (value >= 26) return new Color(0.95f, 0.42f, 0.55f);   // редкая
        if (value >= 13) return Accent;                            // необычная
        return Cyan;                                                // обычная
    }

    public static string RarityLabel(int value)
    {
        if (value >= 26) return "РЕДКАЯ";
        if (value >= 13) return "НЕОБЫЧНАЯ";
        return "ОБЫЧНАЯ";
    }

    // ---------------------------------------------------------------- процедурные спрайты

    private static Sprite RoundedRect(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        float inner = half - radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f - half;
                float py = y + 0.5f - half;
                float qx = Mathf.Max(Mathf.Abs(px) - inner, 0f);
                float qy = Mathf.Max(Mathf.Abs(py) - inner, 0f);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) - radius;
                float alpha = Mathf.Clamp01(0.5f - dist);
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        float border = radius + 4f;
        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = "UITheme_RoundedRect";
        return sprite;
    }

    private static Sprite RadialBlob(int size, float innerRadius01, float power, bool invert)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01((d - innerRadius01) / Mathf.Max(0.0001f, 1f - innerRadius01));
                float alpha = Mathf.Clamp01(Mathf.Pow(t, power));
                if (invert) alpha = 1f - alpha;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, Vector4.zero);
        sprite.name = "UITheme_Radial";
        return sprite;
    }

    // ---------------------------------------------------------------- билдеры uGUI

    /// <summary>Готовая скруглённая кнопка со шрифтом, подсветкой при наведении и текстом-надписью.</summary>
    public static Button MakeButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(label + " Button", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var img = go.AddComponent<Image>();
        img.sprite = ButtonSprite;
        img.type = Image.Type.Sliced;
        img.color = color;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.selectedColor = cb.normalColor;
        cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.55f);
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
        if (onClick != null) btn.onClick.AddListener(onClick);

        go.AddComponent<HoverPop>();

        var txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var txt = txtGo.AddComponent<Text>();
        txt.font = Font;
        txt.text = label;
        txt.fontSize = 26;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = TextPrimary;
        txt.raycastTarget = false;
        var trt = (RectTransform)txtGo.transform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;

        return btn;
    }

    // ---------------------------------------------------------------- анимации (unscaled — видно и на паузе)

    public static IEnumerator PopIn(RectTransform rt, float duration = 0.22f)
    {
        if (rt == null) yield break;
        float t = 0f;
        rt.localScale = Vector3.one * 0.86f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            k = 1f - (1f - k) * (1f - k) * (1f - k);   // easeOutCubic
            float overshoot = Mathf.Sin(k * Mathf.PI) * 0.05f;
            float s = k + overshoot * (1f - k);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    public static IEnumerator Pulse(RectTransform rt, float scaleAmount, float speed)
    {
        while (rt != null)
        {
            float k = (Mathf.Sin(Time.unscaledTime * speed) + 1f) * 0.5f;
            float s = 1f + k * scaleAmount;
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    /// <summary>Лёгкое увеличение элемента при наведении мышью — вешается на кнопки.</summary>
    public class HoverPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private RectTransform rt;
        private Coroutine running;
        private const float HoverScale = 1.045f;
        private const float Speed = 12f;

        void Awake() => rt = transform as RectTransform;

        public void OnPointerEnter(PointerEventData e) => Go(HoverScale);
        public void OnPointerExit(PointerEventData e) => Go(1f);
        void OnDisable() => Go(1f);

        private void Go(float target)
        {
            if (!isActiveAndEnabled) return;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Animate(target));
        }

        private IEnumerator Animate(float target)
        {
            while (rt != null && Mathf.Abs(rt.localScale.x - target) > 0.001f)
            {
                float s = Mathf.Lerp(rt.localScale.x, target, Time.unscaledDeltaTime * Speed);
                rt.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (rt != null) rt.localScale = Vector3.one * target;
        }
    }
}

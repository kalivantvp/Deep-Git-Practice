using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Процедурный подводный фон вместо плоской заливки камеры (см. Main Camera → Solid Color).
/// Три слоя, все строятся в рантайме тем же паттерном, что GameMenu/Notice (никаких правок сцены):
///  • DepthGradient — один большой спрайт с вертикальным градиентом на весь диапазон глубин игры
///    (от бирюзовой поверхности до чёрной бездны), сортировка далеко позади всего геймплея;
///  • LightRays — несколько мягких полупрозрачных "лучей" у поверхности;
///  • Bubbles — пузырьки, всплывающие вокруг камеры по кругу (сброс наверху экрана — снова снизу).
/// Диапазон по Y подобран под ZoneManager.wallsCenter/wallsSize (0,-72 / 60,200) с запасом.
/// </summary>
[DisallowMultipleComponent]
public class UnderwaterBackground : MonoBehaviour
{
    [Header("Диапазон глубин (мир, ось Y)")]
    public float surfaceY = 40f;
    public float abyssY = -200f;
    public float width = 160f;

    [Header("Пузырьки")]
    public int bubbleCount = 24;
    public float bubbleSpeedMin = 0.6f;
    public float bubbleSpeedMax = 1.8f;

    private const int GradientOrder = -500;
    private const int RaysOrder = -480;
    private const int BubbleOrder = -460;

    private Camera cam;
    private readonly List<Bubble> bubbles = new List<Bubble>();

    private class Bubble
    {
        public Transform t;
        public float speed;
        public float swayFreq;
        public float swayAmp;
        public float seed;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<UnderwaterBackground>() == null)
            new GameObject("UnderwaterBackground").AddComponent<UnderwaterBackground>();
    }

    void Awake()
    {
        cam = Camera.main;
        BuildDepthGradient();
        BuildLightRays();
        BuildBubbles();
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float dt = Time.unscaledDeltaTime;
        float halfH = cam.orthographicSize + 2f;
        float halfW = halfH * cam.aspect;
        Vector3 camPos = cam.transform.position;
        float camTop = camPos.y + halfH;
        float camBottom = camPos.y - halfH;

        foreach (var b in bubbles)
        {
            if (b.t == null) continue;
            Vector3 p = b.t.position;
            p.y += b.speed * dt;
            p.x += Mathf.Sin((Time.unscaledTime + b.seed) * b.swayFreq) * b.swayAmp * dt;

            if (p.y > camTop)
            {
                p.y = camBottom;
                p.x = camPos.x + Random.Range(-halfW, halfW);
            }
            // если камера резко телепортировалась (рестарт уровня) — не даём пузырям застревать далеко за кадром
            if (p.x > camPos.x + halfW * 1.5f || p.x < camPos.x - halfW * 1.5f || p.y < camBottom - halfH)
            {
                p.x = camPos.x + Random.Range(-halfW, halfW);
                p.y = camPos.y + Random.Range(-halfH, halfH);
            }

            b.t.position = p;
        }
    }

    // ---------------------------------------------------------------- градиент глубины

    private void BuildDepthGradient()
    {
        var go = new GameObject("DepthGradient");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, (surfaceY + abyssY) * 0.5f, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = BuildGradientSprite();
        sr.sortingOrder = GradientOrder;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = new Vector2(width, surfaceY - abyssY);
    }

    private Sprite BuildGradientSprite()
    {
        const int h = 512;
        var tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.42f, 0.80f, 0.85f), 0f),
                new GradientColorKey(new Color(0.13f, 0.42f, 0.52f), 0.16f),
                new GradientColorKey(new Color(0.06f, 0.22f, 0.36f), 0.36f),
                new GradientColorKey(new Color(0.03f, 0.10f, 0.20f), 0.62f),
                new GradientColorKey(new Color(0.015f, 0.035f, 0.07f), 0.85f),
                new GradientColorKey(new Color(0.006f, 0.012f, 0.026f), 1f),
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });

        var pixels = new Color32[4 * h];
        for (int y = 0; y < h; y++)
        {
            // строка 0 текстуры = низ спрайта = бездна (t=1 в градиенте); верх текстуры = поверхность (t=0)
            float t = 1f - y / (float)(h - 1);
            Color c = grad.Evaluate(t);
            for (int x = 0; x < 4; x++)
                pixels[y * 4 + x] = c;
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, false);

        return Sprite.Create(tex, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, Vector4.zero);
    }

    // ---------------------------------------------------------------- лучи света у поверхности

    private void BuildLightRays()
    {
        var root = new GameObject("LightRays");
        root.transform.SetParent(transform, false);

        int count = 6;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Ray" + i);
            go.transform.SetParent(root.transform, false);

            float x = Random.Range(-width * 0.3f, width * 0.3f);
            float h = Random.Range(9f, 16f);
            go.transform.position = new Vector3(x, surfaceY - h * 0.28f, 0f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-7f, 7f));
            go.transform.localScale = new Vector3(Random.Range(0.7f, 1.3f), h / 0.32f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UITheme.Dot;
            sr.sortingOrder = RaysOrder;
            sr.color = new Color(0.78f, 0.95f, 1f, Random.Range(0.05f, 0.10f));
        }
    }

    // ---------------------------------------------------------------- пузырьки

    private void BuildBubbles()
    {
        var root = new GameObject("Bubbles");
        root.transform.SetParent(transform, false);

        if (cam == null) cam = Camera.main;
        float halfH = cam != null ? cam.orthographicSize + 2f : 8f;
        float halfW = cam != null ? halfH * cam.aspect : 14f;
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

        for (int i = 0; i < bubbleCount; i++)
        {
            var go = new GameObject("Bubble" + i);
            go.transform.SetParent(root.transform, false);

            float size = Random.Range(0.5f, 1.4f);
            go.transform.localScale = Vector3.one * size;
            go.transform.position = new Vector3(
                camPos.x + Random.Range(-halfW, halfW),
                camPos.y + Random.Range(-halfH, halfH),
                0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UITheme.Dot;
            sr.sortingOrder = BubbleOrder;
            sr.color = new Color(0.85f, 0.97f, 1f, Random.Range(0.16f, 0.36f));

            bubbles.Add(new Bubble
            {
                t = go.transform,
                speed = Random.Range(bubbleSpeedMin, bubbleSpeedMax),
                swayFreq = Random.Range(0.4f, 1.1f),
                swayAmp = Random.Range(0.25f, 0.7f),
                seed = Random.Range(0f, 100f)
            });
        }
    }
}

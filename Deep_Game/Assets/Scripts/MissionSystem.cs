using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// «Задания от начальства». Раз в случайный промежуток снизу слева появляется задание
/// с таймером: поймать N рыб определённого вида / любых / с маскировкой / крупных за отведённое
/// время. Успел — бонусные монеты в PlayerWallet. Не успел — задание пропадает, следующее позже.
///
/// Работает само: если компонента нет в сцене, он создаётся при загрузке сцены
/// (Bootstrap). Чтобы настраивать в инспекторе — повесь MissionSystem на пустой объект.
/// UI строится в рантайме, как у Notice.
/// </summary>
public class MissionSystem : MonoBehaviour
{
    public enum Kind { AnyFish, Species, Camouflaged, Strong }

    [Header("Появление заданий")]
    [Tooltip("Задержка до первого задания, сек.")]
    public float firstDelay = 20f;
    [Tooltip("Пауза между заданиями (после закрытия предыдущего), сек: min..max.")]
    public Vector2 gapBetweenMissions = new Vector2(25f, 45f);
    [Tooltip("Сколько даётся на задание, сек.")]
    public float missionDuration = 60f;

    [Header("Награда")]
    [Tooltip("Базовые монеты за одну засчитанную рыбу задания (умножается на количество и тип).")]
    public int rewardPerUnit = 9;
    public float speciesRewardMult = 1.3f;
    public float camoRewardMult = 1.8f;
    public float strongRewardMult = 1.6f;

    [Header("Сложность (диапазон количества)")]
    public Vector2Int anyCountRange = new Vector2Int(4, 8);
    public Vector2Int speciesCountRange = new Vector2Int(2, 4);
    public Vector2Int camoCountRange = new Vector2Int(1, 2);
    public Vector2Int strongCountRange = new Vector2Int(1, 3);
    [Tooltip("Рыба считается 'крупной', если её сила не ниже этого.")]
    public float strongThreshold = 2f;

    private static MissionSystem instance;

    private bool active;
    private Kind kind;
    private string targetSpecies;
    private int target;
    private int progress;
    private int reward;
    private float timeLeft;
    private float spawnTimer;
    private string[] speciesPool;

    private RectTransform panel;
    private Text titleText, taskText, timerText;
    private Font font;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<MissionSystem>() == null)
            new GameObject("MissionSystem").AddComponent<MissionSystem>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        BuildUI();
        SetPanelVisible(false);
    }

    void Start()
    {
        RefreshSpeciesPool();
        spawnTimer = Mathf.Max(1f, firstDelay);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (active)
        {
            timeLeft -= dt;
            UpdateTimerUI();
            if (timeLeft <= 0f)
                FailMission();
            return;
        }

        spawnTimer -= dt;
        if (spawnTimer <= 0f)
            StartMission();
    }

    /// <summary>Зовётся из HarpoonGun при успешной поимке рыбы.</summary>
    public static void ReportCatch(Fish fish)
    {
        if (instance != null && fish != null)
            instance.HandleCatch(fish);
    }

    private void HandleCatch(Fish fish)
    {
        if (!active)
            return;

        bool match = kind switch
        {
            Kind.AnyFish => true,
            Kind.Species => !string.IsNullOrEmpty(targetSpecies)
                && string.Equals(fish.speciesName, targetSpecies, System.StringComparison.OrdinalIgnoreCase),
            Kind.Camouflaged => fish.camouflaged,
            Kind.Strong => fish.strength >= strongThreshold,
            _ => false
        };
        if (!match)
            return;

        progress++;
        UpdateTaskUI();

        if (progress >= target)
            CompleteMission();
    }

    private void RefreshSpeciesPool()
    {
        var set = new HashSet<string>();
        foreach (var sp in FindObjectsByType<FishSpawner>(FindObjectsSortMode.None))
        {
            if (sp.fishNames == null) continue;
            foreach (var n in sp.fishNames)
                if (!string.IsNullOrEmpty(n)) set.Add(n);
        }
        speciesPool = new List<string>(set).ToArray();
    }

    private void StartMission()
    {
        if (speciesPool == null || speciesPool.Length == 0)
            RefreshSpeciesPool();

        var kinds = new List<Kind> { Kind.AnyFish, Kind.AnyFish, Kind.Camouflaged, Kind.Strong };
        if (speciesPool != null && speciesPool.Length > 0)
        {
            kinds.Add(Kind.Species);
            kinds.Add(Kind.Species);
        }
        kind = kinds[Random.Range(0, kinds.Count)];

        float mult = 1f;
        string announce;

        switch (kind)
        {
            case Kind.Species:
                targetSpecies = speciesPool[Random.Range(0, speciesPool.Length)];
                target = RandInclusive(speciesCountRange);
                mult = speciesRewardMult;
                announce = $"Поймать {target} × {targetSpecies}";
                break;

            case Kind.Camouflaged:
                target = RandInclusive(camoCountRange);
                mult = camoRewardMult;
                announce = $"Поймать {target} рыб с маскировкой";
                break;

            case Kind.Strong:
                target = RandInclusive(strongCountRange);
                mult = strongRewardMult;
                announce = $"Поймать {target} крупных рыб";
                break;

            default:
                target = RandInclusive(anyCountRange);
                announce = $"Поймать {target} любых рыб";
                break;
        }

        progress = 0;
        reward = Mathf.Max(1, Mathf.RoundToInt(rewardPerUnit * target * mult));
        timeLeft = Mathf.Max(5f, missionDuration);
        active = true;

        SetPanelVisible(true);
        if (titleText != null)
        {
            titleText.text = "Начальство — задание";
            titleText.color = new Color(1f, 0.85f, 0.4f);
        }
        UpdateTaskUI();
        UpdateTimerUI();

        int mins = Mathf.RoundToInt(timeLeft / 60f);
        Notice.Show($"Задание от начальства:\n{announce}  за {Mathf.Max(1, mins)} мин  ·  награда {reward}", 4.5f);
    }

    private void CompleteMission()
    {
        active = false;

        var wallet = FindFirstObjectByType<PlayerWallet>();
        if (wallet != null)
            wallet.Add(reward);

        if (taskText != null)
        {
            taskText.text = "Выполнено!";
            taskText.color = new Color(0.55f, 1f, 0.55f);
        }
        if (titleText != null)
            titleText.text = $"Начальство: +{reward}";
        if (timerText != null)
            timerText.text = "";

        Notice.Show($"Задание выполнено!  +{reward}", 3.5f);

        spawnTimer = RandInclusive(gapBetweenMissions);
        CancelInvoke(nameof(HidePanel));
        Invoke(nameof(HidePanel), 3f);
    }

    private void FailMission()
    {
        active = false;

        if (taskText != null)
        {
            taskText.text = "Время вышло";
            taskText.color = new Color(1f, 0.5f, 0.4f);
        }
        if (timerText != null)
            timerText.text = "";

        Notice.Show("Задание провалено — начальство недовольно.", 3.5f);

        spawnTimer = RandInclusive(gapBetweenMissions);
        CancelInvoke(nameof(HidePanel));
        Invoke(nameof(HidePanel), 2.5f);
    }

    private void HidePanel()
    {
        if (!active)
            SetPanelVisible(false);
    }

    // ---- UI ----

    private void UpdateTaskUI()
    {
        if (taskText == null)
            return;

        taskText.color = new Color(1f, 0.96f, 0.86f);
        taskText.text = kind switch
        {
            Kind.Species => $"{targetSpecies}: {progress}/{target}",
            Kind.Camouflaged => $"Рыбы с маскировкой: {progress}/{target}",
            Kind.Strong => $"Крупные рыбы: {progress}/{target}",
            _ => $"Любые рыбы: {progress}/{target}"
        };
    }

    private void UpdateTimerUI()
    {
        if (timerText == null)
            return;

        int t = Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
        timerText.text = $"Осталось {t / 60}:{t % 60:00}   ·   награда {reward}";
        timerText.color = timeLeft <= 10f
            ? new Color(1f, 0.4f, 0.35f)
            : new Color(0.78f, 0.84f, 0.95f);
    }

    private void SetPanelVisible(bool v)
    {
        if (panel != null)
            panel.gameObject.SetActive(v);
    }

    private static int RandInclusive(Vector2Int r)
    {
        int lo = Mathf.Min(r.x, r.y);
        int hi = Mathf.Max(r.x, r.y);
        return Random.Range(lo, hi + 1);
    }

    private static float RandInclusive(Vector2 r)
    {
        return Random.Range(Mathf.Min(r.x, r.y), Mathf.Max(r.x, r.y));
    }

    private void BuildUI()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGo = new GameObject("MissionCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var panelGo = new GameObject("MissionPanel", typeof(RectTransform));
        panelGo.transform.SetParent(canvasGo.transform, false);
        panel = (RectTransform)panelGo.transform;
        panel.anchorMin = panel.anchorMax = new Vector2(0f, 0f);
        panel.pivot = new Vector2(0f, 0f);
        panel.anchoredPosition = new Vector2(32f, 32f);
        panel.sizeDelta = new Vector2(600f, 10f);

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0.09f, 0.11f, 0.15f, 0.92f);
        bg.raycastTarget = false;

        var vlg = panelGo.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(22, 22, 16, 16);
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        panelGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        titleText = MakeLine(panelGo.transform, 22, FontStyle.Bold);
        taskText = MakeLine(panelGo.transform, 28, FontStyle.Normal);
        timerText = MakeLine(panelGo.transform, 20, FontStyle.Normal);
    }

    private Text MakeLine(Transform parent, int size, FontStyle style)
    {
        var go = new GameObject("Line", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        go.AddComponent<LayoutElement>().minHeight = size + 6f;
        return t;
    }
}

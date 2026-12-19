using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Спавнит рыб в прямоугольной зоне. Один спавнер = одна зона (см. zoneIndex).
///
/// Что делает нового по сравнению со старой версией:
///  • несколько видов рыб со своими весами (species), а не один префаб;
///  • каждой рыбе случайно раскидывается сила, размер и реакция на свет;
///  • агрессивны ТОЛЬКО виды с галкой alwaysAggressive (конкретные префабы-хищники),
///    случайной агрессии у обычных рыб нет; появляются не раньше зоны aggressiveFromZone
///    и их нельзя поймать гарпуном (Fish.catchable = false);
///  • награда за рыбу растёт с глубиной (zoneIndex) и немного — с силой рыбы;
///  • рыбы плавают по всей зоне, а не в мелком квадрате вокруг точки спавна.
///
/// Если species пуст — работает по-старому: один fishPrefab, а без него — белые квадраты.
/// </summary>
public class FishSpawner : MonoBehaviour
{
    public enum LightReaction { None, Flee, Attract }

    [System.Serializable]
    public class Species
    {
        public string name = "рыба";
        [Tooltip("Префаб рыбы. Пусто — белый квадрат-заглушка.")]
        public GameObject prefab;
        [Min(0f)] public float weight = 1f;

        [Tooltip("Это хищник: всегда агрессивный (если зона позволяет). Ловле не поддаётся.")]
        public bool alwaysAggressive = false;

        [Tooltip("Маскировка: рыба видна и ловится только под лучом фонарика. " +
                 "Если выключено — с рыбы снимается FishCamouflage, даже если он есть в префабе.")]
        public bool camouflaged = false;

        [Tooltip("Базовая награда за рыбу до множителя глубины.")]
        [Min(1)] public int baseValue = 10;
        [Tooltip("Диапазон силы сопротивления рыбы. Конкретная сила особи берётся не случайно, " +
                 "а по её размеру: мелкая особь этого вида — у нижней границы, крупная — у верхней.")]
        public Vector2 strengthRange = new Vector2(0.5f, 2f);
        [Tooltip("Диапазон размера рыбы (множитель к масштабу префаба). Одинаковые префабы " +
                 "спавнятся разного размера в этих пределах, и от размера зависит их сила.")]
        public Vector2 sizeRange = new Vector2(0.6f, 1.7f);
    }

    [Header("Зона")]
    [Tooltip("0 — стартовая зона, 1 — вторая, и т.д. Влияет на награду и появление хищников.")]
    [Min(0)] public int zoneIndex = 0;
    [Tooltip("Размер зоны спавна (центр — этот объект).")]
    public Vector2 areaSize = new Vector2(56f, 44f);
    [Tooltip("Рыбы появляются у краёв зоны (как будто приплывают), а не по всей площади.")]
    public bool spawnNearEdges = true;

    [Header("Виды рыб (пусто — один fishPrefab / квадраты)")]
    public Species[] species = new Species[0];
    public GameObject fishPrefab;

    [Header("Названия видов и маскировка")]
    [Tooltip("Каждой рыбе случайно достаётся одно из этих названий (для заданий от начальства) " +
             "и постоянный оттенок спрайта по названию.")]
    public string[] fishNames = { "Ставрида", "Сельдь", "Скумбрия", "Мойва" };
    [Tooltip("Доля рыб с маскировкой — видны и ловятся только под лучом фонарика.")]
    [Range(0f, 1f)] public float camouflageChance = 0.15f;

    [Header("Сила рыб (разброс)")]
    [Tooltip("Диапазон силы обычных рыб. Верхняя граница дополнительно растёт с глубиной зоны — " +
             "у верхней границы рыбу удержит только прокачанный гарпун.")]
    public Vector2 strengthRange = new Vector2(0.4f, 4.5f);
    [Tooltip(">1 — сильные рыбы попадаются реже; 1 — равномерно по всему диапазону. " +
             "Низкое значение = сила рыб реально размазана, одной прокачки гарпуна не хватит на всех.")]
    [Range(0.5f, 6f)] public float strengthBias = 1.4f;
    [Tooltip("Насколько растёт верхняя граница силы за каждую зону глубже (0.4 = +40%/зона).")]
    [Min(0f)] public float strengthGrowthPerZone = 0.4f;
    [Tooltip("Доля рыб, которых гарантированно удержит СТАРТОВЫЙ (непрокачанный) гарпун — " +
             "постоянный доход. Не растёт с прокачкой: апгрейды расширяют улов в остальной части.")]
    [Range(0f, 1f)] public float easyCatchFraction = 0.45f;
    [Tooltip("Сила стартового гарпуна — точка отсчёта для 'лёгких' рыб. Должна совпадать с HarpoonGun.strength без прокачки.")]
    public float baseHarpoonStrength = 1f;
    [Range(0.5f, 6f)]
    [Tooltip("Смещение распределения размера особей. 1 — размеры равномерны; >1 — крупные " +
             "особи (и, значит, сильные) попадаются реже, мелочи больше.")]
    public float sizeBias = 1.7f;
    [Tooltip("Диапазон размера для одиночного fishPrefab / рыб-заглушек (когда species не задан).")]
    public Vector2 defaultSizeRange = new Vector2(0.6f, 1.7f);

    [Header("Награда по глубине")]
    [Tooltip("За каждую зону глубже награда за рыбу растёт на этот процент (0.6 = +60% за зону).")]
    [Min(0f)] public float valueGrowthPerZone = 0.6f;

    [Header("Хищники")]
    [Tooltip("Агрессивны ТОЛЬКО виды species с галкой Always Aggressive (конкретные префабы-хищники); " +
             "случайной агрессии у обычных рыб нет. Это поле — с какой зоны такие хищники вообще " +
             "начинают появляться. 1 = со второй зоны (за первым барьером), 0 — уже в стартовой.")]
    [Min(0)] public int aggressiveFromZone = 1;
    [Tooltip("Диапазон радиуса агрессии, урона и множителя скорости преследования у хищников.")]
    public Vector2 aggroRangeRandom = new Vector2(3.5f, 6f);
    public Vector2 damageRandom = new Vector2(6f, 16f);
    public Vector2 chaseSpeedRandom = new Vector2(1.6f, 2.6f);

    [Header("Реакция на свет (раскидывается случайно на каждую рыбу)")]
    [Range(0f, 1f)] public float chanceNoLightReaction = 0.4f;
    [Range(0f, 1f)] public float chanceFleeLight = 0.4f;
    // остаток вероятности — Attract (тянется на свет)

    [Header("Тайминг")]
    public float minInterval = 1f;
    public float maxInterval = 2.8f;
    [Tooltip("Сколько рыб выпускать за один тик (для плотного спавна).")]
    [Min(1)] public int perTick = 1;
    [Tooltip("Максимум живых рыб от этого спавнера. 0 или меньше — без лимита.")]
    public int maxAlive = 12;

    [Header("Хитбокс")]
    [Tooltip("Подгонять коллайдер рыбы под реальные границы её спрайта при спавне. " +
             "У части префабов стоит бокс 1×1, который не совпадает с рыбой " +
             "(мелкая рыба с огромным хитбоксом или наоборот).")]
    public bool fitColliderToSprite = true;
    [Range(0.3f, 1.2f)]
    [Tooltip("Насколько ужать подогнанный коллайдер относительно спрайта " +
             "(0.85 — хитбокс чуть внутри рыбы, без прозрачных полей по краям).")]
    public float colliderTightness = 0.85f;

    [Header("Внешний вид белых квадратов-заглушек")]
    public Vector2 squareScaleRange = new Vector2(0.3f, 0.8f);
    public bool randomColor = true;

    private float timer;
    private bool warnedNoPrefab;
    private readonly List<GameObject> alive = new List<GameObject>();
    private static Sprite squareSprite;

    private bool AggressionAllowed => zoneIndex >= aggressiveFromZone;

    void Start()
    {
        timer = Random.Range(minInterval, maxInterval);
    }

    void Update()
    {
        alive.RemoveAll(go => go == null);

        timer -= Time.deltaTime;
        if (timer > 0f)
            return;

        timer = Random.Range(minInterval, maxInterval);

        int burst = Mathf.Max(1, perTick);
        for (int i = 0; i < burst; i++)
        {
            if (maxAlive > 0 && alive.Count >= maxAlive)
                break;

            var go = SpawnOne();
            if (go != null)
                alive.Add(go);
        }
    }

    private GameObject SpawnOne()
    {
        Vector2 pos = PickSpawnPos();
        Species sp = PickSpecies();

        GameObject prefab = (sp != null && sp.prefab != null) ? sp.prefab : fishPrefab;
        bool isSquare = prefab == null;
        if (isSquare && !warnedNoPrefab)
        {
            Debug.LogWarning($"[FishSpawner:{name}] не назначен Fish Prefab (и в species нет префабов) — " +
                             "спавню рыб-заглушки. Перетащи префаб рыбы в поле Fish Prefab.", this);
            warnedNoPrefab = true;
        }
        GameObject fish = isSquare ? MakeSquare(pos) : Instantiate(prefab, pos, Quaternion.identity);

        // --- размер особи определяет её силу: тот же префаб, но крупнее => сильнее ---
        Vector2 strRange = sp != null ? sp.strengthRange : strengthRange;
        Vector2 szRange  = sp != null ? sp.sizeRange
                                      : (isSquare ? squareScaleRange : defaultSizeRange);
        float minEff = strRange.x;
        float maxEff = strRange.y * (1f + zoneIndex * strengthGrowthPerZone);

        // roll — равномерный [0..1], от него и размер, и сила (одна и та же величина -> связаны).
        // sizeT смещён к мелочи через sizeBias, но доля «лёгких» рыб берётся по roll,
        // чтобы easyCatchFraction означало ровно ту долю, что задумана.
        float roll = Random.value;
        float sizeT = Mathf.Pow(roll, Mathf.Max(0.1f, sizeBias));
        float sizeMult = Mathf.Lerp(szRange.x, szRange.y, sizeT);

        float strength;
        if (roll < easyCatchFraction)
        {
            // самая мелочь — гарантированный улов стартового гарпуна (постоянный доход,
            // не зависит от прокачки)
            float cap = Mathf.Max(minEff + 0.05f, baseHarpoonStrength * 0.95f);
            float t = roll / Mathf.Max(0.0001f, easyCatchFraction);
            strength = Mathf.Lerp(minEff, cap, t);
        }
        else
        {
            // крупнее рыба — сильнее; strengthBias добавляет разброс на верхнем хвосте
            float t = Mathf.InverseLerp(easyCatchFraction, 1f, roll);
            t = Mathf.Pow(t, Mathf.Max(0.1f, strengthBias));
            float lo = Mathf.Max(minEff, baseHarpoonStrength * 0.95f);
            float jitter = Random.Range(-0.06f, 0.06f) * maxEff;
            strength = Mathf.Clamp(Mathf.Lerp(lo, maxEff, t) + jitter, minEff, maxEff);
        }

        fish.transform.localScale *= sizeMult;

        // --- коллайдер-триггер, подогнанный под спрайт + Fish ---
        FitCollider(fish, isSquare);
        var f = fish.GetComponent<Fish>();
        if (f == null) f = fish.AddComponent<Fish>();
        f.strength = strength;
        f.zoneIndex = zoneIndex;

        // --- вид (для заданий) + оттенок спрайта ---
        f.speciesName = (fishNames != null && fishNames.Length > 0)
            ? fishNames[Random.Range(0, fishNames.Length)]
            : "рыба";
        // тонируем по названию только рыб-заглушек и одиночный fishPrefab;
        // у настоящих видов из species — свои спрайты, их цвет не трогаем
        if (!isSquare && sp == null)
        {
            var srr = fish.GetComponentInChildren<SpriteRenderer>();
            if (srr != null)
            {
                Color tint = SpeciesTint(f.speciesName);
                tint.a = srr.color.a;
                srr.color = tint;
            }
        }

        // --- агрессия: только у видов с галкой alwaysAggressive (конкретные префабы-хищники) ---
        var movement = fish.GetComponent<FishMovement>();
        bool aggressive = AggressionAllowed && movement != null
                          && sp != null && sp.alwaysAggressive;

        var attack = fish.GetComponent<FishAttack>();
        if (aggressive)
        {
            if (attack == null) attack = fish.AddComponent<FishAttack>();
            attack.enabled = true;
            // хищник не ловится гарпуном, поэтому его «сила» = размер влияет на урон и радиус
            attack.aggroRange = Random.Range(aggroRangeRandom.x, aggroRangeRandom.y) * Mathf.Lerp(0.85f, 1.25f, sizeT);
            attack.loseRange = attack.aggroRange + Random.Range(2f, 4f);
            attack.damage = Mathf.RoundToInt(Random.Range(damageRandom.x, damageRandom.y) * Mathf.Lerp(0.7f, 1.6f, sizeT));
            attack.chaseSpeedMultiplier = Random.Range(chaseSpeedRandom.x, chaseSpeedRandom.y);
            f.catchable = false;
        }
        else
        {
            if (attack != null) { attack.enabled = false; Destroy(attack); }
            f.catchable = true;
        }

        // --- маскировка: часть рыб прячется, видна только под фонариком ---
        var camo = fish.GetComponent<FishCamouflage>();
        bool wantCamo = (sp != null && sp.camouflaged)
                        || (movement != null && Random.value < camouflageChance);
        if (wantCamo && camo == null) camo = fish.AddComponent<FishCamouflage>();
        if (!wantCamo && camo != null) { Destroy(camo); camo = null; }
        if (camo != null) camo.enabled = true;
        f.camouflaged = wantCamo;

        // --- реакция на свет ---
        // Хищник не должен реагировать на свет: FishAttack и FishLightReaction оба каждый
        // кадр перехватывают движение через FishMovement.SetChaseTarget/ClearExternalControl,
        // а Update() второго компонента выполняется позже и стирал цель атаки — хищник,
        // "вцепившийся" в игрока (IsEngaged = true), реально к нему не приближался и не кусал,
        // пока освещён фонариком. Поэтому агрессия имеет приоритет над реакцией на свет.
        var light = fish.GetComponent<FishLightReaction>();
        LightReaction lr = aggressive ? LightReaction.None : RollLightReaction();
        if (lr == LightReaction.None)
        {
            if (light != null) light.enabled = false;
        }
        else if (movement != null)
        {
            if (light == null) light = fish.AddComponent<FishLightReaction>();
            light.enabled = true;
            light.mode = lr == LightReaction.Flee
                ? FishLightReaction.ReactionMode.Flee
                : FishLightReaction.ReactionMode.Attract;
        }

        // --- награда: глубже и сильнее -> дороже ---
        int baseValue = sp != null ? sp.baseValue : Mathf.Max(1, f.value);
        float zoneMult = 1f + zoneIndex * valueGrowthPerZone;
        float strengthT = Mathf.InverseLerp(minEff, maxEff, strength);
        float strengthMult = Mathf.Lerp(0.8f, 2.6f, strengthT);
        f.value = Mathf.Max(1, Mathf.RoundToInt(baseValue * zoneMult * strengthMult));

        // --- рыба плавает по всей зоне ---
        if (movement != null)
        {
            movement.limitToArea = true;
            movement.areaCenterIsStart = false;
            movement.areaCenter = transform.position;
            movement.areaSize = areaSize;
            // локальное блуждание — среднего радиуса: рыба исследует свой район, а не носится
            // через всю зону (из-за чего пути пересекаются и рыбы сбиваются в кучу).
            // Разброс по особям, чтобы у стаи не было общего «ритма».
            movement.wanderRadius = Mathf.Clamp(Mathf.Min(areaSize.x, areaSize.y) * 0.22f, 4f, 10f)
                                    * Random.Range(0.8f, 1.25f);
            movement.roamChance = Random.Range(0.25f, 0.45f);
            movement.repathIntervalMin = Random.Range(1.2f, 2f);
            movement.repathIntervalMax = movement.repathIntervalMin + Random.Range(1.5f, 3f);
            movement.avoidCrowding = true;
        }

        fish.transform.SetParent(transform, true);
        return fish;
    }

    private Vector2 PickSpawnPos()
    {
        Vector2 half = areaSize * 0.5f;
        Vector2 center = transform.position;

        Vector2 interior = center + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));

        if (!spawnNearEdges)
            return interior;

        // «приплыла с края»: точка у периметра, но НЕ ровно на нём и НЕ всегда —
        // иначе все рыбы стартуют одной полосой по границе и идут внутрь толпой
        if (Random.value < 0.45f)
            return interior;

        Vector2 edge;
        if (Random.value < 0.5f)
        {
            float x = (Random.value < 0.5f ? -1f : 1f) * Random.Range(half.x * 0.7f, half.x);
            edge = center + new Vector2(x, Random.Range(-half.y, half.y));
        }
        else
        {
            float y = (Random.value < 0.5f ? -1f : 1f) * Random.Range(half.y * 0.7f, half.y);
            edge = center + new Vector2(Random.Range(-half.x, half.x), y);
        }
        return edge;
    }

    private Species PickSpecies()
    {
        if (species == null || species.Length == 0)
            return null;

        float total = 0f;
        foreach (var s in species)
            if (s != null) total += Mathf.Max(0f, s.weight);
        if (total <= 0f)
            return species[0];

        float r = Random.value * total;
        foreach (var s in species)
        {
            if (s == null) continue;
            r -= Mathf.Max(0f, s.weight);
            if (r <= 0f) return s;
        }
        return species[species.Length - 1];
    }

    private LightReaction RollLightReaction()
    {
        float none = Mathf.Clamp01(chanceNoLightReaction);
        float flee = Mathf.Clamp01(chanceFleeLight);
        float r = Random.value;
        if (r < none) return LightReaction.None;
        if (r < none + flee) return LightReaction.Flee;
        return LightReaction.Attract;
    }

    /// <summary>
    /// Ставит рыбе коллайдер-триггер и подгоняет его под реальные границы спрайта.
    /// У части префабов бокс 1×1 не совпадает с рыбой (мелкая рыба с огромным хитбоксом
    /// или крупная с крошечным) — из-за этого гарпун бьёт «по воздуху» или ловит впритык.
    /// </summary>
    private void FitCollider(GameObject fish, bool isSquare)
    {
        var existing = fish.GetComponent<Collider2D>();
        var box = existing as BoxCollider2D;

        if (existing == null)
        {
            box = fish.AddComponent<BoxCollider2D>();
            existing = box;
        }
        existing.isTrigger = true;   // ловля и контактный урон работают через триггеры

        if (isSquare || !fitColliderToSprite || box == null)
            return;

        var srr = fish.GetComponentInChildren<SpriteRenderer>();
        if (srr == null || srr.sprite == null || srr.transform != fish.transform)
            return;   // спрайта нет или он на дочернем объекте со своим смещением — не трогаем

        // bounds спрайта — в локальных единицах, уже с учётом Pixels-Per-Unit и пивота
        Bounds b = srr.sprite.bounds;
        float k = Mathf.Clamp(colliderTightness, 0.1f, 1.5f);
        box.offset = b.center;
        box.size = (Vector2)b.size * k;
    }

    private GameObject MakeSquare(Vector2 pos)
    {
        var go = new GameObject("Fish (block)");
        go.transform.position = pos;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetSquareSprite();
        if (randomColor)
            sr.color = Random.ColorHSV(0f, 1f, 0.5f, 1f, 0.7f, 1f);

        // масштаб (а с ним и сила) выставляется в SpawnOne по squareScaleRange —
        // здесь оставляем 1, чтобы не домножать дважды
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;

        // заглушка тоже должна плавать, а не стоять на месте
        var mv = go.AddComponent<FishMovement>();
        mv.cruiseSpeed = Random.Range(1.6f, 3f);
        mv.facing = FishMovement.FacingMode.None;

        return go;
    }

    /// <summary>Постоянный оттенок по названию вида — чтобы рыбы одного вида были похожи.</summary>
    private static Color SpeciesTint(string speciesName)
    {
        int h = Mathf.Abs((speciesName ?? "рыба").GetHashCode());
        float hue = (h % 360) / 360f;
        return Color.HSVToRGB(hue, 0.5f, 1f);
    }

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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = AggressionAllowed ? new Color(1f, 0.4f, 0.3f, 0.9f) : Color.cyan;
        Gizmos.DrawWireCube(transform.position, new Vector3(areaSize.x, areaSize.y, 0f));
    }
}

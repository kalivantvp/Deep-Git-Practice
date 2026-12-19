using System;
using System.Text;
using UnityEngine;

/// <summary>
/// Отслеживает открытые зоны и открывает барьеры по мере прокачки снаряжения.
/// Барьер 1 открывается, когда КАЖДАЯ ветка улучшений (гарпун / броня / фонарь) доросла до
/// zone1RequiredLevel, барьер 2 — когда каждая доросла до zone2RequiredLevel. При открытии
/// игроку показывается тост (Notice); при каждой покупке — сколько ещё качать до барьера.
///
/// Проверка идёт и по событию UpgradeSystem.OnChanged, и опросом в Update (подстраховка).
/// UnlockZone() остаётся публичной точкой входа — зону можно открыть и вручную из другого кода.
/// </summary>
public class ZoneManager : MonoBehaviour
{
    [Header("Барьеры")]
    [Tooltip("Барьер между стартовой зоной и зоной 1.")]
    public ZoneBarrier barrierToZone1;
    [Tooltip("Барьер между зоной 1 и зоной 2.")]
    public ZoneBarrier barrierToZone2;

    [Tooltip("Индекс самой дальней открытой зоны. 0 — доступна только стартовая зона.")]
    public int unlockedZoneIndex = 0;

    [Header("Условия прокачки")]
    [Tooltip("Пусто — найдётся в сцене автоматически.")]
    public UpgradeSystem upgrades;
    [Tooltip("Минимальный уровень КАЖДОЙ ветки улучшений, чтобы открылся барьер 1.")]
    [Min(1)] public int zone1RequiredLevel = 2;
    [Tooltip("Минимальный уровень КАЖДОЙ ветки улучшений, чтобы открылся барьер 2.")]
    [Min(1)] public int zone2RequiredLevel = 4;

    [Header("Сообщения")]
    [Tooltip("Тост игроку при открытии барьера.")]
    public bool announceUnlocks = true;
    [Tooltip("Тост-подсказка после покупки: сколько ещё качать до барьера.")]
    public bool announceProgress = true;
    [Tooltip("Подробные логи проверки барьеров в консоль.")]
    public bool verboseLog = false;

    [Header("Стенки игрового столба")]
    [Tooltip("Автоматически построить левую/правую стенки на всю глубину зон, " +
             "чтобы игрок не уплывал вбок. Верх/низ стартовой зоны держат барьеры.")]
    public bool buildZoneWalls = true;
    [Tooltip("Центр прямоугольника столба зон (мир).")]
    public Vector2 wallsCenter = new Vector2(0f, -72f);
    [Tooltip("Размер прямоугольника столба: ширина зон × полная глубина (все зоны + запас).")]
    public Vector2 wallsSize = new Vector2(60f, 200f);
    public float wallsThickness = 1.5f;
    [Tooltip("Показывать стенки серым (греybox) или оставить невидимыми коллайдерами.")]
    public bool wallsVisible = false;

    private ZoneWalls walls;

    /// <summary>Аргумент — номер только что открытого барьера (1 или 2).</summary>
    public event Action<int> OnZoneUnlocked;

    private float pollTimer;
    private int lastLevelSum = -1;

    void Start()
    {
        // приводим барьеры к unlockedZoneIndex (вдруг его выставили в инспекторе)
        if (barrierToZone1 != null) barrierToZone1.SetOpen(unlockedZoneIndex >= 1);
        if (barrierToZone2 != null) barrierToZone2.SetOpen(unlockedZoneIndex >= 2);

        BuildWalls();

        if (upgrades == null) upgrades = FindFirstObjectByType<UpgradeSystem>();
        if (upgrades == null)
        {
            Debug.LogWarning("[ZoneManager] UpgradeSystem не найден — барьеры прокачкой не открыть.");
            enabled = false;
            return;
        }

        upgrades.OnChanged += HandleUpgradesChanged;
        Debug.Log($"[ZoneManager] Готов. Барьер 1 — все ветки до ур.{zone1RequiredLevel}, " +
                  $"барьер 2 — до ур.{zone2RequiredLevel}. Сейчас: {LevelsString()}");
        CheckGates(announce: false);
    }

    void OnDestroy()
    {
        if (upgrades != null)
            upgrades.OnChanged -= HandleUpgradesChanged;
    }

    private void BuildWalls()
    {
        if (!buildZoneWalls)
            return;

        walls = FindFirstObjectByType<ZoneWalls>();
        if (walls == null)
        {
            var go = new GameObject("ZoneWalls");
            go.transform.SetParent(transform, false);
            walls = go.AddComponent<ZoneWalls>();
        }

        walls.center = wallsCenter;
        walls.size = wallsSize;
        walls.thickness = wallsThickness;
        walls.showWalls = wallsVisible;
        walls.top = false;      // верх стартовой зоны — барьер (ZoneBarrier)
        walls.bottom = false;   // низ — барьер к зоне 2
        walls.left = true;
        walls.right = true;
        walls.Rebuild();
    }

    // Подстраховка: если событие OnChanged по какой-то причине не долетело — досмотрим опросом.
    void Update()
    {
        pollTimer -= Time.unscaledDeltaTime;
        if (pollTimer > 0f)
            return;
        pollTimer = 0.25f;
        CheckGates(announce: true);
    }

    private void HandleUpgradesChanged()
    {
        CheckGates(announce: true);

        int sum = LevelSum();
        if (announceProgress && lastLevelSum >= 0 && sum > lastLevelSum && NextLockedBarrier != 0)
        {
            string missing = MissingForNextBarrier();
            if (!string.IsNullOrEmpty(missing))
                Notice.Show($"До барьера {NextLockedBarrier}: {missing}", 2.5f);
        }
        lastLevelSum = sum;

        if (verboseLog)
            Debug.Log($"[ZoneManager] прокачка {LevelsString()} — след. барьер {NextLockedBarrier}");
    }

    private void CheckGates(bool announce)
    {
        if (upgrades == null) return;

        if (unlockedZoneIndex < 1 && AllTracksAtLeast(zone1RequiredLevel))
            UnlockZone(1, announce);
        if (unlockedZoneIndex < 2 && AllTracksAtLeast(zone2RequiredLevel))
            UnlockZone(2, announce);
    }

    private bool AllTracksAtLeast(int level)
    {
        var tr = upgrades.Tracks;
        if (tr == null || tr.Count == 0)
            return false;
        foreach (var t in tr)
            if (t.level < level)
                return false;
        return true;
    }

    /// <summary>Уровень, нужный КАЖДОЙ ветке, чтобы открыть барьер с этим номером (1 или 2).</summary>
    public int RequiredLevelForBarrier(int barrierIndex)
        => barrierIndex <= 1 ? zone1RequiredLevel : zone2RequiredLevel;

    /// <summary>Номер ближайшего ещё закрытого барьера (1 или 2); 0 — все открыты.</summary>
    public int NextLockedBarrier => unlockedZoneIndex >= 2 ? 0 : unlockedZoneIndex + 1;

    /// <summary>Открыть зону (1 или 2) и все барьеры до неё. Точка входа для прокачки и ручных вызовов.</summary>
    public void UnlockZone(int zoneIndex) => UnlockZone(zoneIndex, announceUnlocks);

    private void UnlockZone(int zoneIndex, bool announce)
    {
        if (zoneIndex <= unlockedZoneIndex)
            return;

        unlockedZoneIndex = zoneIndex;

        if (zoneIndex >= 1 && barrierToZone1 != null) barrierToZone1.Open();
        if (zoneIndex >= 2 && barrierToZone2 != null) barrierToZone2.Open();

        Debug.Log($"[ZoneManager] Открыт барьер {zoneIndex}.");
        OnZoneUnlocked?.Invoke(zoneIndex);

        if (announce && announceUnlocks)
            Notice.Show($"Барьер {zoneIndex} открыт!\nСнаряжение прокачано — путь вглубь свободен.");
    }

    // ---- инфо для UI и логов ----

    private int LevelSum()
    {
        var tr = upgrades != null ? upgrades.Tracks : null;
        if (tr == null) return 0;
        int s = 0;
        foreach (var t in tr) s += t.level;
        return s;
    }

    /// <summary>Текущие уровни веток, напр. "Г2 · Б1 · Ф0".</summary>
    public string LevelsString()
    {
        var tr = upgrades != null ? upgrades.Tracks : null;
        if (tr == null) return "";
        var sb = new StringBuilder();
        foreach (var t in tr)
        {
            if (sb.Length > 0) sb.Append(" · ");
            sb.Append(ShortName(t.kind)).Append(t.level);
        }
        return sb.ToString();
    }

    /// <summary>Чего не хватает до ближайшего барьера, человекочитаемо. Пусто — условие уже выполнено.</summary>
    public string MissingForNextBarrier()
    {
        var tr = upgrades != null ? upgrades.Tracks : null;
        int b = NextLockedBarrier;
        if (tr == null || b == 0) return "";

        int req = RequiredLevelForBarrier(b);
        var sb = new StringBuilder();
        foreach (var t in tr)
        {
            int need = req - t.level;
            if (need <= 0) continue;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(LongName(t.kind)).Append(" +").Append(need);
        }
        return sb.ToString();
    }

    private static string ShortName(UpgradeKind k) => k switch
    {
        UpgradeKind.Harpoon => "Г",
        UpgradeKind.Armor => "Б",
        UpgradeKind.Light => "Ф",
        _ => "?"
    };

    private static string LongName(UpgradeKind k) => k switch
    {
        UpgradeKind.Harpoon => "гарпун",
        UpgradeKind.Armor => "броня",
        UpgradeKind.Light => "фонарь",
        _ => "?"
    };

    [ContextMenu("Проверить барьеры сейчас")]
    private void ForceCheck() => CheckGates(announce: true);

    [ContextMenu("Открыть барьер 1")]
    private void DebugOpenBarrier1() => UnlockZone(1, true);

    [ContextMenu("Открыть барьер 2")]
    private void DebugOpenBarrier2() => UnlockZone(2, true);
}

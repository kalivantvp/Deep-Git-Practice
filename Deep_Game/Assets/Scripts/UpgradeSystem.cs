using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Три ветки прокачки. Значение bonusPerLevel читается по-разному в зависимости от kind.</summary>
public enum UpgradeKind
{
    /// <summary>Сила гарпуна (HarpoonGun.strength).</summary>
    Harpoon,
    /// <summary>Максимальное HP игрока (PlayerHealth.maxHealth).</summary>
    Armor,
    /// <summary>Радиус фонарика (Flashlight.radius).</summary>
    Light
}

/// <summary>
/// Одна ветка прокачки: текущий уровень, потолок, цена и прибавка к параметру за уровень.
/// Цена следующего уровня растёт геометрически: baseCost * costMultiplier^level.
/// </summary>
[Serializable]
public class UpgradeTrack
{
    public UpgradeKind kind;

    [Min(0)] public int level;
    [Min(1)] public int maxLevel = 6;

    [Tooltip("Цена первого уровня.")]
    [Min(1)] public int baseCost = 50;
    [Tooltip("Во сколько раз дорожает каждый следующий уровень.")]
    [Min(1f)] public float costMultiplier = 1.7f;

    [Tooltip("Прибавка к параметру за уровень: сила гарпуна / макс. HP / радиус света.")]
    public float bonusPerLevel = 1f;

    public bool IsMaxed => level >= maxLevel;

    /// <summary>Цена следующего уровня. Если ветка на потолке — 0.</summary>
    public int NextCost => IsMaxed ? 0 : Mathf.RoundToInt(baseCost * Mathf.Pow(costMultiplier, level));

    /// <summary>Суммарная прибавка на указанном уровне (0 на нулевом).</summary>
    public float BonusForLevel(int lvl) => Mathf.Max(0, lvl) * bonusPerLevel;

    public float TotalBonus => BonusForLevel(level);
}

/// <summary>
/// Система мотивации: за каждую пойманную рыбу игрок получает монеты (см. HarpoonGun +
/// PlayerWallet), а здесь их тратит на улучшения — гарпун бьёт сильнее, броня даёт больше HP,
/// фонарь светит дальше. Вешается на игрока рядом с HarpoonGun / PlayerHealth / Flashlight.
///
/// Ссылки на компоненты можно не заполнять — они находятся автоматически. При старте система
/// запоминает «базовые» значения параметров и дальше пересчитывает их как база + бонус ветки,
/// поэтому её можно безопасно снимать/сбрасывать.
/// </summary>
[DisallowMultipleComponent]
public class UpgradeSystem : MonoBehaviour
{
    [Header("Ссылки (пусто — найдём сами)")]
    public PlayerWallet wallet;
    public HarpoonGun harpoon;
    public PlayerHealth health;
    public Flashlight flashlight;

    [Header("Ветки прокачки")]
    public UpgradeTrack harpoonTrack = new UpgradeTrack
        { kind = UpgradeKind.Harpoon, maxLevel = 6, baseCost = 85, costMultiplier = 1.9f, bonusPerLevel = 0.75f };
    public UpgradeTrack armorTrack = new UpgradeTrack
        { kind = UpgradeKind.Armor, maxLevel = 6, baseCost = 80, costMultiplier = 1.8f, bonusPerLevel = 25f };
    public UpgradeTrack lightTrack = new UpgradeTrack
        { kind = UpgradeKind.Light, maxLevel = 6, baseCost = 65, costMultiplier = 1.75f, bonusPerLevel = 1.2f };

    [Header("Прочее")]
    [Tooltip("Сохранять уровни между запусками (PlayerPrefs).")]
    public bool persist = false;
    public string saveKey = "deep.upgrades";
    [Tooltip("Само создать экранное меню магазина (клавиша Tab).")]
    public bool autoCreateShopUI = true;

    /// <summary>Летит после любой покупки/сброса — для UI.</summary>
    public event Action OnChanged;

    private UpgradeTrack[] tracks;
    private float baseHarpoonStrength;
    private int baseMaxHealth;
    private float baseLightRadius;

    public IReadOnlyList<UpgradeTrack> Tracks => tracks;

    void Awake()
    {
        tracks = new[] { harpoonTrack, armorTrack, lightTrack };

        if (wallet == null) wallet = GetComponent<PlayerWallet>();
        if (wallet == null) wallet = GetComponentInParent<PlayerWallet>();
        if (wallet == null) wallet = gameObject.AddComponent<PlayerWallet>();

        if (harpoon == null) harpoon = GetComponent<HarpoonGun>();
        if (harpoon == null) harpoon = FindFirstObjectByType<HarpoonGun>();

        if (health == null) health = GetComponent<PlayerHealth>();
        if (health == null) health = GetComponentInParent<PlayerHealth>();

        if (flashlight == null) flashlight = GetComponent<Flashlight>();
        if (flashlight == null) flashlight = FindFirstObjectByType<Flashlight>();

        baseHarpoonStrength = harpoon != null ? harpoon.strength : 1f;
        baseMaxHealth = health != null ? health.maxHealth : 100;
        baseLightRadius = flashlight != null ? flashlight.radius : 5f;
    }

    void Start()
    {
        if (persist) Load();
        ApplyAll(healToFull: true);

        if (autoCreateShopUI
            && GetComponentInChildren<UpgradeShopUI>(true) == null
            && FindFirstObjectByType<UpgradeShopUI>() == null)
        {
            var uiGo = new GameObject("UpgradeShopUI");
            uiGo.transform.SetParent(transform, false);
            uiGo.AddComponent<UpgradeShopUI>().Bind(this, wallet);
        }

        OnChanged?.Invoke();
    }

    public UpgradeTrack GetTrack(UpgradeKind kind)
    {
        foreach (var t in tracks)
            if (t.kind == kind)
                return t;
        return null;
    }

    /// <summary>Хватает ли денег на следующий уровень этой ветки (и не на потолке ли она).</summary>
    public bool CanBuy(UpgradeKind kind)
    {
        var t = GetTrack(kind);
        return t != null && !t.IsMaxed && wallet != null && wallet.Money >= t.NextCost;
    }

    /// <summary>Купить следующий уровень. false — потолок или не хватило монет.</summary>
    public bool TryBuy(UpgradeKind kind)
    {
        var t = GetTrack(kind);
        if (t == null || t.IsMaxed || wallet == null)
            return false;

        int cost = t.NextCost;
        if (!wallet.TrySpend(cost))
            return false;

        t.level++;
        ApplyTrack(t, healToFull: false);
        if (persist) Save();

        Debug.Log($"[Upgrade] {kind} -> ур.{t.level}/{t.maxLevel} (списано {cost})");
        OnChanged?.Invoke();
        return true;
    }

    private void ApplyAll(bool healToFull)
    {
        foreach (var t in tracks)
            ApplyTrack(t, healToFull);
    }

    private void ApplyTrack(UpgradeTrack t, bool healToFull)
    {
        switch (t.kind)
        {
            case UpgradeKind.Harpoon:
                if (harpoon != null)
                    harpoon.strength = baseHarpoonStrength + t.TotalBonus;
                break;

            case UpgradeKind.Armor:
                if (health != null)
                {
                    int newMax = Mathf.Max(1, baseMaxHealth + Mathf.RoundToInt(t.TotalBonus));
                    int delta = newMax - health.maxHealth;
                    health.maxHealth = newMax;
                    // покупка брони сразу даёт ровно прибавленное HP; на старте — доливаем до полного
                    if (delta > 0) health.Heal(healToFull ? newMax : delta);
                }
                break;

            case UpgradeKind.Light:
                if (flashlight != null)
                {
                    flashlight.radius = baseLightRadius + t.TotalBonus;
                    flashlight.RefreshLightSettings();
                }
                break;
        }
    }

    // ---- превью параметров для UI ----

    public string StatName(UpgradeKind kind) => kind switch
    {
        UpgradeKind.Harpoon => "Сила",
        UpgradeKind.Armor => "Макс. HP",
        UpgradeKind.Light => "Радиус",
        _ => ""
    };

    /// <summary>Во что превратится параметр ветки на указанном уровне (как строка для UI).</summary>
    public string StatValue(UpgradeKind kind, int level)
    {
        var t = GetTrack(kind);
        if (t == null) return "";

        return kind switch
        {
            UpgradeKind.Harpoon => (baseHarpoonStrength + t.BonusForLevel(level)).ToString("0.##"),
            UpgradeKind.Armor => (baseMaxHealth + Mathf.RoundToInt(t.BonusForLevel(level))).ToString(),
            UpgradeKind.Light => (baseLightRadius + t.BonusForLevel(level)).ToString("0.#"),
            _ => ""
        };
    }

    // ---- сохранение ----

    public void Save()
    {
        foreach (var t in tracks)
            PlayerPrefs.SetInt($"{saveKey}.{t.kind}", t.level);
        PlayerPrefs.Save();
    }

    public void Load()
    {
        foreach (var t in tracks)
            t.level = Mathf.Clamp(PlayerPrefs.GetInt($"{saveKey}.{t.kind}", 0), 0, t.maxLevel);
    }

    [ContextMenu("Сбросить прокачку")]
    public void ResetProgress()
    {
        foreach (var t in tracks)
        {
            t.level = 0;
            if (persist) PlayerPrefs.DeleteKey($"{saveKey}.{t.kind}");
        }
        ApplyAll(healToFull: false);
        OnChanged?.Invoke();
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Хранит, какие виды рыб игрок хотя бы раз поймал за всё время — не за один заплыв.
/// Ключ вида — тот же, что у FishCodex (FishCodex.KeyFor), поэтому карточка улова,
/// энциклопедия (FishEncyclopediaUI) и этот прогресс всегда говорят об одном и том же виде.
/// Хранится в PlayerPrefs, поэтому переживает и перезапуск сцены (смерть/"начать заново"
/// в GameMenu), и полный перезапуск игры.
/// </summary>
public static class FishCodexProgress
{
    private const string PrefsKey = "FishCodex.Caught";
    private const char Separator = '|';

    private static HashSet<string> caught;

    /// <summary>Был ли этот вид пойман хотя бы раз.</summary>
    public static bool IsCaught(string key)
    {
        EnsureLoaded();
        return !string.IsNullOrEmpty(key) && caught.Contains(key);
    }

    /// <summary>Отмечает вид как пойманный. Ничего не делает, если он уже был отмечен раньше.</summary>
    public static void MarkCaught(string key)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsureLoaded();
        if (caught.Add(key))
            Save();
    }

    private static void EnsureLoaded()
    {
        if (caught != null)
            return;

        caught = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

        string raw = PlayerPrefs.GetString(PrefsKey, "");
        if (string.IsNullOrEmpty(raw))
            return;

        foreach (var key in raw.Split(Separator))
            if (!string.IsNullOrEmpty(key))
                caught.Add(key);
    }

    private static void Save()
    {
        PlayerPrefs.SetString(PrefsKey, string.Join(Separator.ToString(), caught));
        PlayerPrefs.Save();
    }
}

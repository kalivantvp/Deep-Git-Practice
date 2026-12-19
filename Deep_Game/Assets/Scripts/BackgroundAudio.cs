using UnityEngine;

/// <summary>
/// Фоновые звуки (музыка + эмбиент), которые сами стартуют при запуске игры
/// (RuntimeInitializeOnLoadMethod срабатывает автоматически при входе в Play, ещё до Start()
/// любого объекта на сцене) и играют по кругу до конца игровой сессии.
/// Ничего вручную в сцене настраивать не нужно — просто положить .cs сюда и .mp3 в
/// Assets/Resources/Audio/, и всё подхватится само.
/// </summary>
public static class GameAudioBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        // AfterSceneLoad срабатывает при КАЖДОЙ загрузке сцены, включая перезапуск после
        // смерти (PlayerHealth.reloadSceneOnDeath / GameMenu.Restart) — без этой проверки
        // на каждый такой перезапуск плодился новый DontDestroyOnLoad-объект со своими
        // зацикленными AudioSource, и музыка с эмбиентом накладывались друг на друга.
        // GameAudioBootstrap — обычный static class (не MonoBehaviour), поэтому
        // FindFirstObjectByType нужно квалифицировать через Object явно.
        if (Object.FindFirstObjectByType<BackgroundAudioPlayer>() != null)
            return;

        var go = new GameObject("Background Audio (авто)");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<BackgroundAudioPlayer>();
    }
}

public class BackgroundAudioPlayer : MonoBehaviour
{
    [Tooltip("Фоновая музыка. Должна быть еле слышна — она просто создаёт настроение.")]
    [Range(0f, 1f)] public float musicVolume = 0.1f;

    [Tooltip("Эмбиент-звук (шум/бульканье воды и т.п.), тоже играет по кругу на фоне.")]
    [Range(0f, 1f)] public float ambientVolume = 0.15f;

    void Awake()
    {
        PlayLoop("Audio/BackgroundMusic", musicVolume);
        PlayLoop("Audio/AmbientLoop", ambientVolume);
    }

    private void PlayLoop(string resourcePath, float volume)
    {
        var clip = Resources.Load<AudioClip>(resourcePath);
        if (clip == null)
        {
            Debug.LogWarning($"[BackgroundAudioPlayer] Не найден звуковой клип: Resources/{resourcePath}.mp3");
            return;
        }

        var src = gameObject.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = volume;
        src.Play();
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Пушка-гарпун на лодке. Прицел — мышью, выстрел — пробел.
/// Параметры вынесены наружу: позже их будет менять система прокачки.
/// </summary>
public class HarpoonGun : MonoBehaviour
{
    [Header("Ссылки")]
    [Tooltip("Необязательно. Если пусто — гарпун собирается в рантайме.")]
    public Harpoon harpoonPrefab;
    [Tooltip("Откуда вылетает гарпун. Если пусто — из этого объекта.")]
    public Transform firePoint;
    public PlayerWallet wallet;

    [Header("Параметры гарпуна (потом прокачка)")]
    public float maxDistance = 6f;
    public float extendSpeed = 22f;
    public float retractSpeed = 16f;
    [Tooltip("Сила гарпуна. Рыбу с большей силой сопротивления (Fish.strength) он не удержит.")]
    public float strength = 1f;

    [Header("Звук")]
    [Tooltip("Звук выстрела гарпуна. Если не назначить вручную — подхватится автоматически из Resources/Audio/HarpoonShot.")]
    public AudioClip fireSound;
    [Range(0f, 1f)]
    public float fireVolume = 1f;

    private Harpoon active;
    private Camera cam;
    private AudioSource audioSource;

    void Awake()
    {
        cam = Camera.main;
        if (firePoint == null)
            firePoint = transform;
        if (wallet == null)
            wallet = GetComponent<PlayerWallet>();
        if (wallet == null)
        {
            wallet = gameObject.AddComponent<PlayerWallet>();
            Debug.Log("[HarpoonGun] PlayerWallet не найден — добавил автоматически.");
        }

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;

        if (fireSound == null)
            fireSound = Resources.Load<AudioClip>("Audio/HarpoonShot");
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame)
            Fire();
    }

    private void Fire()
    {
        if (active != null)          // один гарпун за раз (потом прокачка снимет лимит)
            return;

        if (audioSource != null && fireSound != null)
            audioSource.PlayOneShot(fireSound, fireVolume);

        Vector2 aim = GetMouseWorld() - (Vector2)firePoint.position;
        if (aim.sqrMagnitude < 0.0001f)
            aim = firePoint.right;

        if (harpoonPrefab != null)
        {
            active = Instantiate(harpoonPrefab, firePoint.position, Quaternion.identity);
        }
        else
        {
            var go = new GameObject("Harpoon");
            go.transform.position = firePoint.position;
            go.AddComponent<LineRenderer>();
            active = go.AddComponent<Harpoon>();
        }

        active.Launch(firePoint, aim, maxDistance, extendSpeed, retractSpeed, strength, OnHarpoonReturned);
    }

    private void OnHarpoonReturned(Harpoon.Outcome outcome, Fish fish, Vector3 worldPos)
    {
        active = null;

        switch (outcome)
        {
            case Harpoon.Outcome.Caught:
                wallet.Add(fish.value);
                MissionSystem.ReportCatch(fish);
                Notice.ShowAt($"Рыба поймана!  +{fish.value}", worldPos, new Color(0.55f, 1f, 0.55f));

                // Карточка "название + описание" справа сверху — только для реально пойманной рыбы.
                var info = FishCodex.Get(fish.gameObject, fish.speciesName);
                Notice.ShowFish(info.Title, info.Description, fish.value);

                // Отмечает вид как открытый в энциклопедии (Q) — там вместо "???" появится картинка и название.
                FishCodexProgress.MarkCaught(FishCodex.KeyFor(fish.gameObject));

                Destroy(fish.gameObject);
                break;

            case Harpoon.Outcome.BrokeFree:
                Notice.ShowAt("Рыба сорвалась!", worldPos, new Color(1f, 0.55f, 0.4f));
                break;

            case Harpoon.Outcome.TooStrong:
                Notice.ShowAt("Рыба слишком сильная!", worldPos, new Color(1f, 0.4f, 0.35f));
                break;

            // Harpoon.Outcome.ReturnedEmpty — промах, ничего не показываем
        }
    }

    private Vector2 GetMouseWorld()
    {
        if (cam == null)
            cam = Camera.main;

        Vector2 screen = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        Vector3 world = cam.ScreenToWorldPoint(
            new Vector3(screen.x, screen.y, Mathf.Abs(cam.transform.position.z)));
        return world;
    }

    void OnDrawGizmosSelected()
    {
        Vector3 p = firePoint != null ? firePoint.position : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(p, maxDistance);
    }
}

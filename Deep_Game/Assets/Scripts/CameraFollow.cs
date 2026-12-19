using UnityEngine;

/// <summary>
/// Камера следует за игроком и держит его в центре кадра.
/// Работает в LateUpdate — уже после FixedUpdate, где PlayerMovement двигает Rigidbody2D.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Цель")]
    [Tooltip("За кем следовать. Если пусто — ищется по тегу, затем по PlayerMovement в сцене.")]
    public Transform target;
    [Tooltip("Тег игрока для автопоиска цели.")]
    public string targetTag = "Player";

    [Header("Следование")]
    [Tooltip("Смещение камеры относительно цели (Z обычно -10, чтобы видеть спрайты на Z=0).")]
    public Vector3 offset = new Vector3(0f, 0f, -10f);
    [Tooltip("Плавность следования: 0 — камера жёстко приклеена к цели, больше — мягче, с запаздыванием.")]
    public float smoothTime = 0.15f;

    private Vector3 velocity;

    void Start()
    {
        if (target == null)
            AcquireTarget();
    }

    void LateUpdate()
    {
        if (target == null)
        {
            AcquireTarget();
            if (target == null)
                return;
        }

        Vector3 desired = target.position + offset;

        if (smoothTime <= 0f)
            transform.position = desired;
        else
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
    }

    private void AcquireTarget()
    {
        GameObject go = null;

        if (!string.IsNullOrEmpty(targetTag))
        {
            try { go = GameObject.FindGameObjectWithTag(targetTag); }
            catch { go = null; }   // такого тега нет в проекте — не страшно
        }

        if (go == null)
        {
            var pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null)
                go = pm.gameObject;
        }

        if (go != null)
            target = go.transform;
    }
}

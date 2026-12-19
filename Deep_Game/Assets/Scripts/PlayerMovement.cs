using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    public float moveSpeed = 5f;
    public Rigidbody2D rb;

    [Header("Звук")]
    [Tooltip("Зацикленный звук плавания/движения в воде. Играет, пока игрок реально движется. Если не назначить вручную — подхватится автоматически из Resources/Audio/PlayerSwim.")]
    public AudioClip swimSound;
    [Range(0f, 1f)]
    public float swimVolume = 0.5f;

    private Vector2 moveDirection;
    private AudioSource audioSource;

    void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        if (swimSound == null)
            swimSound = Resources.Load<AudioClip>("Audio/PlayerSwim");

        audioSource.clip = swimSound;
        audioSource.loop = true;
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = swimVolume;
    }

    void Update()
    {
        ProcessInputs();
        UpdateSwimSound();
    }

    private void UpdateSwimSound()
    {
        if (audioSource == null || audioSource.clip == null)
            return;

        bool moving = moveDirection.sqrMagnitude > 0.01f;
        if (moving && !audioSource.isPlaying)
            audioSource.Play();
        else if (!moving && audioSource.isPlaying)
            audioSource.Stop();
    }

    void FixedUpdate()
    {
        Move();
    }

    void ProcessInputs()
    {
        var kb = Keyboard.current;
        if (kb == null)
        {
            moveDirection = Vector2.zero;
            return;
        }

        float moveX = 0f;
        float moveY = 0f;

        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveX -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveX += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveY -= 1f;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveY += 1f;

        moveDirection = new Vector2(moveX, moveY).normalized;
    }

    private void Move()
    {
        rb.linearVelocity = moveDirection * moveSpeed;
    }
}

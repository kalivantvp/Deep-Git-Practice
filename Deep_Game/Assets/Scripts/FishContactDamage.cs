using UnityEngine;

public class FishContactDamage : MonoBehaviour
{
    public int damage = 10;

    void OnTriggerEnter2D(Collider2D other)
    {
        TryDamage(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        TryDamage(other);
    }

    private void TryDamage(Collider2D other)
    {
        var damageable = other.GetComponent<IDamageable>();
        if (damageable == null)
            return;

        damageable.TakeDamage(damage, transform.position);
    }
}
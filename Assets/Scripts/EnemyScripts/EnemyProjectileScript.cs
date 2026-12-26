using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyProjectileScript : MonoBehaviour
{
    private static readonly WaitForSeconds LifeWait = new(8f);

    private float _damage;
    private Rigidbody2D _rb;
    private Coroutine _lifeCoroutine;

    public Rigidbody2D Body => _rb;

    public void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
    }

    public void InitializeProjectile(float damage)
    {
        _damage = damage;

        if (_lifeCoroutine != null)
            StopCoroutine(_lifeCoroutine);

        if (gameObject.activeInHierarchy)
            _lifeCoroutine = StartCoroutine(LifeTimerCoroutine());
    }

    private IEnumerator LifeTimerCoroutine()
    {
        yield return LifeWait;
        Deactivate();
    }

    public void Deactivate()
    {
        if (_lifeCoroutine != null)
        {
            StopCoroutine(_lifeCoroutine);
            _lifeCoroutine = null;
        }

        PooledObject.ReleaseOrDeactivate(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        TryHitPlayer(collision);
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        TryHitPlayer(collision);
    }

    private void TryHitPlayer(Collider2D collision)
    {
        if (!collision.CompareTag("Player"))
            return;

        PlayerScript playerScript = PlayerScript.Instance != null ? PlayerScript.Instance : collision.GetComponent<PlayerScript>();
        if (playerScript == null || playerScript.IsPaused || playerScript.IsDead)
            return;

        playerScript.TakeHit(_damage);
        Deactivate();
    }
}

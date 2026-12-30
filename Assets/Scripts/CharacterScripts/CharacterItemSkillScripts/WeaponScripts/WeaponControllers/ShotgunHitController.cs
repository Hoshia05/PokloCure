using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShotgunHitController : ItemController
{
    private float _radius = 10f;
    private readonly List<Collider2D> _hitBuffer = new List<Collider2D>(256);
    private ContactFilter2D _enemyFilter;
    private bool _filterReady;

    protected override void Launch()
    {
        base.Launch();


        //GameObject projectile = Instantiate(ItemData.ProjectileItemPrefab, transform);

        InstantiateProjectile();

        Shockwave();

    }

    private void Shockwave()
    {
        if (!_filterReady)
        {
            _enemyFilter = ContactFilter2D.noFilter;
            _enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
            _filterReady = true;
        }

        Vector2 playerPosition = transform.position;
        int hitCount = Physics2D.OverlapCircle(playerPosition, _radius, _enemyFilter, _hitBuffer);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D enemy = _hitBuffer[i];
            if (enemy != null && enemy.CompareTag("Enemy") && enemy.TryGetComponent(out EnemyScript enemyScript))
            {
                enemyScript.TakeDamage(_currentDamage, _currentKnockbackValue);
            }
        }
    }

    protected override void Level2Effect()
    {
        IncreaseKnockBack(0.5f);
    }

    protected override void Level3Effect()
    {
        IncreaseDamagePercentage(0.5f);
    }

    protected override void Level4Effect()
    {
        DecreaseCooldownPercentage(0.3f);
    }
    protected override void Level5Effect()
    {
        _radius = 20f;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.blue ;
        Gizmos.DrawWireSphere(transform.position, _radius);
    }
}

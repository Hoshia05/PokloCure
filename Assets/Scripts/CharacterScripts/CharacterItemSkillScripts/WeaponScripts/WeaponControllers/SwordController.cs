using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SwordController : ItemController
{
    private readonly List<Collider2D> _hitBuffer = new List<Collider2D>(128);
    private ContactFilter2D _enemyFilter;
    private bool _filterReady;

    protected override void Launch()
    {
        base.Launch();

        //GameObject projectile = Instantiate(ItemData.ProjectileItemPrefab, transform);

        //ItemBehaviour projectileBehaviour = projectile.GetComponent<ItemBehaviour>();
        //projectileBehaviour.InitializeValue(this, _currentDamage, _currentDeathtime, _currentPierce, _currentSpeed, CurrentLevel, _currentSizeScale, _currentKnockbackValue);


        ItemBehaviour projectileBehaviour = InstantiateProjectile();

        Vector2 AttackDirection = FindClosestEnemy();

        float angle = Mathf.Atan2(AttackDirection.y, AttackDirection.x) * Mathf.Rad2Deg;
        projectileBehaviour.transform.rotation = Quaternion.Euler(new Vector3(0, 0, angle));

    }

    private Vector2 FindClosestEnemy()
    {
        if (!_filterReady)
        {
            _enemyFilter = ContactFilter2D.noFilter;
            _enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
            _filterReady = true;
        }

        Vector3 origin = transform.position;
        int hitCount = Physics2D.OverlapCircle(origin, 10f, _enemyFilter, _hitBuffer);

        EnemyScript BestEnemy = null;
        float CurrentClosestSqrDistance = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D collider = _hitBuffer[i];
            if (collider == null || !collider.CompareTag("Enemy") || !collider.TryGetComponent(out EnemyScript eScript))
                continue;

            float sqrDistance = (collider.transform.position - origin).sqrMagnitude;

            if (BestEnemy == null || BestEnemy.EClass < eScript.EClass || (BestEnemy.EClass == eScript.EClass && sqrDistance <= CurrentClosestSqrDistance))
            {
                BestEnemy = eScript;
                CurrentClosestSqrDistance = sqrDistance;
            }
        }

        if (BestEnemy == null)
            return PlayerControl.Instance.PlayerLineOfSight;

        return (BestEnemy.transform.position - origin).normalized;
    }

    protected override void Level2Effect()
    {
        IncreaseDamagePercentage(0.1f);
    }

    protected override void Level3Effect()
    {
        AddPierceLimit(9999);
    }
    protected override void Level4Effect()
    {
        IncreaseKnockBack(0.5f);
    }

    protected override void Level5Effect()
    {
        DecreaseCooldownPercentage(0.15f);
    }
}

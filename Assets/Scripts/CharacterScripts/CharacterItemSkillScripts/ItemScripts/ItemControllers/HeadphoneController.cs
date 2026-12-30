using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HeadphoneController : ItemController
{
    public float NegateChance = 0.15f;

    private readonly List<Collider2D> _hitBuffer = new List<Collider2D>(128);
    private ContactFilter2D _enemyFilter;
    private bool _filterReady;


    protected void Start()
    {
        PlayerScript.Instance.OnDamageTakenBool += TriggerNegation;
    }

    protected override void Update()
    {
    }

    private bool TriggerNegation()
    {
        int randomValue = GameManager.Instance.Rand.Next(1, 100);

        if (randomValue < NegateChance * 100) 
        {

            Shockwave();
            return true;
        }

        return false;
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
        float radius = 5f;

        int hitCount = Physics2D.OverlapCircle(playerPosition, radius, _enemyFilter, _hitBuffer);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D enemy = _hitBuffer[i];
            if (enemy != null && enemy.CompareTag("Enemy") && enemy.TryGetComponent(out EnemyScript enemyScript))
            {
                enemyScript.KnockbackEnemy(transform.position, 7f);
            }
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (PlayerScript.Instance != null)
            PlayerScript.Instance.OnDamageTakenBool -= TriggerNegation;
    }

    protected override void Level2Effect()
    {
        NegateChance = 0.2f;
    }

    protected override void Level3Effect()
    {
        NegateChance = 0.25f;
    }

    protected override void Level4Effect()
    {
        NegateChance = 0.3f;
    }
    protected override void Level5Effect()
    {
        NegateChance = 0.35f;
    }

}

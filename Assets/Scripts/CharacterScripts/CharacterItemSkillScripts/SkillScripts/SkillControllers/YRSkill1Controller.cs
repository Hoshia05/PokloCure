using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class YRSkill1Controller : ItemController
{
    private float buffValue = 0.05f;
    private float buffTime = 15f;

    private float _launchForce = 10f;

    private readonly List<Collider2D> _hitBuffer = new List<Collider2D>(256);
    private ContactFilter2D _enemyFilter;
    private bool _filterReady;

    protected override void Awake()
    {
        base.Awake();

        _maxStack = 3;

        PlayerScript.Instance.onEatBurger.AddListener(onEatBurger);
    }

    protected override void Update()
    {
    }

    private void onEatBurger()
    {
        if(_buffStack < _maxStack)
        {
            StartCoroutine(BurgerBuff());
        }

        BurgerShockwave();
    }

    IEnumerator BurgerBuff()
    {
        _buffStack++;

        _buff.AttackMultiplierBuff = buffValue * _buffStack;

        UpdateBuff();

        float remaining = buffTime;
        while (remaining > 0f)
        {
            remaining -= Time.deltaTime;
            yield return null;
        }

        _buffStack--;

        _buff.AttackMultiplierBuff = buffValue * _buffStack;

        UpdateBuff();
    }

    private void BurgerShockwave()
    {
        if (!_filterReady)
        {
            _enemyFilter = ContactFilter2D.noFilter;
            _enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
            _filterReady = true;
        }

        Vector2 playerPosition = transform.position;
        float radius = 10f;

        // CircleCastAll은 거리 기본값이 무한대라 위쪽 전체를 훑는다. 반경 안의 Enemy 레이어만 무할당으로 검사한다.
        int hitCount = Physics2D.OverlapCircle(playerPosition, radius, _enemyFilter, _hitBuffer);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D enemy = _hitBuffer[i];
            if (enemy != null && enemy.CompareTag("Enemy") && enemy.TryGetComponent(out EnemyScript enemyScript))
            {
                Vector2 enemyPosition = enemy.transform.position;
                Vector2 launchVector = (enemyPosition - playerPosition).normalized;
                enemyScript.Launch(launchVector * _launchForce);
            }
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (PlayerScript.Instance != null)
            PlayerScript.Instance.onEatBurger.RemoveListener(onEatBurger);
    }


    protected override void LevelUpEffect()
    {
        if (_buffStack > 0)
        {
            _buff.AttackMultiplierBuff = buffValue * _buffStack;
            UpdateBuff();
        }
    }

    protected override void Level2Effect()
    {
        buffValue = 0.07f;
        _launchForce = 25f;
    }

    protected override void Level3Effect()
    {
        buffValue = 0.1f;
        _launchForce = 40f;
    }
}

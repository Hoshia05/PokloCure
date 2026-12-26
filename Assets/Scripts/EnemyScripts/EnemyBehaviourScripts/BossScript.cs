using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BossScript : EnemyScript
{
    protected override bool IsPriorityHitSfx => true;

    // Start is called before the first frame update
    public override void CheckDeath()
    {
        if (_currentHP <= 0 && !_isDying)
        {
            _isDying = true;
            StopActiveCombatCoroutines();
            StartCoroutine(KillBoss());
        }
    }

    protected IEnumerator KillBoss()
    {
        StageManager.Instance.UpdateKill(_enemyData.EnemyScore);
        _collider.enabled = false;

        yield return DeathDelayWait;

        _currentMovementSpeed = 0;
        Color originalColor = SpriteRenderer.color;

        float elapsedTime = 0f;

        while (elapsedTime < 0.5f)
        {
            float alpha = Mathf.Lerp(originalColor.a, 0f, elapsedTime / 0.5f);

            SpriteRenderer.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);

            elapsedTime += Time.deltaTime;

            yield return null;
        }

        SpriteRenderer.color = Color.white;

        StageManager.Instance.GetEXPItemFromPool(transform.position, _dropExpValue);

        //버거소환
        DropBurger();
        //다이아소환
        DropDiamond();
        //아이템상자 소환
        Instantiate(GameManager.Instance.TreasureBoxPrefab, RandomNearPosition(), Quaternion.identity);

        Destroy(gameObject);
        StageManager.Instance.CurrentEnemyCount--;
        StageManager.Instance.onEnemyKilled.Invoke();   // kill-based buffs (BTSkill1) count boss kills too

    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChaseState: IEnemyState
{
    private EnemyFSM _enemyFSM;
    private EnemyScript _enemyScript;

    public ChaseState(EnemyFSM fsm, EnemyScript enemyScript)
    {
        _enemyFSM = fsm;
        _enemyScript = enemyScript;
    }

    public void EnterState()
    {

    }

    public void UpdateState()
    {
        // 플레이어가 죽어서 파괴된 뒤에는 추적을 멈춘다 (MissingReferenceException 방지)
        if (StageManager.Instance == null || StageManager.Instance.CurrentPlayer == null)
            return;

        Vector2 enemyPos = _enemyFSM.transform.position;
        Vector2 playerPos = _enemyScript.PlayerPosition;
        float attackRange = _enemyScript.RangedAttackDistance;

        if (attackRange > 0f && (playerPos - enemyPos).sqrMagnitude < attackRange * attackRange)
        {
            _enemyFSM.TransitionToState(_enemyFSM.AttackState);
        }
        else if (_enemyScript.IsStunned)
        {
            _enemyFSM.transform.position = _enemyScript.FreezePosition;
        }
        else if (!_enemyScript.IsPatternSpawn)
        {
            float step = _enemyScript.CurrentMovementSpeed * Time.deltaTime;
            _enemyFSM.transform.position = Vector2.MoveTowards(enemyPos, playerPos, step);
        }
    }

    public void ExitState()
    {

    }
}

public class AttackState : IEnemyState
{
    private EnemyFSM _enemyFSM;
    private EnemyScript _enemyScript;
    private float _attackDuration;
    private float _timer;

    public AttackState(EnemyFSM fsm, EnemyScript enemyScript)
    {
        _enemyFSM = fsm;
        _enemyScript = enemyScript;
        _attackDuration = _enemyScript.RangedAttackCooltime;
    }

    public void EnterState()
    {
        _timer = 0;
        _enemyScript.ConductRangedAttack();
    }

    public void UpdateState()
    {
        if (StageManager.Instance == null || StageManager.Instance.CurrentPlayer == null)
            return;

        if (_enemyScript.IsStunned)
        {
            _enemyFSM.transform.position = _enemyScript.FreezePosition;
            return;
        }

        _timer += Time.deltaTime;

        if (_timer >= _attackDuration)
        {
            // Transition back to chase state
            _enemyFSM.TransitionToState(_enemyFSM.ChaseState);
        }
    }

    public void ExitState()
    {

    }
}

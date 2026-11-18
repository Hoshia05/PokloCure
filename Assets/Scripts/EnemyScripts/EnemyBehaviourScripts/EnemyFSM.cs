using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemyFSM : MonoBehaviour
{
    private EnemyScript _enemyScript;
    private IEnemyState currentState;

    public IEnemyState ChaseState;
    public IEnemyState AttackState;

    private void Awake()
    {
        _enemyScript = GetComponent<EnemyScript>();
    }

    private void Start()
    {
        ChaseState = new ChaseState(this, _enemyScript);
        AttackState = new AttackState(this, _enemyScript);

        currentState = ChaseState;
    }

    public void Tick()
    {
        if (currentState != null)
            currentState.UpdateState();
    }

    public void ResetState()
    {
        if (ChaseState != null)
            currentState = ChaseState;
    }

    public void TransitionToState(IEnemyState nextState)
    {
        // Transition to the new state
        currentState.ExitState();
        currentState = nextState;
        currentState.EnterState();
    }
}

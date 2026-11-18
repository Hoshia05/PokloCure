using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

public class ExpItemScript : FieldItemBase
{
    [SerializeField]
    private float _expValue = 0;

    private Collider2D _collider;

    private void Awake()
    {
        _collider = GetComponent<Collider2D>();
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerScript script = PlayerScript.Instance;

            if(script != null && !script.IsPaused)
            {
                script.GainEXP(_expValue);
                Deactivate();

                SoundFXManager.Instance.PlaySoundFXClip(_obtainSound, transform, 0.2f);
            }
        }
    }

    public void Deactivate()
    {
        isPicked = false;
        PooledObject.ReleaseOrDeactivate(gameObject);
    }

    public void Activate(float expValue)
    {
        gameObject.SetActive(true);
        _expValue = expValue;
        _collider.enabled = true;
    }

}

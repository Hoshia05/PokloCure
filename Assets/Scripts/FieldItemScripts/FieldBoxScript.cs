using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

public class FieldBoxScript : FieldItemBase
{

    // Update is called once per frame
    protected override void Update()
    {
        FloatStep();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            StageManager.Instance.FieldBoxEvent();

            Destroy(gameObject);
        }
    }

}

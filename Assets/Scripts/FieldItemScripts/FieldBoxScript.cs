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
        TryCollectBox(collision);
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        TryCollectBox(collision);
    }

    private void TryCollectBox(Collider2D collision)
    {
        if (isPicked || !collision.gameObject.CompareTag("Player"))
            return;

        if (StageManager.Instance == null || !StageManager.Instance.CanOpenFieldBox)
            return;

        isPicked = true;
        StageManager.Instance.FieldBoxEvent();

        Destroy(gameObject);
    }

}

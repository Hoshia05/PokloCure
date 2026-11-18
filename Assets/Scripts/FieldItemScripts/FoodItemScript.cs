using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FoodItemScript : FieldItemBase
{
    [SerializeField]
    private FoodBase _foodData;

    private void Awake()
    {
        if (_itemSprite != null && _foodData != null)
            _itemSprite.sprite = _foodData.FoodSprite;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerScript script = PlayerScript.Instance;
            if (script != null && _foodData != null)
                script.HealHP(_foodData.HealValue, _foodData.IsBasicBurger);

            Deactivate();
        }
    }

    public void Deactivate()
    {
        isPicked = false;
        PooledObject.ReleaseOrDeactivate(gameObject);
    }
}

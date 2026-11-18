using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FoodItemScript : FieldItemBase
{
    [SerializeField]
    private FoodBase _foodData;

    private void Awake()
    {
        _itemSprite.sprite = _foodData.FoodSprite;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            PlayerScript script = PlayerScript.Instance;
            if (script != null)
                script.HealHP(_foodData.HealValue, _foodData.IsBasicBurger);

            Destroy(gameObject);
        }
    }
}

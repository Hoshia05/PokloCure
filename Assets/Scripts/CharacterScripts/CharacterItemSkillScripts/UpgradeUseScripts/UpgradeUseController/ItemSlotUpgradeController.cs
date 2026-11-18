using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ItemSlotUpgradeController : ItemController
{
    private bool _initializedSlot;

    protected override void ApplyStats()
    {
        if (!_initializedSlot && PlayerScript.Instance != null)
        {
            _initializedSlot = true;
            _currentLevel = PlayerScript.Instance.ItemSlotCount + 1;
            LevelUpEffect();
        }
    }

    protected override void Update()
    {
    }

    protected override void LevelUpEffect()
    {
        PlayerScript.Instance.IncreaseItemSlot();
    }
}

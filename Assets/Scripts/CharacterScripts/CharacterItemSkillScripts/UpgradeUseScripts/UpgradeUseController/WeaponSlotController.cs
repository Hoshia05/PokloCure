using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WeaponSlotController : ItemController
{
    private bool _initializedSlot;

    protected override void ApplyStats()
    {
        if (!_initializedSlot && PlayerScript.Instance != null)
        {
            _initializedSlot = true;
            _currentLevel = PlayerScript.Instance.WeaponSlotCount + 1;
            LevelUpEffect();
        }
    }

    protected override void Update()
    {
    }

    protected override void LevelUpEffect()
    {
        PlayerScript.Instance.IncreaseWeaponSlot();
    }
}

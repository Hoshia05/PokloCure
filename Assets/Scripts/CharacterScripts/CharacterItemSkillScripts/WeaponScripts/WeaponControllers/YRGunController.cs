using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class YRGunController : ItemController
{
    private static readonly WaitForSeconds ShotIntervalWait = new(0.05f);

    // Start is called before the first frame update

    protected override void Launch()
    {
        base.Launch();

        StartCoroutine(FireGun());

    }

    IEnumerator FireGun()
    {
        for (int i = 0; i < _projectileNum; i++)
        {
            //GameObject projectile = Instantiate(ItemData.ProjectileItemPrefab, transform);
            //Rigidbody2D projectileRB = projectile.GetComponent<Rigidbody2D>();
            //ItemBehaviour projectileBehaviour = projectileRB.GetComponent<ItemBehaviour>();
            //projectileBehaviour.InitializeValue(this, _currentDamage, _currentDeathtime, _currentPierce, _currentSpeed, CurrentLevel, _currentSizeScale, _currentKnockbackValue);
            //projectileRB.AddForce(PlayerControl.Instance.PlayerLineOfSight * 1500);

            ItemBehaviour projectileBehaviour = InstantiateProjectile();
            Rigidbody2D projectileRB = projectileBehaviour.GetComponent<Rigidbody2D>();
            projectileRB.AddForce(PlayerControl.Instance.PlayerLineOfSight * 1500);

            yield return ShotIntervalWait;
        }
    }

    protected override void Level2Effect()
    {
        _additionalProjectiles++;
    }

    protected override void Level3Effect()
    {
        DecreaseCooldownPercentage(0.2f);
    }

    protected override void Level4Effect()
    {
        IncreaseDamagePercentage(0.20f);
    }
    protected override void Level5Effect()
    {
        IncreaseSizePercentage(0.3f);
    }
    protected override void Level6Effect()
    {
        IncreaseDamagePercentage(0.20f);
    }

    protected override void Level7Effect()
    {
        _additionalProjectiles += 2;
        AddPierceLimit(9999);
    }
}

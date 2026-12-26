using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PlayerScript : MonoBehaviour
{
    public static PlayerScript Instance;

    private Rigidbody2D _rb;
    private float _xVelocity;
    private float _yVelocity;
    private bool isInvulnerable = false;

    //private AttackProfile _basicAttack;
    [SerializeField]
    private SpriteRenderer _spriteRenderer;
    [SerializeField]
    private Animator _playerAnim;
    [SerializeField]
    private HPBar _hpBar;

    private Coroutine _HPBarDisappearCoroutine;

    //경험치 관련
    private float _currentExperience = 0;
    private int _level = 1;
    private float _expRequirement = 79;

    [Header("사운드")]
    [SerializeField]
    private AudioClip _takeDamageSound;

    [Header("디버깅용")]
    [SerializeField]
    private CharacterBase _characterSO;

    [Header("캐릭스펙")]

    private float _currentCharacterMaxHP;
    public float CurrentCharacterMaxHP
    {
        get => _currentCharacterMaxHP; 
    }
    private float _characterCurrentHP;

    private float _currentMaxStamina;
    private float _currentStamina;

    private float _currentSpeedMultiplier = 0;
    private float _currentMovementSpeed => _currentSpeedMultiplier * CharacterBase._baseSpeed;
    private float _currentAttackMultiplier;
    public float CurrentAttackMultiplier
    {
        get => _currentAttackMultiplier;
    }

    private float _meleeAttackBonus = 1;
    public float MeleeAttackBonus
    {
        get => _meleeAttackBonus;
    }

    private float _rangedAttackBonus = 1;
    public float RangedAttackBonus
    {
        get => _rangedAttackBonus;
    }

    private float _currentCriticalMultiplier;
    private float _currentCriticalChance => _currentCriticalMultiplier + CharacterBase._baseCriticalChance;
    private float _currentCriticalDamage;
    private CharacterDistinct _characterLabel;
    public CharacterDistinct CharacterLabel
    {
        get => _characterLabel; 
    }
    private float _currentHasteMultiplier;
    public float CurrentHasteMultiplier
    {
        get => _currentHasteMultiplier;
    }
    private float _currentDamageReducePercentage;
    private float _currentDamageReduceValue;

    private float _currentAttackSizeBuff;
    public float CurrentAttackSizeBuff
    {
        get => _currentAttackSizeBuff;
    }

    private float _currentKnockbackBuff;
    public float CurrentKnockbackBuff
    {
        get => _currentKnockbackBuff;
    }

    private float _eatDistanceMultiplier;

    public float BurgerDropChanceMultiplier;

    private int _rangedProjectileBuff;
    public int RangedProjectileBuff { get => _rangedProjectileBuff; }

    private float _meleeCooldownBuff;
    public float MeleeCooldownBuff { get => _meleeCooldownBuff; }

    private float _rangedCooldownBuff;
    public float RangedCooldownBuff { get => _rangedCooldownBuff; }

    //실드
    private float _shield;

    //스테미나
    private float _staminaReplenishRate;
    private float _staminaDepleteRate;
    private float _staminaRedlineValue;

    //버프 관리용 Dictionary
    [System.NonSerialized]
    public Dictionary<ItemController, BuffObject> BuffDictionary = new();

    private CharacterBase _selectedCharacter;

    [Header("숨겨진 수치들")]
    [SerializeField]
    private float _attackCoolTime;
    [SerializeField]
    private float _defensePoints;
    private float _itemEatDistance => CharacterBase._baseItemEatDistance * _eatDistanceMultiplier;

    private bool _redlineCharging;

    [Header("무기슬롯관련")]
    [SerializeField]
    private GameObject _basicWeaponSlot;
    private ItemController _basicWeapon;
    [SerializeField]
    private GameObject _obtainedWeaponSlots;

    private Dictionary<ItemSO, ItemController> _weapons = new();
    public Dictionary<ItemSO, ItemController> Weapons
    {
        get { return _weapons; }
    }
    private int _obtainedWeaponCount = 0;
    public int ObtainedWeaponCount { get { return _obtainedWeaponCount; } }

    [SerializeField]
    private int _weaponSlotCount = 3;
    public int WeaponSlotCount { get { return _weaponSlotCount; } }

    [SerializeField]
    private GameObject _obtainedItemSlots;
    private Dictionary<ItemSO, ItemController> _items = new();
    public Dictionary<ItemSO, ItemController> Items
    {
        get { return _items; }
    }
    private int _obtainedItemCount = 0;
    public int ObtainedItemCount { get { return _obtainedItemCount; } }

    [SerializeField]
    private int _itemSlotCount = 3;
    public int ItemSlotCount { get { return _itemSlotCount; } }

    private const int MAXSLOTCOUNT = 7;


    [SerializeField]
    private GameObject _upgradeSlots;

    [SerializeField]
    private GameObject _skillSlots;
    private Dictionary<ItemSO, ItemController> _skills = new();
    public Dictionary<ItemSO, ItemController> Skills
    {
        get { return _skills; }
    }


    [Header("이벤트")]
    [HideInInspector]
    public UnityEvent onEatBurger;
    public UnityEvent onStatChange;
    public UnityEvent<float> onMaxHPChange;

    public UnityEvent onShieldDamage;
    public delegate T DamageTakenDelegate<T>();
    public event DamageTakenDelegate<bool> OnDamageTakenBool;
    public UnityEvent onTakeDamage;

    [Header("기타")]
    [SerializeField]
    private GameObject _cursor;
    [SerializeField]
    private GameObject _mouseCursor;
    [SerializeField]
    private float _cursorDistance;

    [System.NonSerialized]
    public Coroutine DamageCoroutine;

    public bool IsPaused;
    public bool IsDead;


    private void Awake()
    {
        Instance = this;

        _rb = GetComponent<Rigidbody2D>();

        InitializeFromGM();

        _expRequirement = MathRelated.GetNextExpRequirement(_level);

        _shield = 0;

    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // Start is called before the first frame update
    void Start()
    {
        ExperienceBar.Instance.InitializeEXP(_expRequirement);
        HPBar.Instance.InitializeHPBar(_currentCharacterMaxHP);
        UIStaminaBar.Instance.InitializeStaminaBar(_currentMaxStamina);

        _hpBar.gameObject.SetActive(false);

    }

    // Update is called once per frame
    void Update()
    {
        if (!IsPaused && !IsDead)
        {
            EatItemRadius();
            CursorUpdate();
            ApplyFlip();
            StaminaReplenish();
        }
    }

    private void FixedUpdate()
    {
        if (!IsPaused && !IsDead)
        {
            ApplyMovement();
        }
    }

    public void InitializeFromGM()
    {
        _selectedCharacter = GameManager.Instance.SelectedCharacter;

        _characterSO = _selectedCharacter;

        InitializeWithSO(_selectedCharacter);

    }

    public void InitializeWithSO(CharacterBase SelectedCharacter)
    {
        //글로벌 특정 수치
        //_itemEatDistance = CharacterBase._baseItemEatDistance;

        //캐릭터 특정 수치들
        _currentSpeedMultiplier = SelectedCharacter.SpeedMultiplier;
        _currentCharacterMaxHP = _characterCurrentHP = SelectedCharacter.Health;
        _currentMaxStamina = _currentStamina = SelectedCharacter.Stamina;
        _currentAttackMultiplier = SelectedCharacter.AttackMultiplier;
        _currentCriticalMultiplier = SelectedCharacter.CriticalMultiplier;
        _currentCriticalDamage = CharacterBase._baseCritDamage;
        _currentHasteMultiplier = CharacterBase._baseHaste;
        _currentDamageReducePercentage = 1f;
        _currentDamageReduceValue = 0f;

        _currentAttackSizeBuff = 1f;
        _currentKnockbackBuff = 1f;
        _eatDistanceMultiplier = 1f;

        _meleeCooldownBuff = 1f;
        _rangedCooldownBuff = 1f;

        BurgerDropChanceMultiplier = 0f;

        _characterLabel = SelectedCharacter.characterLabel;

        _spriteRenderer.sprite = SelectedCharacter.CharacterSprite;
        _playerAnim.runtimeAnimatorController = SelectedCharacter.AnimatorController;


        _staminaReplenishRate = SelectedCharacter.StaminaReplenishRate;
        _staminaDepleteRate = SelectedCharacter.StaminaDepleteRate;
        _staminaRedlineValue = SelectedCharacter.StaminaRedlineValue;

        //set up basic weapon
        if (SelectedCharacter.BaseWeapon != null && _basicWeaponSlot != null)
        {
            GameObject NewWeapon = new GameObject(SelectedCharacter.BaseWeapon.ItemName);
            NewWeapon.transform.parent = _basicWeaponSlot.transform;
            NewWeapon.transform.localPosition = Vector3.zero;

            _basicWeapon = NewWeapon.AddComponent(SelectedCharacter.BaseWeapon.ControllerType) as ItemController;
            _basicWeapon.SetWithSO(SelectedCharacter.BaseWeapon);
        }

        UpdateInfoUI();
    }

    public void UpdateInfoUI()
    {
        if (CharacterInfoUIScript.Instance == null)
            return;

        CharacterInfoUIScript.Instance.SetCharacterPortrait(_selectedCharacter.CharacterPortrait);
        CharacterInfoUIScript.Instance.SetCharacterName(_selectedCharacter.CharacterName);
        CharacterInfoUIScript.Instance.SetHP(_characterCurrentHP, _currentCharacterMaxHP);
        CharacterInfoUIScript.Instance.SetAtk(_currentAttackMultiplier);
        CharacterInfoUIScript.Instance.SetSpd(_currentSpeedMultiplier);
        CharacterInfoUIScript.Instance.SetCrt(_currentCriticalMultiplier);
        // Haste는 쿨다운 배율(_currentHasteMultiplier)이 줄어든 만큼이다. (이전에는 아이템 줄기 반경을 대신 보여주고 있었다)
        CharacterInfoUIScript.Instance.SetHaste(1f + (CharacterBase._baseHaste - _currentHasteMultiplier));
    }

    void StaminaReplenish()
    {
        if (_currentStamina <= 0 && !_redlineCharging)
        {
            StartCoroutine(StaminaReplenishCoroutine());
        }
        else if (!PlayerControl.Instance.IsDashing && _currentStamina < _currentMaxStamina && !_redlineCharging)
        {
            _currentStamina += Time.deltaTime * _staminaReplenishRate;
            UIStaminaBar.Instance.UpdateStamina(_currentStamina);
        }
    }

    IEnumerator StaminaReplenishCoroutine()
    {
        _redlineCharging = true;
        _currentStamina = 0;
        UIStaminaBar.Instance.StartRedline();

        yield return new WaitForSeconds(1.5f);

        UIStaminaBar.Instance.EndRedline();
        _redlineCharging = false;
        _currentStamina = _staminaRedlineValue;
    }

    void ApplyMovement()
    {
        if (PlayerControl.Instance.GetPlayerMovement() != Vector2.zero)
            _playerAnim.SetBool("Move", true);
        else
            _playerAnim.SetBool("Move", false);

        float currentMovement;

        if (PlayerControl.Instance.IsDashing && _currentStamina > 0)
        {
            currentMovement = _currentMovementSpeed * _selectedCharacter.DashMultiplier;
            _currentStamina -= Time.deltaTime * _staminaDepleteRate;
            UIStaminaBar.Instance.UpdateStamina(_currentStamina);
        }
        else
        {
            currentMovement = _currentMovementSpeed;
        }

        _xVelocity = PlayerControl.Instance.GetPlayerMovement().x * currentMovement;
        _yVelocity = PlayerControl.Instance.GetPlayerMovement().y * currentMovement;

        _rb.linearVelocity = new Vector2(_xVelocity, _yVelocity);
    }

    void CursorUpdate()
    {
        Vector2 cursorVector = PlayerControl.Instance.PlayerLineOfSight * _cursorDistance;

        _cursor.transform.position = (Vector2)transform.position + cursorVector;

        _mouseCursor.transform.position = PlayerControl.Instance.MousePosition;

        Vector2 AttackDirection = PlayerControl.Instance.PlayerLineOfSight;

        float angle = Mathf.Atan2(AttackDirection.y, AttackDirection.x) * Mathf.Rad2Deg;
        _cursor.transform.rotation = Quaternion.Euler(new Vector3(0, 0, angle));
    }

    void ApplyFlip()
    {
        if(PlayerControl.Instance.PlayerLineOfSight.x >= 0)
        {
            _spriteRenderer.flipX = false;
        }
        else
        {
            _spriteRenderer.flipX = true; ;
        }
    }

    public void GainEXP(float ExpValue)
    {
        _currentExperience += ExpValue;

        CheckLevelUp();

    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 플레이테스트 전용 (StageManager 단축키 F4, F5)
    [System.NonSerialized]
    public bool DevInvulnerable;

    public void DevLevelUp()
    {
        GainEXP(_expRequirement);
    }
#endif

    private void CheckFull()
    {
        if(_characterCurrentHP >= _currentCharacterMaxHP)
        {
            if (_HPBarDisappearCoroutine != null)
                StopCoroutine(_HPBarDisappearCoroutine);

            _HPBarDisappearCoroutine = StartCoroutine(DisappearHealthBar());
        }
    }

    private IEnumerator DisappearHealthBar()
    {
        yield return new WaitForSeconds(2f);

        _hpBar.gameObject.SetActive(false);
    }

    public void HealHP(float HealValue, bool IsBasicBurger)
    {
        if (IsBasicBurger)
        {
            _characterCurrentHP += _currentCharacterMaxHP * 0.2f;
            onEatBurger.Invoke();
        }
        else
        {
            _characterCurrentHP += HealValue;
        }


        if (_characterCurrentHP > _currentCharacterMaxHP)
            _characterCurrentHP = _currentCharacterMaxHP;

        CheckFull();

        HPBar.Instance.UpdateHP(_characterCurrentHP);
    }

    public void HealStamina(float HealValue)
    {
        _currentStamina = Mathf.Min(_currentStamina + HealValue, _currentMaxStamina);
        UIStaminaBar.Instance.UpdateStamina(_currentStamina);
    }

    public void UpdateBuffDictionary(ItemController itemController, BuffObject buffInfo)
    {
        BuffObject buffResult;

        bool contains = BuffDictionary.TryGetValue(itemController, out buffResult);
        
        if (contains)
        {
            BuffDictionary[itemController] = buffInfo;
        }
        else
        {
            BuffDictionary.Add(itemController, buffInfo);
        }

        ApplyBuffs();
        UpdateInfoUI();
    }

    private void ApplyBuffs()
    {
        float prevMaxHP = _currentCharacterMaxHP;
        _currentAttackMultiplier = _selectedCharacter.AttackMultiplier;
        _currentCharacterMaxHP = _selectedCharacter.Health;
        _currentSpeedMultiplier = _selectedCharacter.SpeedMultiplier;
        _currentCriticalMultiplier = _selectedCharacter.CriticalMultiplier;
        _currentCriticalDamage = CharacterBase._baseCritDamage;
        _currentHasteMultiplier = CharacterBase._baseHaste;
        _currentDamageReducePercentage = 1f;
        _currentDamageReduceValue = 0f;

        _currentAttackSizeBuff = 1f;
        _currentKnockbackBuff = 1f;
        _eatDistanceMultiplier = 1f;

        BurgerDropChanceMultiplier = 0f;

        _meleeAttackBonus = 1f;
        _rangedAttackBonus = 1f;

        _rangedProjectileBuff = 0;
        _rangedCooldownBuff = 1f;
        _meleeCooldownBuff = 1f;


        foreach (BuffObject buff in BuffDictionary.Values)
        {
            _currentCharacterMaxHP += buff.HPBuff;
            _currentAttackMultiplier += buff.AttackMultiplierBuff;
            _currentSpeedMultiplier += buff.SpeedMultiplierBuff;
            _currentCriticalMultiplier += buff.CritMultiplierBuff;
            _currentCriticalDamage += buff.CritDamageBuff;
            _currentHasteMultiplier -= buff.HasteMultiplierBuff;
            _currentDamageReducePercentage -= buff.DamageReductionPercentage;
            _currentDamageReduceValue += buff.DamageReductionValue;

            _currentAttackSizeBuff += buff.AttackSizeBuff;
            _currentKnockbackBuff += buff.KnockBackBuff;
            _eatDistanceMultiplier += buff.EatDistanceMultiplier;

            BurgerDropChanceMultiplier += buff.BurgerDropChance;


            _meleeAttackBonus += buff.MeleeAttackBonus;
            _rangedAttackBonus += buff.RangedAttackBonus;

            _rangedProjectileBuff += buff.RangedProjectileBuff;
            _rangedCooldownBuff -= buff.RangedCooldownBuff;
            _meleeCooldownBuff -= buff.MeleeCooldownBuff;
        }

        if (_currentCharacterMaxHP > prevMaxHP)
        {
            _characterCurrentHP = Mathf.Min(_characterCurrentHP + (_currentCharacterMaxHP - prevMaxHP), _currentCharacterMaxHP);
        }
        else if (_characterCurrentHP > _currentCharacterMaxHP)
        {
            _characterCurrentHP = _currentCharacterMaxHP;
        }

        onMaxHPChange.Invoke(CurrentCharacterMaxHP);
        if (HPBar.Instance != null)
            HPBar.Instance.UpdateHP(_characterCurrentHP);
        onStatChange.Invoke();
    }

    public void AttackStatChange(float buffValue, float PreviousIncrement = 0)
    {
        _currentAttackMultiplier = _currentAttackMultiplier - PreviousIncrement;
        _currentAttackMultiplier = _currentAttackMultiplier + buffValue;
        onStatChange.Invoke();
    }

    public void CheckLevelUp()
    {
        if( _currentExperience >= _expRequirement)
        {
            _level++;
            _currentExperience = _currentExperience - _expRequirement;
            _expRequirement = MathRelated.GetNextExpRequirement(_level);
            ExperienceBar.Instance.LvlUp(_level, _expRequirement);
            StageManager.Instance.LevelUpEvent();

        }
        else
        {
            ExperienceBar.Instance.SetEXP(_currentExperience, _level);

            // 레벨업 창이 열려 있을 때만 닫는다 (EXP 획득마다 일시정지가 풀리던 문제)
            if (StageManager.Instance.IsLevelUpOpen)
                StageManager.Instance.LevelUpEventEnd();
        }
    }

    public ItemController CheckItemPossession(ItemSO item)
    {
        if (_basicWeapon != null && _basicWeapon.ItemData == item)
        {
            return _basicWeapon;
        }
        else if (_weapons.ContainsKey(item))
        {
            return _weapons[item];
        }
        else if (_items.ContainsKey(item))
        {
            return _items[item];
        }
        else if (_skills.ContainsKey(item))
        {
            return _skills[item];
        }
        else
        {
            return null;
        }
    }

    public int CheckItemPossessionLevel(ItemSO item)
    {
        ItemController itemController = CheckItemPossession(item);

        if(itemController != null)
        {
            return itemController.CurrentLevel + 1;
        }
        else
        {
            return 1;
        }

    }

    public bool IncreaseWeaponSlot()
    {
        if(WeaponSlotCount == MAXSLOTCOUNT)
        {
            return false;
        }
        else
        {
            _weaponSlotCount++;
            ItemSlotScript.Instance.SlotUpdate(this);
            return true;
        }
    }

    public bool IncreaseItemSlot()
    {
        if (ItemSlotCount == MAXSLOTCOUNT)
        {
            return false;
        }
        else
        {
            _itemSlotCount++;
            ItemSlotScript.Instance.SlotUpdate(this);
            return true;
        }
    }

    public void ObtainItemSkill(ItemSO item)
    {
        ItemController itemController = CheckItemPossession(item);
        if (itemController != null)
        {
            itemController.LevelUp();
        }
        else
        {
            if (item.ItemType == ItemType.SKILL)
            {
                GameObject NewSkill = new GameObject(item.ItemName);
                NewSkill.transform.parent = _skillSlots.transform;
                NewSkill.transform.localPosition = Vector3.zero;

                ItemController controllerScript = NewSkill.AddComponent(item.ControllerType) as ItemController;
                controllerScript.SetWithSO(item);
                _skills.Add(item, controllerScript);
            }
            else if (item.ItemType == ItemType.WEAPON)
            {
                GameObject NewWeapon = new GameObject(item.ItemName);
                NewWeapon.transform.parent = _obtainedWeaponSlots.transform;
                NewWeapon.transform.localPosition = Vector3.zero;

                ItemController controllerScript = NewWeapon.AddComponent(item.ControllerType) as ItemController;
                controllerScript.SetWithSO(item);
                _weapons.Add(item, controllerScript);
                _obtainedWeaponCount++;
            }
            else if (item.ItemType == ItemType.ITEM)
            {
                GameObject NewItem = new GameObject(item.ItemName);
                NewItem.transform.parent = _obtainedItemSlots.transform;
                NewItem.transform.localPosition = Vector3.zero;

                ItemController controllerScript = NewItem.AddComponent(item.ControllerType) as ItemController;
                controllerScript.SetWithSO(item);
                _items.Add(item, controllerScript);
                _obtainedItemCount++;
            }
            else if (item.ItemType == ItemType.UPGRADE)
            {
                GameObject NewUpgrade = new GameObject(item.ItemName);
                NewUpgrade.transform.parent = _upgradeSlots.transform;
                NewUpgrade.transform.localPosition = Vector3.zero;

                ItemController controllerScript = NewUpgrade.AddComponent(item.ControllerType) as ItemController;
                controllerScript.SetWithSO(item);
                _skills.Add(item, controllerScript);
            }
        }
    }

    

    public void SetShield(float shieldValue)
    {
        _shield = shieldValue;
        UIShieldBar.Instance.NewShieldValue(_shield);
    }

    public bool CriticalCheck()
    {
        int checkNum = (int)(_currentCriticalChance * 100);

        if(GameManager.Instance.Rand.Next(0, 100) < checkNum)
            return true;
        else
            return false;
    }

    public float GetCritDamage(float baseDamage)
    {
        return ItemController.RoundValue(baseDamage * _currentCriticalDamage);
    }

    public void TakeHit(float damage)
    {
        //데미지 받는 단계
        // 무적상태 확인 -> 템중에서 피격 무효화 확인 -> 쉴드 데미지 -> HP 데미지 -> 데미지 받음 Invoke

        if (isInvulnerable || IsPaused || IsDead)
            return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DevInvulnerable)
            return;
#endif

        if (ResolveDamageNegation(OnDamageTakenBool))
            return;

        float ActualDamage = Mathf.Max(0f, damage * _currentDamageReducePercentage - _currentDamageReduceValue);

        if(_shield > 0)
        {
            //실드 먼저 데미지
            onShieldDamage.Invoke();
            float leftoverDamage = ActualDamage - _shield;

            if (leftoverDamage > 0)
            {
                _shield = 0;

                UIShieldBar.Instance.UpdateShield(_shield);

                TakeDamage(leftoverDamage);
            }
            else
            {
                _shield -= ActualDamage;
                UIShieldBar.Instance.UpdateShield(_shield);
            }

        }
        else
        {
            TakeDamage(ActualDamage);
        }


    }

    private void TakeDamage(float damage)
    {
        onTakeDamage.Invoke();
        if (SoundFXManager.Instance != null)
            SoundFXManager.Instance.PlayPrioritySoundFXClip(_takeDamageSound, transform, 0.7f);
        DamageCoroutine = StartCoroutine(TakeDamageCoroutine(damage));
    }

    private bool ResolveDamageNegation(DamageTakenDelegate<bool> OnDamageTakenBool)
    {
        if (OnDamageTakenBool != null)
        {
            foreach (DamageTakenDelegate<bool> handler in OnDamageTakenBool.GetInvocationList())
            {
                bool feedback = handler.Invoke();

                if (feedback)
                    return true;
            }
        }
        return false;
    }


    IEnumerator TakeDamageCoroutine(float damage)
    {
        isInvulnerable = true;
        //_playerAnim.SetTrigger("hurt");
        _spriteRenderer.color = Color.red;

        _characterCurrentHP -= damage;

        HPBar.Instance.UpdateHP(_characterCurrentHP);

        if (_HPBarDisappearCoroutine != null)
            StopCoroutine(_HPBarDisappearCoroutine);

        _hpBar.gameObject.SetActive(true);

        CheckDeath();

        yield return new WaitForSeconds(0.5f);

        _spriteRenderer.color = Color.white;
        isInvulnerable = false;
        //_playerAnim.SetTrigger("hurtEnd");

    }

    void CheckDeath()
    {
        if (_characterCurrentHP <= 0)
        {
            IsDead = true;
            StageManager.Instance.GameOverEvent();
            Destroy(gameObject);
        }
    }

    // 매 프레임 호출되므로 배열을 새로 할당하지 않고 재사용한다.
    // 필드 아이템 프리팹은 Default 레이어이고 적은 Enemy 레이어라서, Default만 검사하면 적 수백 마리가 버퍼를 채우지 않는다.
    private readonly Collider2D[] _eatBuffer = new Collider2D[64];
    private ContactFilter2D _eatFilter;
    private bool _eatFilterReady;

    public void EatItemRadius()
    {
        if (!_eatFilterReady)
        {
            // 트리거 콜라이더도 포함
            _eatFilter = ContactFilter2D.noFilter;
            _eatFilter.SetLayerMask(LayerMask.GetMask("Default"));
            _eatFilterReady = true;
        }

        int hitCount = Physics2D.OverlapCircle(transform.position, _itemEatDistance, _eatFilter, _eatBuffer);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D collider = _eatBuffer[i];

            if (collider != null && collider.CompareTag("FieldItem") && collider.TryGetComponent(out FieldItemBase fieldItemBase) && !fieldItemBase.IsPicked)
            {
                fieldItemBase.PickedByPlayer(transform);
            }
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, _itemEatDistance);
    }

}

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LvlUPListScript : MonoBehaviour
{
    private const int _itemMaxCount = 4;
    public const int BaseRerollCost = 25;
    public const int RerollCostStep = 25;

    [SerializeField]
    private GameObject _lvlUpChoicePrefab;
    [SerializeField]
    private GameObject _itemListBase;

    private List<GameObject> _itemList = new();
    private List<ItemSO> exemptList;

    private int _currentRerollCost = BaseRerollCost;
    public int CurrentRerollCost => _currentRerollCost;

    private Button _rerollButton;
    private TextMeshProUGUI _rerollButtonText;
    private Color _rerollTextEnabledColor = Color.white;
    private bool _hasRerollTextColor;
    private bool _buttonsInitialized;

    public void ResetRerollCost()
    {
        _currentRerollCost = BaseRerollCost;
    }

    public bool TryReroll()
    {
        if (StageManager.Instance == null || StageManager.Instance.CoinCount < _currentRerollCost)
            return false;

        StageManager.Instance.GainCoins(-_currentRerollCost);
        _currentRerollCost += RerollCostStep;
        CreateLvlUpList();
        return true;
    }

    private void EnsureActionButtons()
    {
        if (_buttonsInitialized)
            return;

        _buttonsInitialized = true;

        Transform quitTransform = transform.Find("Quit");
        if (quitTransform == null)
            return;

        TextMeshProUGUI quitText = quitTransform.GetComponentInChildren<TextMeshProUGUI>();
        if (quitText != null)
            quitText.text = $"포기 (+{StageManager.SkipCoinReward}G)";

        GameObject rerollObj = Instantiate(quitTransform.gameObject, transform);
        rerollObj.name = "Reroll";

        RectTransform quitRect = quitTransform.GetComponent<RectTransform>();
        RectTransform rerollRect = rerollObj.GetComponent<RectTransform>();
        if (quitRect != null && rerollRect != null)
        {
            rerollRect.anchorMin = new Vector2(0.55f, quitRect.anchorMin.y);
            rerollRect.anchorMax = new Vector2(0.55f, quitRect.anchorMax.y);
            rerollRect.anchoredPosition = quitRect.anchoredPosition;
            rerollRect.sizeDelta = quitRect.sizeDelta;
        }

        _rerollButton = rerollObj.GetComponent<Button>();
        if (_rerollButton != null)
        {
            _rerollButton.onClick = new Button.ButtonClickedEvent();
            _rerollButton.onClick.AddListener(() =>
            {
                if (StageManager.Instance != null)
                    StageManager.Instance.LevelUpReroll();
            });
        }

        _rerollButtonText = rerollObj.GetComponentInChildren<TextMeshProUGUI>();
        if (_rerollButtonText != null)
        {
            _rerollTextEnabledColor = _rerollButtonText.color;
            _hasRerollTextColor = true;
        }
    }

    private void RefreshRerollButtonState()
    {
        if (_rerollButtonText != null)
            _rerollButtonText.text = $"리롤 ({_currentRerollCost}G)";

        if (_rerollButton != null && StageManager.Instance != null)
        {
            bool canReroll = StageManager.Instance.CoinCount >= _currentRerollCost && _itemList.Count > 0;
            _rerollButton.interactable = canReroll;
            if (_rerollButtonText != null && _hasRerollTextColor)
            {
                Color c = _rerollTextEnabledColor;
                _rerollButtonText.color = canReroll ? c : new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f);
            }
        }
    }

    public void CreateLvlUpList()
    {
        EnsureActionButtons();

        if (_itemList.Count != 0)
            DeleteList();

        _itemList = new();
        exemptList = new List<ItemSO>(StageManager.Instance.ItemExemptList);

        int count = 0;

        while (count < _itemMaxCount)
        {
            ItemSO itemSkillSO = GameManager.Instance.GetRandomItem(exemptList);

            if (itemSkillSO == null)
            {
                break;
            }

            int nextLevel = PlayerScript.Instance.CheckItemPossessionLevel(itemSkillSO);

            GameObject ListObject = Instantiate(_lvlUpChoicePrefab, _itemListBase.transform);
            LvlUpChoiceScript lvlUpChoiceScript = ListObject.GetComponent<LvlUpChoiceScript>();
            lvlUpChoiceScript.InitializeWithData(itemSkillSO, nextLevel, this);

            _itemList.Add(ListObject);
            exemptList.Add(itemSkillSO);
            count++;
        }

        exemptList = new();
        RefreshRerollButtonState();

        if (_itemList.Count == 0)
        {
            // 고를 수 있는 아이템이 없음: 보상 코인을 주고 레벨업 화면을 닫는다 (소프트락 방지)
            StageManager.Instance.GainCoins(50);   // 임시 보상 수치
            PlayerScript.Instance.CheckLevelUp();
        }
    }

    public void DeleteList()
    {
        foreach (GameObject ListObject in _itemList)
        {
            if (Application.isPlaying)
                Destroy(ListObject);
            else
                DestroyImmediate(ListObject);
        }

        _itemList.Clear();
    }
}

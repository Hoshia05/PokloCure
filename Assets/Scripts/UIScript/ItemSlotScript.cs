using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemSlotScript : MonoBehaviour
{
    public static ItemSlotScript Instance;

    [SerializeField]
    private GameObject _weaponPrefab;
    [SerializeField]
    private GameObject _utilityPrefab;

    [SerializeField]
    private GameObject _weaponParent;
    [SerializeField]
    private GameObject _utilityParent;

    private struct SlotRefs
    {
        public Image Icon;
        public TextMeshProUGUI LevelText;
    }

    private List<GameObject> Weapons = new();
    private List<GameObject> Items = new();
    private readonly List<SlotRefs> _weaponSlotRefs = new();
    private readonly List<SlotRefs> _itemSlotRefs = new();

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void SlotUpdate(PlayerScript currentPlayer)
    {
        for (int i = Weapons.Count; i < currentPlayer.WeaponSlotCount; i++)
        {
            GameObject weaponSlot = Instantiate(_weaponPrefab, _weaponParent.transform);
            Weapons.Add(weaponSlot);
            _weaponSlotRefs.Add(new SlotRefs
            {
                Icon = weaponSlot.GetComponent<Image>(),
                LevelText = weaponSlot.GetComponentInChildren<TextMeshProUGUI>()
            });
        }

        for (int i = Items.Count; i < currentPlayer.ItemSlotCount; i++)
        {
            GameObject itemSlot = Instantiate(_utilityPrefab, _utilityParent.transform);
            Items.Add(itemSlot);
            _itemSlotRefs.Add(new SlotRefs
            {
                Icon = itemSlot.GetComponent<Image>(),
                LevelText = itemSlot.GetComponentInChildren<TextMeshProUGUI>()
            });
        }
    }

    public void UpdateItemSlot(PlayerScript currentPlayer)
    {
        UpdateSlotGroup(currentPlayer.Weapons, _weaponSlotRefs);
        UpdateSlotGroup(currentPlayer.Items, _itemSlotRefs);
    }

    private static void UpdateSlotGroup(Dictionary<ItemSO, ItemController> source, List<SlotRefs> slotRefs)
    {
        int i = 0;
        foreach (KeyValuePair<ItemSO, ItemController> entry in source)
        {
            if (i >= slotRefs.Count)
                break;

            if (entry.Key != null && entry.Value != null)
            {
                SlotRefs slot = slotRefs[i];
                if (slot.Icon != null)
                {
                    slot.Icon.sprite = entry.Value.ItemData.ItemImage;
                    Color c = slot.Icon.color;
                    c.a = 1f;
                    slot.Icon.color = c;
                }

                if (slot.LevelText != null)
                {
                    slot.LevelText.text = $"Lv.{entry.Value.CurrentLevel}";
                }
            }

            i++;
        }
    }
}

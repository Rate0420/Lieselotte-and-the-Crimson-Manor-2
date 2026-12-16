using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using TMPro;

public class WeaponInventoryUI : MonoBehaviour
{
    [Header("参照するもの")]
    [SerializeField] private WeaponInventory inventory;  // 武器関連
    [SerializeField] private ItemSlotUI slotPrefab;  // ボタン型のUI
    [SerializeField] private Transform gridRoot;

    [Header("武器詳細UI")]
    [SerializeField] private RawImage selectedWeaponIcon;
    [SerializeField] private Text descriptionText;
    [SerializeField] private TMP_Text[] enchantmentTexts;

    [SerializeField] private RawImage equipmentWeaponIcon;
    [SerializeField] private Text[] equipmentEnchantmentTexts;

    private List<ItemSlotUI> slotList = new List<ItemSlotUI>();
    private int selectIndex = 0;
    private int equippedIndex = 0;

    public WeaponTemplate sword_ShieldTemplate;
    public WeaponTemplate greatswordTemplate;
    public WeaponTemplate rapierTemplate;


    private Vector2 moveInput;　// スティック入力用

    [SerializeField] float moveInterval = 0.2f;
    float moveTimer = 0f;

    public GameObject panel;   // ステージ選択、装備等の選択肢

    public GameObject StageSelectMenu;

    [SerializeField] private MeneManager menuManager;

    [SerializeField] ScrollRect scrollRect;

    float targetScrollPos = 1f;
    [SerializeField] float scrollSmoothSpeed = 10f;

    [SerializeField] private SoundPush soundPush;

    private bool _isFlg;

    private void Awake()
    {
        // 持っている武器のデータを格納する
        if (inventory == null)
            inventory = WeaponInventory.Instance;
        UpdateSelectionUI();
        equipmentUI();
    }

    // このオブジェクトがアクティブの時
    private void OnEnable()
    {
        inventory.OnInventoryChanged += RefreshSlots;
        // スロット生成
        RefreshSlots();
        // 選択中のUIを更新する
        UpdateSelectionUI();
        _isFlg = false;
        equipmentUI();
        _isFlg = true;
    }

    // このオブジェクトが非アクティブになった時
    private void OnDisable()
    {
        inventory.OnInventoryChanged -= RefreshSlots;
    }

    private void Update()
    {
        moveTimer -= Time.unscaledDeltaTime;
        HandleInput();
        UpdateSelectionUI();

        scrollRect.verticalNormalizedPosition =
    Mathf.Lerp(
        scrollRect.verticalNormalizedPosition,
        targetScrollPos,
        scrollSmoothSpeed * Time.unscaledDeltaTime);

    }

    // 入力処理
    private void HandleInput()
    {
        if (slotList.Count == 0) return;

        // 左右移動（キーボード / コントローラー）
        if (Input.GetKeyDown(KeyCode.RightArrow))
        {
            selectIndex = Mathf.Clamp(selectIndex + 1, 0, slotList.Count - 1);
            UpdateSelectionUI();
        }
        if (Input.GetKeyDown(KeyCode.LeftArrow))
        {
            selectIndex = Mathf.Clamp(selectIndex - 1, 0, slotList.Count - 1);
            UpdateSelectionUI();
        }


        // 装備決定
        if (Input.GetKeyDown(KeyCode.Return))
        {
            equippedIndex = selectIndex;
            equipmentUI();
        }

        // コントローラー操作

        moveInput.x = Input.GetAxis("Horizontal");
        moveInput.y = Input.GetAxis("Vertical");

        if (moveTimer > 0f) return;

        if (moveInput.x > 0.5f)
        {
            selectIndex = Mathf.Clamp(selectIndex + 1, 0, slotList.Count - 1);
            moveTimer = moveInterval;
            UpdateSelectionUI();
        }
        else if (moveInput.x < -0.5f)
        {
            selectIndex = Mathf.Clamp(selectIndex - 1, 0, slotList.Count - 1);
            moveTimer = moveInterval;
            UpdateSelectionUI();
        }

        // 上下移動

        if (moveInput.y > 0.5f)
        {
            selectIndex = Mathf.Clamp(selectIndex - 5, 0, slotList.Count - 1);
            moveTimer = moveInterval;
            UpdateSelectionUI();
        }
        else if (moveInput.y < -0.5f)
        {
            selectIndex = Mathf.Clamp(selectIndex + 5, 0, slotList.Count - 1);
            moveTimer = moveInterval;
            UpdateSelectionUI();
        }
    }
    // 下の2つはPlayerInputでやっているのでこのオブジェクトが非アクティブでも動く

    // 決定
    public void Cont_Select(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            // もし自オブジェクトが非アクティブなら何もしない
            if (!gameObject.activeInHierarchy) return;
            equippedIndex = selectIndex;
            equipmentUI();
        }
    }

    // 戻る
    public void Cont_Back(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            // もし自オブジェクトが非アクティブなら何もしない
            if (!gameObject.activeInHierarchy) return;
            Debug.Log("戻るボタンが押されました");
            // 一つ上の親オブジェクトのsetActiveをfalseにする
            transform.gameObject.SetActive(false);
            soundPush.CancelPush();
            panel.SetActive(true);
            StageSelectMenu.SetActive(false);
            menuManager._panelFlg = true;
        }
    }

    // スロット生成
    private void RefreshSlots()
    {
        // 既存削除
        foreach (Transform child in gridRoot)
            Destroy(child.gameObject);

        slotList.Clear();

        //// 再生成
        foreach (var weapon in inventory.GetAllWeapons())
        {
            // インベントリにボタンを追加する
            Debug.Log($"スロット生成: {weapon.WeaponType}");
            var slot = Instantiate(slotPrefab, gridRoot);
            // 
            slot.WeaponBind(weapon);
            slotList.Add(slot);
            slot.SetIcon(weapon);
        }
        selectIndex = Mathf.Clamp(selectIndex, 0, slotList.Count - 1);
    }

    // 選択中の UI 更新
    private void UpdateSelectionUI()
    {
        if (slotList.Count == 0) return;

        // スロットのハイライト更新
        for (int i = 0; i < slotList.Count; i++)
        {
            slotList[i].SetHighlight(i == selectIndex, IsEquipped(i));
        }

        // 選択中武器の詳細表示
        var weapon = inventory.GetWeapon(selectIndex);

        // アイコンと武器の説明をセットする
        switch (weapon.WeaponType)
        {
            case WeaponType.greatsword:
                selectedWeaponIcon.texture = greatswordTemplate.weaponIcon.texture;
                descriptionText.text = greatswordTemplate.description;
                break;
            case WeaponType.sword_Shield:
                selectedWeaponIcon.texture = sword_ShieldTemplate.weaponIcon.texture;
                descriptionText.text = sword_ShieldTemplate.description;
                break;
            case WeaponType.rapier:
                selectedWeaponIcon.texture = rapierTemplate.weaponIcon.texture;
                descriptionText.text = rapierTemplate.description;
                break;
        }

        // 付呪の効果をテキストに反映する
        for (int i = 0; i < enchantmentTexts.Length; i++)
        {
            if (i < weapon.enchantmentSlots.Length && weapon.enchantmentSlots[i] != null)
            {
                var slot = weapon.enchantmentSlots[i];
                int value = slot.enchantLevel;
                enchantmentTexts[i].text = $"{slot.enchantName} + {value}";
            }
            else
            {
                enchantmentTexts[i].text = "なし";
            }
        }
        ScrollToSelection();
    }

    // 選択中の武器を装備スロットに入れる
    void equipmentUI()
    {
        equipmentWeaponIcon.texture = selectedWeaponIcon.texture;
        equipmentEnchantmentTexts[0].text = enchantmentTexts[0].text;
        equipmentEnchantmentTexts[1].text = enchantmentTexts[1].text;
        equipmentEnchantmentTexts[2].text = enchantmentTexts[2].text;

        // 選択した武器をWeaponInventoryに伝える。どちらのキャラの装備になるかは武器の種類で決まる。
        // 画面を開いたときの表示更新(_isFlgがfalse)では、装備を変えない。
        if (_isFlg) inventory.TryEquipWeapon(inventory.GetWeapon(equippedIndex));

        if (_isFlg) soundPush.WeaponPush();
    }

    // どちらかのキャラが装備している武器か
    bool IsEquipped(int index)
    {
        return index == inventory.GetEquipmentIndex(false) || index == inventory.GetEquipmentIndex(true);
    }

    void ScrollToSelection()
    {
        RectTransform content = scrollRect.content;
        RectTransform viewport = scrollRect.viewport;
        RectTransform target = slotList[selectIndex].GetComponent<RectTransform>();

        float contentHeight = content.rect.height;
        float viewportHeight = viewport.rect.height;

        float targetCenter =
            Mathf.Abs(target.anchoredPosition.y) - target.rect.height * 0.5f;

        float normalized =
            targetCenter / (contentHeight - viewportHeight);

        targetScrollPos = Mathf.Clamp01(1f - normalized);
    }


}
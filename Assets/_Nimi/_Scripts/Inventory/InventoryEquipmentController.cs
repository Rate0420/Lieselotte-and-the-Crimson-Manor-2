using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>所持武器の一覧操作、装備確定、選択中と装備中の武器の比較表示を管理する。</summary>
public class InventoryEquipmentController : MonoBehaviour
{
    // _printedは一覧のContent。_dataListの行を再利用し、所持数に足りない分だけ生成する。
    [SerializeField] private Transform _printed;
    [SerializeField] private InventoryWeponDataView _dataPrefab;
    [SerializeField] private List<InventoryWeponDataView> _dataList = new();
    [SerializeField] private InventoryEquipmentPreview _preview;
    [SerializeField] private GameObject _screenRoot;
    [SerializeField] private TMP_Text _instructionText;
    [SerializeField, Min(0f)] private float _scrollVisibilityMargin = 8f;

    public WeaponInventory _inventory;
    // カーソルで見ている武器と実際に装備している武器を分け、移動だけでは装備を変更しない。
    private WeaponInstance _focusedWeapon;
    private WeaponInstance _lastEquippedWeapon;
    private InventoryWeponDataView _focusedView;
    private WeaponListScrollHelper _scroll;
    private readonly WeaponListOptions _listOptions = new();
    private InputAction _backAction;
    private Coroutine _focusCoroutine;
    private bool _initialized;
    private int _openedFrame;

    public MeneManager menuManager;

    public int localselectint;

    // 今メニューで選んでいるキャラ(ヴェルミリオンならtrue)と、そのキャラの装備
    private bool IsVermilion => menuManager != null && menuManager.vermilionFlg;
    private WeaponInstance CurrentEquippedWeapon => _inventory.GetEquippedWeapon(IsVermilion);

    private void Awake()
    {
        _backAction = new InputAction("EquipmentBack", InputActionType.Button, "<Gamepad>/buttonEast");
        _scroll = new WeaponListScrollHelper(_printed, _scrollVisibilityMargin);
    }

    // 初回表示はStartで初期化する。2回目以降は最新の所持状態で開き直す。
    private void OnEnable()
    {
        _openedFrame = Time.frameCount;
        _backAction.Enable();
        if (_initialized) OpenInventory();
    }

    private void Start()
    {
        _initialized = true;
        OpenInventory();
    }

    // 閉じた画面が入力や所持武器変更の通知を受け続けないように解除する。
    private void OnDisable()
    {
        _backAction.Disable();
        if (_inventory != null)
        {
            _inventory.OnInventoryChanged -= RefreshInventory;
            _inventory.OnEquipmentChanged -= RefreshEquipment;
        }
        if (_focusCoroutine != null) StopCoroutine(_focusCoroutine);
        _focusCoroutine = null;
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && _screenRoot != null && selected.transform.IsChildOf(_screenRoot.transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDestroy() => _backAction?.Dispose();

    /// <summary>現在の装備武器を初期カーソル位置にして、一覧と比較欄を更新する。</summary>
    private void OpenInventory()
    {
        _inventory = WeaponInventory.Instance;
        if (_inventory == null || _printed == null || _dataPrefab == null || _preview == null)
        {
            Debug.LogError("装備画面の参照が設定されていません。", this);
            return;
        }
        _inventory.OnInventoryChanged -= RefreshInventory;
        _inventory.OnInventoryChanged += RefreshInventory;
        _inventory.OnEquipmentChanged -= RefreshEquipment;
        _inventory.OnEquipmentChanged += RefreshEquipment;
        _focusedWeapon = CurrentEquippedWeapon;
        RefreshInventory();
    }

    private void Update()
    {
        if (!_initialized || _inventory == null || Time.frameCount == _openedFrame) return;
        if (_backAction.WasPerformedThisFrame()) Back();
        else if (_listOptions.ReadInput()) RefreshInventory();
    }

    // UIのカーソル移動後に比較欄を追従させ、選択行が見える位置までスクロールする。
    private void LateUpdate()
    {
        if (!_initialized || _inventory == null) return;
        if (_lastEquippedWeapon != CurrentEquippedWeapon) RefreshEquipment();
        if (_focusCoroutine != null || EventSystem.current == null) return;
        var selected = EventSystem.current.currentSelectedGameObject;
        // 背景クリックなどで選択が外れても、パッドで操作を再開できるように戻す。
        if (selected == null)
        {
            FocusAfterFrame(_listOptions.IndexOf(_focusedWeapon));
            return;
        }
        if (!selected.transform.IsChildOf(_printed)) return;
        var view = selected.GetComponentInParent<InventoryWeponDataView>();
        if (view == null) return;
        if (_focusedView != view)
        {
            _focusedView = view;
            _focusedWeapon = _listOptions.GetWeapon(_dataList.IndexOf(view));
            ShowComparison();
        }
        _scroll.EnsureVisible(view);
    }

    /// <summary>行を再利用して一覧を組み直し、更新前に見ていた武器へカーソルを戻す。</summary>
    private void RefreshInventory()
    {
        var weapons = _inventory.GetAllWeapons();
        _listOptions.Rebuild(weapons);
        int index = _listOptions.IndexOf(_focusedWeapon);
        if (index < 0) index = _listOptions.IndexOf(CurrentEquippedWeapon);
        if (index < 0) index = 0;
        foreach (var view in _dataList)
            if (view != null) { view.ResetSelection(); view.gameObject.SetActive(false); }
        for (int i = 0; i < _listOptions.Count; i++)
        {
            var weapon = _listOptions.GetWeapon(i);
            var view = GetOrCreateView(i);
            view.Shadow.SetActive(!CanEquip(weapon));
            view.SetUpData(weapon.Icon, InventoryEquipmentPreview.GetEnchantmentTexts(weapon));
            view.OnSelectClicked -= EquipWeapon;
            view.OnSelectClicked += EquipWeapon;
            view.gameObject.SetActive(true);
        }
        InventoryListNavigation.Apply(_dataList, _listOptions.Count);
        _focusedView = null;
        _focusedWeapon = _listOptions.GetWeapon(index);
        RefreshEquipment();
        _scroll.UpdatePadding(_dataList);
        if (_instructionText != null)
        {
            string action = weapons.Count == 0 ? "所持武器なし" : _listOptions.Count == 0 ? "該当する武器なし" : "<color=green>A</color>=装備";
            _instructionText.text = $"{action}　<color=red>B</color>=戻る　<size=80%>{_listOptions.GetControlsText()}</size>";
        }
        FocusAfterFrame(index);
    }

    /// <summary>既存の行を再利用し、所持数に対して足りない分だけ行を生成する。</summary>
    private InventoryWeponDataView GetOrCreateView(int index)
    {
        if (index < _dataList.Count && _dataList[index] != null) return _dataList[index];
        var view = Instantiate(_dataPrefab, _printed);
        while (_dataList.Count <= index) _dataList.Add(null);
        _dataList[index] = view;
        return view;
    }

    /// <summary>A入力またはクリックされた行の武器を装備し、その場で保存する。</summary>
    private void EquipWeapon(InventoryWeponDataView view)
    {
        var weapon = _listOptions.GetWeapon(_dataList.IndexOf(view));
        localselectint = FindInventoryIndex(weapon);
        if (CanEquip(weapon))
        {
            _focusedView = view;
            _focusedWeapon = weapon;
            _inventory.TryEquipWeapon(weapon);
        }
        RefreshEquipment();
    }

    /// <summary>実際に装備している武器だけに装備マークを付け、比較欄を更新する。</summary>
    private void RefreshEquipment()
    {
        var equipped = CurrentEquippedWeapon;
        for (int i = 0; i < _listOptions.Count; i++)
            if (_listOptions.GetWeapon(i) == equipped) _dataList[i].Selection("装備中");
            else _dataList[i].ResetSelection();
        ShowComparison();
    }

    private void ShowComparison()
    {
        _lastEquippedWeapon = CurrentEquippedWeapon;
        _preview.ShowComparison(_focusedWeapon, _lastEquippedWeapon);
    }

    /// <summary>同じ種類の武器を区別するため、武器の実体を使って所持位置を探す。</summary>
    private int FindInventoryIndex(WeaponInstance weapon)
    {
        var weapons = _inventory.GetAllWeapons();
        for (int i = 0; i < weapons.Count; i++) if (weapons[i] == weapon) return i;
        return -1;
    }

    private void FocusAfterFrame(int index)
    {
        if (_focusCoroutine != null) StopCoroutine(_focusCoroutine);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _focusCoroutine = index >= 0 && index < _listOptions.Count ? StartCoroutine(SelectAfterFrame(index)) : null;
    }

    // 行の有効化とUI更新を1フレーム待ってからカーソルを設定する。
    private IEnumerator SelectAfterFrame(int index)
    {
        yield return null;
        if (EventSystem.current != null && index < _listOptions.Count)
            EventSystem.current.SetSelectedGameObject(_dataList[index].Selectable.gameObject);
        _focusCoroutine = null;
    }

    /// <summary>B入力で装備画面を閉じ、Menuへ操作を戻す。</summary>
    public void Back()
    {
        var menu = FindFirstObjectByType<MeneManager>();
        if (menu == null || _screenRoot == null) return;
        _screenRoot.SetActive(false);
        menu.ShowHome();
    }

    public bool CheckWeaponType() => CanEquip(_inventory?.GetWeapon(localselectint));

    private bool CanEquip(WeaponInstance weapon) => weapon != null && weapon.IsLiselotte() != IsVermilion;
}

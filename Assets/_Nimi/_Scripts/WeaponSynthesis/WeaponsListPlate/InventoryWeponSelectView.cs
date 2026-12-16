using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>武器選択 → 付呪選択 → 合成を管理する。</summary>
public class InventoryWeponSelectView : MonoBehaviour
{
    [Header("表示設定")]
    [SerializeField] private Transform _printed;
    [SerializeField] private InventoryWeponDataView _dataPrefab;
    [SerializeField] private EnchantSelectionPanel _enchantSelectionPanel;
    [SerializeField] private WeaponsPreviewPlate _previewPlate;
    [SerializeField] private List<InventoryWeponDataView> _dataList = new();
    [Header("画面操作")]
    [SerializeField] private GameObject _screenRoot;
    [SerializeField] private TMP_Text _instructionText;
    [SerializeField, Min(0f)] private float _scrollVisibilityMargin = 8f;
    [Header("合成結果")]
    [SerializeField] private WeaponSynthesisResultView _resultView;
    [SerializeField] private CanvasGroup _selectionGroup;
    [Header("デバッグ設定")]
    [SerializeField] private bool _randomSynthesisOnStart;

    private WeaponInventory _inventory;
    // 選択した順番を保持する。先頭が完成武器のベース、末尾がBで解除する素材になる。
    private readonly List<WeaponInstance> _selectedWeapons = new();
    private readonly WeaponListOptions _listOptions = new();
    private WeaponListScrollHelper _scroll;
    private InputAction _backAction;
    private InputAction _synthesisAction;
    private InputAction _previousEnchantPageAction;
    private InputAction _nextEnchantPageAction;
    private Coroutine _focusCoroutine;
    private bool _initialized;
    private bool _selectingEnchantments;
    private bool _synthesizing;
    private WeaponInstance _resultWeapon;
    private int _openedFrame;
    private const int MaxSelectCount = 2;

    private void Awake()
    {
        // ボタンを押した瞬間だけ入力を受け付ける
        const string pressOnly = "press(behavior=0)";

        _backAction = new InputAction("SynthesisBack", InputActionType.Button, "<Gamepad>/buttonEast", interactions: pressOnly);
        _synthesisAction = new InputAction("SynthesisStart", InputActionType.Button, "<Gamepad>/start", interactions: pressOnly);
        _previousEnchantPageAction = new InputAction("SynthesisPreviousPage", InputActionType.Button, "<Gamepad>/leftShoulder", interactions: pressOnly);
        _nextEnchantPageAction = new InputAction("SynthesisNextPage", InputActionType.Button, "<Gamepad>/rightShoulder", interactions: pressOnly);
        if (_enchantSelectionPanel != null) _enchantSelectionPanel.PageChanged += OnEnchantPageChanged;
        if (_resultView != null)
        {
            _resultView.ChoiceSubmitted += OnResultChoiceSubmitted;
            _resultView.Hide();
        }
        if (_screenRoot == null)
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null) _screenRoot = canvas.gameObject;
        }
        _scroll = new WeaponListScrollHelper(_printed, _scrollVisibilityMargin);
    }

    private void OnEnable()
    {
        _openedFrame = Time.frameCount;
        _backAction.Enable();
        _synthesisAction.Enable();
        _previousEnchantPageAction.Enable();
        _nextEnchantPageAction.Enable();
        if (_initialized) OpenSelection();
    }

    private void Start()
    {
        _inventory = WeaponInventory.Instance;
        _initialized = true;
        OpenSelection();
        if (_randomSynthesisOnStart) RandomSynthesisDebug();
    }

    private void OnDisable()
    {
        _backAction.Disable();
        _synthesisAction.Disable();
        _previousEnchantPageAction.Disable();
        _nextEnchantPageAction.Disable();
        if (_inventory != null) _inventory.OnInventoryChanged -= OnInventoryChanged;
        if (_focusCoroutine != null) StopCoroutine(_focusCoroutine);
        _focusCoroutine = null;
        if (_resultView != null) _resultView.Hide();
        _resultWeapon = null;
        SetSelectionInteraction(true);
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && _screenRoot != null && selected.transform.IsChildOf(_screenRoot.transform))
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void OnDestroy()
    {
        _backAction?.Dispose();
        _synthesisAction?.Dispose();
        _previousEnchantPageAction?.Dispose();
        _nextEnchantPageAction?.Dispose();
        if (_enchantSelectionPanel != null) _enchantSelectionPanel.PageChanged -= OnEnchantPageChanged;
        if (_resultView != null) _resultView.ChoiceSubmitted -= OnResultChoiceSubmitted;
    }

    /// <summary>所持武器変更の通知を登録し、武器選択から合成画面を開始する。</summary>
    private void OpenSelection()
    {
        if (_inventory == null) _inventory = WeaponInventory.Instance;
        if (_inventory == null || _printed == null || _dataPrefab == null ||
            _enchantSelectionPanel == null || _previewPlate == null)
        {
            Debug.LogError("武器合成画面の参照が設定されていません。", this);
            return;
        }
        _inventory.OnInventoryChanged -= OnInventoryChanged;
        _inventory.OnInventoryChanged += OnInventoryChanged;
        ResetSelection();
    }

    private void Update()
    {
        // Menuから画面を開いた入力が、そのまま合成や戻る操作として使われるのを防ぐ。
        if (!_initialized || _inventory == null || Time.frameCount == _openedFrame) return;
        if (_backAction.WasPerformedThisFrame()) Back();
        else if (_resultView != null && _resultView.IsOpen) return;
        else if (!_selectingEnchantments && _listOptions.ReadInput()) RefreshWeaponList();
        else if (_synthesisAction.WasPerformedThisFrame()) TrySynthesize();
        else if (_selectingEnchantments && _previousEnchantPageAction.WasPerformedThisFrame()) _enchantSelectionPanel.ChangePage(-1);
        else if (_selectingEnchantments && _nextEnchantPageAction.WasPerformedThisFrame()) _enchantSelectionPanel.ChangePage(1);
    }

    private void OnEnchantPageChanged()
    {
        if (_selectingEnchantments && isActiveAndEnabled) FocusAfterFrame(_enchantSelectionPanel.FirstSelectable);
    }

    private void LateUpdate()
    {
        if (!_initialized || _inventory == null || EventSystem.current == null || _focusCoroutine != null) return;
        var selected = EventSystem.current.currentSelectedGameObject;
        if (_resultView != null && _resultView.IsOpen)
        {
            if (selected == null && _resultView.FirstSelectable != null)
                FocusAfterFrame(_resultView.FirstSelectable);
            return;
        }
        // 背景クリックなどでフォーカスが外れても、パッドで操作を再開できる。
        if (selected == null)
        {
            var target = _selectingEnchantments ? _enchantSelectionPanel.FirstSelectable : GetWeaponSelectable(0);
            if (target != null) FocusAfterFrame(target);
            return;
        }
        if (_selectingEnchantments || !selected.transform.IsChildOf(_printed)) return;
        _scroll.EnsureVisible(selected.GetComponentInParent<InventoryWeponDataView>());
    }

    private void OnInventoryChanged()
    {
        // 合成成功通知で完成品を消さず、結果を閉じたときに一覧を更新する。
        if (_synthesizing || (_resultView != null && _resultView.IsOpen)) return;
        // 外部から武器が増減した場合も、古いインデックスや素材を使わない。
        ResetSelection();
    }

    /// <summary>素材、付呪、結果プレビューを解除し、続けて合成できる初期状態へ戻す。</summary>
    private void ResetSelection()
    {
        if (_resultView != null) _resultView.Hide();
        _resultWeapon = null;
        SetSelectionInteraction(true);
        _selectedWeapons.Clear();
        _enchantSelectionPanel.Clear();
        _previewPlate.ClearPreview();
        InitializeWeaponList();
        SetSelectionStage(false);
        _scroll.ScrollToTop();
        FocusAfterFrame(GetWeaponSelectable(0));
    }

    /// <summary>最新の所持武器を行に割り当て、余った行を隠してスクロール余白を調整する。</summary>
    private void InitializeWeaponList()
    {
        _listOptions.Rebuild(_inventory.GetAllWeapons());
        foreach (var view in _dataList)
        {
            if (view == null) continue;
            view.ResetSelection();
            view.gameObject.SetActive(false);
        }
        for (int i = 0; i < _listOptions.Count; i++)
        {
            var weapon = _listOptions.GetWeapon(i);
            var view = GetOrCreateDataView(i);
            view.SetUpData(weapon.Icon, CreateEnchantmentTexts(weapon.enchantmentSlots));
            view.OnSelectClicked -= OnWeaponClicked;
            view.OnSelectClicked += OnWeaponClicked;
            view.gameObject.SetActive(true);
        }
        InventoryListNavigation.Apply(_dataList, _listOptions.Count);
        _scroll.UpdatePadding(_dataList);
    }

    private void RefreshWeaponList()
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        var view = selected != null ? selected.GetComponentInParent<InventoryWeponDataView>() : null;
        var focusedWeapon = view != null ? _listOptions.GetWeapon(_dataList.IndexOf(view)) : null;
        InitializeWeaponList();
        RefreshSelection();
        SetSelectionStage(false);
        FocusWeapon(focusedWeapon);
    }

    /// <summary>既存の表示行を再利用し、足りない分だけプレハブから追加する。</summary>
    private InventoryWeponDataView GetOrCreateDataView(int index)
    {
        if (index < _dataList.Count && _dataList[index] != null) return _dataList[index];
        var view = Instantiate(_dataPrefab, _printed);
        while (_dataList.Count <= index) _dataList.Add(null);
        _dataList[index] = view;
        return view;
    }

    private static List<string> CreateEnchantmentTexts(EnchantmentSlot[] slots)
    {
        var texts = new List<string>();
        for (int i = 0; i < 3; i++)
            texts.Add(EnchantSelectionPanel.FormatEnchantment(slots != null && i < slots.Length ? slots[i] : null));
        return texts;
    }

    private void OnWeaponClicked(InventoryWeponDataView view)
    {
        SelectWeapon(_dataList.IndexOf(view));
    }

    /// <summary>A入力で素材を選択・解除し、2本揃ったら自動的に付呪選択へ進む。</summary>
    private void SelectWeapon(int index)
    {
        if ((_resultView != null && _resultView.IsOpen) || _selectingEnchantments) return;
        var weapon = _listOptions.GetWeapon(index);
        if (weapon == null) return;
        if (_selectedWeapons.Contains(weapon)) _selectedWeapons.Remove(weapon);
        else if (_selectedWeapons.Count < MaxSelectCount) _selectedWeapons.Add(weapon);
        RefreshSelection();
        UpdatePreview();
        UpdateEnchantPanel();
        if (_selectedWeapons.Count == MaxSelectCount)
        {
            SetSelectionStage(true);
            FocusAfterFrame(_enchantSelectionPanel.FirstSelectable);
        }
        else UpdateInstructions();
    }

    /// <summary>選択した武器2本から、小さい値同士の合算と上限処理を行った付呪候補を作成する。</summary>
    private void UpdateEnchantPanel()
    {
        var first = _selectedWeapons.Count > 0 ? _selectedWeapons[0] : null;
        var second = _selectedWeapons.Count > 1 ? _selectedWeapons[1] : null;
        _enchantSelectionPanel.SetUp(WeaponSynthesisCandidates.Create(first, second));
    }

    /// <summary>素材を選んだ順番に「素材1」「素材2」の表示を付け直す。</summary>
    private void RefreshSelection()
    {
        for (int i = 0; i < _listOptions.Count; i++)
        {
            int selectionIndex = _selectedWeapons.IndexOf(_listOptions.GetWeapon(i));
            if (selectionIndex < 0) _dataList[i].ResetSelection();
            else _dataList[i].Selection(selectionIndex + 1);
        }
    }

    /// <summary>選択した素材を表示し、最初の素材のアイコンを完成武器のアイコンに使う。</summary>
    private void UpdatePreview()
    {
        _previewPlate.ClearPreview();
        for (int i = 0; i < _selectedWeapons.Count; i++)
            _previewPlate.SetWeaponPreview(i, _selectedWeapons[i].Icon, CreateEnchantmentTexts(_selectedWeapons[i].enchantmentSlots));
        if (_selectedWeapons.Count > 0) _previewPlate.SetResultIcon(_selectedWeapons[0].Icon);
    }

    /// <summary>武器選択と付呪選択を切り替え、操作できるUIと案内文を更新する。</summary>
    private void SetSelectionStage(bool enchantments)
    {
        _selectingEnchantments = enchantments;
        _enchantSelectionPanel.SetInteraction(enchantments);
        for (int i = 0; i < _listOptions.Count; i++)
        {
            var selectable = GetWeaponSelectable(i);
            if (selectable == null) continue;
            selectable.interactable = !enchantments;
        }
        UpdateInstructions();
    }

    private void UpdateInstructions()
    {
        if (_instructionText == null) return;
        if (_selectingEnchantments)
        {
            _instructionText.text = "<color=green>A</color>=付呪の選択・解除 <color=red>B</color>=戻る <color=#808080>Start</color>=合成（0～3個）";
            if (_enchantSelectionPanel.PageCount > 1) _instructionText.text = "LB/RB=ページ切替 " + _instructionText.text;
            return;
        }
        string action = _inventory.GetAllWeapons().Count < 2 ? "合成には武器が2本必要" : _listOptions.Count == 0 ? "該当する武器なし"
            : $"<color=green>A</color>=素材選択 ({_selectedWeapons.Count}/{MaxSelectCount})";
        _instructionText.text = $"{action}　<color=red>B</color>=戻る　<size=80%>{_listOptions.GetControlsText()}</size>";
    }

    private UnityEngine.UI.Selectable GetWeaponSelectable(int index)
    {
        return index >= 0 && index < _listOptions.Count ? _dataList[index].Selectable : null;
    }

    private void FocusWeapon(WeaponInstance weapon)
    {
        FocusAfterFrame(GetWeaponSelectable(Mathf.Max(0, _listOptions.IndexOf(weapon))));
    }

    private void FocusAfterFrame(UnityEngine.UI.Selectable target)
    {
        if (_focusCoroutine != null) StopCoroutine(_focusCoroutine);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _focusCoroutine = target != null ? StartCoroutine(SelectAfterFrame(target)) : null;
    }

    private IEnumerator SelectAfterFrame(UnityEngine.UI.Selectable target)
    {
        // 同じA入力を次のパネルへ持ち越さない。
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (target != null && target.IsInteractable() && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        _focusCoroutine = null;
    }

    /// <summary>直前の付呪、直前の素材、Menuの順に戻る。付呪がなければ武器選択へ戻る。</summary>
    public void Back()
    {
        if (_resultView != null && _resultView.IsOpen)
        {
            _resultView.Cancel();
            return;
        }
        if (_selectingEnchantments)
        {
            if (_enchantSelectionPanel.UndoLastSelection()) return;
            SetSelectionStage(false);
            FocusWeapon(_selectedWeapons.Count > 0 ? _selectedWeapons[_selectedWeapons.Count - 1] : null);
            return;
        }
        if (_selectedWeapons.Count > 0)
        {
            var last = _selectedWeapons[_selectedWeapons.Count - 1];
            _selectedWeapons.RemoveAt(_selectedWeapons.Count - 1);
            RefreshSelection();
            UpdatePreview();
            UpdateEnchantPanel();
            UpdateInstructions();
            FocusWeapon(last);
            return;
        }
        var menu = FindFirstObjectByType<MeneManager>();
        if (menu != null && _screenRoot != null)
        {
            _screenRoot.SetActive(false);
            menu.ShowHome();
        }
    }

    /// <summary>先に選んだ武器の種類と選択した0～3個の付呪で完成品を作り、素材2本と入れ替える。</summary>
    public bool TrySynthesize()
    {
        if (_synthesizing || (_resultView != null && _resultView.IsOpen) ||
            !_selectingEnchantments || _selectedWeapons.Count != MaxSelectCount) return false;
        var first = _selectedWeapons[0];
        var second = _selectedWeapons[1];
        var weapons = _inventory.GetAllWeapons();
        if (!weapons.Contains(first) || !weapons.Contains(second) || first.weaponTemplate == null) return false;
        var result = new WeaponInstance(first.weaponTemplate, _inventory.defaultEnchantmentDB);
        result.SetEnchantments(_enchantSelectionPanel.GetSelectedEnchantments().ToArray());
        // 保存・素材を装備していた場合の完成品への装備補正は既存処理に任せる。
        _synthesizing = true;
        bool succeeded;
        try { succeeded = _inventory.TryReplaceWeapons(first, second, result); }
        finally { _synthesizing = false; }
        if (!succeeded) return false;
        if (_resultView == null)
        {
            ResetSelection();
            return true;
        }
        _resultWeapon = result;
        if (_focusCoroutine != null) StopCoroutine(_focusCoroutine);
        _focusCoroutine = null;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        _enchantSelectionPanel.SetInteraction(false);
        SetSelectionInteraction(false);
        _resultView.Show(result);
        return true;
    }

    private void SetSelectionInteraction(bool enabled)
    {
        if (_selectionGroup == null) return;
        _selectionGroup.interactable = enabled;
        _selectionGroup.blocksRaycasts = enabled;
    }

    private void OnResultChoiceSubmitted(bool equip)
    {
        if (_resultWeapon == null || !_resultView.IsReady) return;
        if (equip && !_inventory.TryEquipWeapon(_resultWeapon))
        {
            Debug.LogError("完成武器を装備できませんでした。", this);
            return;
        }
        // キャンセルでも合成は確定済み。装備状態はそのまま保持する。
        _openedFrame = Time.frameCount;
        ResetSelection();
    }

    /// <summary>動作確認用に素材2本と最大3個の付呪をランダム選択する。合成の確定は行わない。</summary>
    [ContextMenu("Random Synthesis Debug")]
    public void RandomSynthesisDebug()
    {
        if (_inventory == null || _listOptions.Count < 2) return;
        ResetSelection();
        var indexes = Enumerable.Range(0, _listOptions.Count).OrderBy(_ => Random.value).Take(2).ToArray();
        SelectWeapon(indexes[0]);
        SelectWeapon(indexes[1]);
        var selectedIndexes = new List<int>();
        int count = _enchantSelectionPanel.CandidateCount;
        while (selectedIndexes.Count < Mathf.Min(3, count))
        {
            int index = Random.Range(0, count);
            if (!selectedIndexes.Contains(index)) selectedIndexes.Add(index);
        }
        _enchantSelectionPanel.SetSelectedEnchantmentsForDebug(selectedIndexes);
    }
}

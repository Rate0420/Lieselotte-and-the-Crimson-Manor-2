using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class MeneManager : MonoBehaviour
{
    [SerializeField] private GameObject startPanel;     // 初期パネル
    [SerializeField] private GameObject stagePanel;     // ステージセレクトパネル(リーゼロッテ用)
    [SerializeField] private GameObject vermilionStagePanel;   // ステージセレクトパネル(ヴェルミリオン用)
    [SerializeField] private GameObject weponPanel;     // 武器変更パネル
    [SerializeField] private GameObject synthesisPanel; // 合成用パネル
    [SerializeField] private GameObject supportsPanel;   // サポートキャラクター変更パネル

    [SerializeField] private GameObject homeFirstButton;        // 初期パネルの初期ボタン
    [SerializeField] private GameObject stageSelectFirstButton; // ステージセレクトの初期ボタン(リーゼロッテ用)
    [SerializeField] private GameObject vermilionStageSelectFirstButton; // ステージセレクトの初期ボタン(ヴェルミリオン用)

    [SerializeField] private GameObject fadeObd;    // フェード用オブジェクト

    [SerializeField] private WeaponInventory inventory;
    [SerializeField] private SoundPush soundPush;
    [SerializeField] private CursorSE cursorSE;

    [SerializeField] private Sprite spriteStage5;
    [SerializeField] private Image imageStage5;
    [SerializeField] private Sprite spriteStage5Vermilion;   // ヴェルミリオン用。未設定ならspriteStage5を使う
    [SerializeField] private Image imageStage5Vermilion;

    public bool _panelFlg;
    private bool _stageFlg;
    private GameObject _homeReturnButton;
    private Coroutine _pendingPanelFocus;
    private GameObject _openedStagePanel;         // 今開いているステージセレクトパネル
    private GameObject _openedStageFirstButton;   // そのパネルの初期ボタン

    public bool vermilionFlg;

    // 選んでいるキャラ用のステージセレクトパネルと、その初期ボタン。
    // ヴェルミリオン用のパネルが未設定なら、リーゼロッテ用を使う(パネルと初期ボタンは必ずセットで選ぶ)。
    private bool UseVermilionStage => vermilionFlg && vermilionStagePanel != null;
    private GameObject CurrentStagePanel => UseVermilionStage ? vermilionStagePanel : stagePanel;
    private GameObject CurrentStageFirstButton => UseVermilionStage ? vermilionStageSelectFirstButton : stageSelectFirstButton;

    public void Awake()
    {

    }

    public void Start()
    {
        inventory = WeaponInventory.Instance;
        inventory.LoadInventory();
        SoundManager.Instance.PlayBGM("SelectBGM");
        fadeObd.SetActive(true);
        _panelFlg = true;
        ShowHome();
        ChangeStageImage();
    }

    /// <summary>
    /// 初期設定パネルの表示
    /// </summary>
    public void ShowHome()
    {
        ClearPanelFocus();
        if (weponPanel != null) weponPanel.SetActive(false);
        if (synthesisPanel != null) synthesisPanel.SetActive(false);
        startPanel.SetActive(true);
        HideStagePanels();
        _panelFlg = true;
        _stageFlg = false;
        soundPush.CancelPush();
        //cursorSE.IgnoreNextSelection();
        _pendingPanelFocus = StartCoroutine(SelectAfterPanelSwitch(GetHomeFocus()));
    }

    /// <summary>ステージ選択を閉じて、開始メニューのカーソルを復元する。</summary>
    public bool TryReturnFromStageSelect()
    {
        if (!_stageFlg || _openedStagePanel == null || !_openedStagePanel.activeInHierarchy ||
            (FadeSceneChanger.Instance != null && FadeSceneChanger.Instance.isFading)) return false;

        ShowHome();
        return true;
    }

    /// <summary>
    /// ステージ選択パネル表示
    /// </summary>
    public void ShowStageSelect()
    {
        RememberHomeFocus();
        ClearPanelFocus();
        startPanel.SetActive(false);
        // 選んでいるキャラ(vermilionFlg)用のステージセレクトだけを開く
        HideStagePanels();
        _openedStagePanel = CurrentStagePanel;
        _openedStageFirstButton = CurrentStageFirstButton;
        _openedStagePanel.SetActive(true);
        _panelFlg = false;
        _stageFlg = true;
        soundPush.DecisionPush();
        //cursorSE.IgnoreNextSelection();
        _pendingPanelFocus = StartCoroutine(SelectAfterPanelSwitch(_openedStageFirstButton));
    }

    /// <summary>
    /// 武器変更パネル表示
    /// </summary>
    public void ShowWepon()
    {
        RememberHomeFocus();
        ClearPanelFocus();
        _stageFlg = false;
        if (synthesisPanel != null) synthesisPanel.SetActive(false);
        startPanel.SetActive(false);
        weponPanel.SetActive(true);
        _panelFlg = false;
        //cursorSE.IgnoreNextSelection();
        soundPush.DecisionPush();
    }

    /// <summary>
    /// 装備合成用パネル表示
    /// </summary>
    public void ShowSynthesis()
    {
        RememberHomeFocus();
        ClearPanelFocus();
        if (weponPanel != null) weponPanel.SetActive(false);
        _stageFlg = false;
        startPanel.SetActive(false);
        synthesisPanel.SetActive(true);
        _panelFlg = false;
        //soundPush.DecisionPush();
    }

    /// <summary>
    /// サポートキャラクター変更パネル表示
    /// </summary>
    public void ShowSupports()
    {
        RememberHomeFocus();
        ClearPanelFocus();
        _stageFlg = false;
        startPanel.SetActive(false);
        supportsPanel.SetActive(true);
        _panelFlg = false;
    }

    // 緊急
    public void OnLT(InputAction.CallbackContext context)
    {
        if (_panelFlg)
        {
            if (!context.performed) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(homeFirstButton);
        }
        else if (_stageFlg)
        {
            if (!context.performed) return;
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(_openedStageFirstButton != null ? _openedStageFirstButton : stageSelectFirstButton);
        }
    }

    // タイトルに戻る
    public void TitleChenge()
    {
        soundPush.DecisionPush();
        FadeSceneChanger.ChangeScene("TitleScene");
    }

    private void ChangeStageImage()
    {
        if (HigeScoreLoad.instans._isStage5Flg == true)
        {
            imageStage5.sprite = spriteStage5;
            if (imageStage5Vermilion != null)
                imageStage5Vermilion.sprite = spriteStage5Vermilion != null ? spriteStage5Vermilion : spriteStage5;
        }
    }

    // ステージセレクトパネル(両キャラ分)を閉じる
    private void HideStagePanels()
    {
        stagePanel.SetActive(false);
        if (vermilionStagePanel != null) vermilionStagePanel.SetActive(false);
        _openedStagePanel = null;
        _openedStageFirstButton = null;
    }

    private void RememberHomeFocus()
    {
        if (!startPanel.activeInHierarchy) return;

        var events = EventSystem.current;
        var selected = events != null ? events.currentSelectedGameObject : null;
        _homeReturnButton = IsAvailableHomeButton(selected) ? selected : null;
    }

    private GameObject GetHomeFocus()
    {
        return IsAvailableHomeButton(_homeReturnButton) ? _homeReturnButton : homeFirstButton;
    }

    private bool IsAvailableHomeButton(GameObject target)
    {
        return target != null && target.activeInHierarchy && target.transform.IsChildOf(startPanel.transform) &&
            target.TryGetComponent<UnityEngine.UI.Button>(out var button) && button.isActiveAndEnabled && button.IsInteractable();
    }

    private void ClearPanelFocus()
    {
        if (_pendingPanelFocus != null)
        {
            StopCoroutine(_pendingPanelFocus);
            _pendingPanelFocus = null;
        }

        // パネルを隠す前に選択を解除し、ボタンの選択色を元に戻す。
        var events = EventSystem.current;
        if (events != null) events.SetSelectedGameObject(null);
    }

    private IEnumerator SelectAfterPanelSwitch(GameObject target)
    {
        yield return new WaitForEndOfFrame();

        _pendingPanelFocus = null;
        var events = EventSystem.current;
        if (events != null && target != null && target.activeInHierarchy)
            events.SetSelectedGameObject(target);
    }
}

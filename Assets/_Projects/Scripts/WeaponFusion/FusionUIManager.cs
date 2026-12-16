using System.Collections.Generic;
using UnityEngine;

public class FusionUIManager : MonoBehaviour
{
    public FusionUIState state;

    public GameObject weaponSelectPanel;
    public GameObject enchantDraftPanel;
    public GameObject enchantResultPanel;
    public GameObject panel;   // ステージ選択、装備等の選択肢


    public int weaponIndexA = -1;   // 武器画像取得のためpublicにしておく
    int weaponIndexB = -1;
    public int createdWeaponIndex = -1;

    [SerializeField] private MeneManager menuManager;

    [SerializeField] private WeaponInventory inventory;

    public void ChangeState(FusionUIState newState)
    {
        state = newState;

        weaponSelectPanel.SetActive(state == FusionUIState.WeaponSelect);
        enchantDraftPanel.SetActive(state == FusionUIState.EnchantDraft);
        enchantResultPanel.SetActive(state == FusionUIState.EnchantResultPanel);
    }

    public enum FusionUIState
    {
        WeaponSelect,       // 武器2本選ぶ
        EnchantDraft,       // 付呪3つ選ぶ
        EnchantResultPanel, // 合成結果表示
    }

    public void CloseUI()
    {
        ChangeState(FusionUIState.WeaponSelect);
        gameObject.SetActive(false);
        panel.SetActive(true);
        menuManager._panelFlg = true;
    }

    private void OnEnable()
    {
        ChangeState(FusionUIState.WeaponSelect);
    }

    public void OpenEnchantDraft(int indexA, int indexB)
    {
        weaponIndexA = indexA;
        weaponIndexB = indexB;

        var candidates = WeaponFusion.GenerateCandidates(WeaponInventory.Instance.GetWeapon(weaponIndexA),
                                                        WeaponInventory.Instance.GetWeapon(weaponIndexB));

        enchantDraftPanel.GetComponent<EnchantDraftPanel>().SetCandidates(candidates);
        ChangeState(FusionUIState.EnchantDraft);
    }

    public void OnDraftStart()
    {
        if (state != FusionUIState.EnchantDraft)
            return;

        var draftPanel = enchantDraftPanel.GetComponent<EnchantDraftPanel>();

        //if (!draftPanel.IsSelectionComplete)
        //     return;

        // 選択付呪取得
        var selectedEnchants = draftPanel.GetSelectedEnchantments();

        // 元武器取得
        var weaponA = WeaponInventory.Instance.GetWeapon(weaponIndexA);
        var weaponB = WeaponInventory.Instance.GetWeapon(weaponIndexB);

        // 新武器生成
        var newWeapon = WeaponFusion.CreateResultWeapon(
            weaponA,
            selectedEnchants,
            WeaponInventory.Instance.defaultEnchantmentDB
        );

        // 素材2本を完成品1本へ入れ替える。
        // 装備番号のずれ直し(素材を装備していたキャラは、完成品が同じキャラ用なら完成品を装備)、
        // 装備できる武器がなくなったキャラへの初期武器の追加、保存、UIへの通知まで、WeaponInventory側でまとめて行う。
        if (!WeaponInventory.Instance.TryReplaceWeapons(weaponA, weaponB, newWeapon))
        {
            Debug.LogError("武器の合成に失敗しました");
            return;
        }

        // 生成武器のインデックス保存(完成品のあとに初期武器が追加されることがあるので、末尾とは限らない)
        createdWeaponIndex = FindWeaponIndex(newWeapon);

        // 結果表示パネルへ
        ChangeState(FusionUIState.EnchantResultPanel);
    }

    // 完成品の所持一覧での位置(見つからなければ-1)
    int FindWeaponIndex(WeaponInstance weapon)
    {
        var weapons = WeaponInventory.Instance.GetAllWeapons();
        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i] == weapon) return i;
        }
        return -1;
    }


}

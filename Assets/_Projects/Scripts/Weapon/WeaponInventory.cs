using System;
using System.Collections.Generic;
using UnityEngine;

public class WeaponInventory : MonoBehaviour
{
    [SerializeField]
    private List<WeaponInstance> weapons = new List<WeaponInstance>();

    // メニューのカメラ用のみのフラグ
    public bool V_Flg = false;

    // 初期装備の武器データ関連
    public WeaponTemplate sword_ShieldTemplate;
    public WeaponTemplate greatswordTemplate;
    public WeaponTemplate rapierTemplate;
    public WeaponTemplate vermilion;
    public WeaponTemplate vermilionBerserker;
    public WeaponTemplate vermilionFighter;

    // 付呪データベース（初期付呪用）
    [SerializeField] public Enchantment defaultEnchantmentDB;

    public event Action OnInventoryChanged;
    public event Action OnEquipmentChanged;

    public static WeaponInventory Instance { get; private set; }

    public WeaponInstance testinstance;

    // 装備中の武器の位置(所持一覧の番号)。キャラごとに1つずつ持つ。
    // どの武器がどのキャラ用かは WeaponInstance.IsLiselotte() で決まる。
    public int liselotteEquipmentIndex = 0;
    public int vermilionEquipmentIndex = 0;

    [Obsolete("キャラごとの装備番号に変わりました。GetEquipmentIndex(bool) / GetEquippedWeapon(bool) を使ってください(この値はリーゼロッテの装備番号です)")]
    public int equipmentIndex
    {
        get { return liselotteEquipmentIndex; }
        set { liselotteEquipmentIndex = value; }
    }

    public bool testFlag = false;

    protected virtual string SavePath => Application.persistentDataPath + "/inventory.json";

    /// <summary>
    /// シーンを跨いでもインベントリの中身を扱えるようにする
    /// </summary>
    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (weapons.Count == 0 && sword_ShieldTemplate != null)
        {
            ////初期装備の武器を複数生成してリストに追加する（テスト用）
            //for (int i = 0; i < 25; i++)
            //{
            //    var instance = new WeaponInstance(
            //        sword_ShieldTemplate,
            //        defaultEnchantmentDB
            //    );

            //    // ランダム付呪を付与
            //    var slots = CreateRandomEnchantments();
            //    instance.SetEnchantments(slots);

            //    AddWeapon(instance);
            //}
        }

        LoadInventory();
        if (weapons.Count == 0)
        {
            var instance = new WeaponInstance(
                sword_ShieldTemplate,
                defaultEnchantmentDB
            );
            AddWeapon(instance);

            var instance2 = new WeaponInstance(
                vermilion,
                defaultEnchantmentDB
            );
            AddWeapon(instance2);
        }
        EnsureEquipmentValid();   // 各キャラの装備番号を有効にそろえる
        SaveInventory();

        if (testFlag)
        {
            var instance = new WeaponInstance(
                vermilion,
                defaultEnchantmentDB
            );
        }

    }

    public void startAddWeapon()
    {
        var instance = new WeaponInstance(
        sword_ShieldTemplate,
        defaultEnchantmentDB
        );
        AddWeapon(instance);
    }

    /// <summary>
    /// リストへ武器の情報を追加する
    /// </summary>
    /// <param name="instance"></param>
    public bool AddWeapon(WeaponInstance instance)
    {
        if (instance == null) return false;

        weapons.Add(instance);
        try
        {
            SaveInventory();
        }
        catch
        {
            weapons.RemoveAt(weapons.Count - 1);
            throw;
        }
        OnInventoryChanged?.Invoke();
        Debug.Log(instance.weaponTemplate.displayName + "を追加しました");
        return true;
    }

    /// <summary>
    /// リストの武器の情報を削除する。
    /// 装備番号は削除でずれるため、装備中の武器そのものを覚えておいて番号を引き直す。
    /// 装備中の武器を削除した場合は、そのキャラが装備できる別の武器(なければ付呪なしの初期武器)を装備させる。
    /// </summary>
    public bool RemoveWeapon(int weaponIndex)
    {
        if (weaponIndex < 0 || weaponIndex >= weapons.Count)
            return false;

        var equippedLiselotte = GetEquippedWeapon(false);
        var equippedVermilion = GetEquippedWeapon(true);
        weapons.RemoveAt(weaponIndex);
        // 削除した武器を装備していた場合は見つからず-1になり、EnsureEquipmentValidで選び直される
        liselotteEquipmentIndex = equippedLiselotte != null ? weapons.IndexOf(equippedLiselotte) : -1;
        vermilionEquipmentIndex = equippedVermilion != null ? weapons.IndexOf(equippedVermilion) : -1;
        EnsureEquipmentValid();
        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 所持している武器だけを装備し、保存成功後に装備変更を通知する。同じ武器の再装備では解除しない。
    /// リーゼロッテとヴェルミリオンのどちらの装備になるかは、武器の種類(IsLiselotte)で決まる。
    /// </summary>
    public bool TryEquipWeapon(WeaponInstance weapon)
    {
        int index = weapon != null ? weapons.IndexOf(weapon) : -1;
        if (index < 0) return false;
        bool isVermilion = !weapon.IsLiselotte();
        int previous = GetEquipmentIndex(isVermilion);
        if (index == previous) return true;
        // 保存できなかった場合は元の装備へ戻せるよう、変更前の位置を保持する。
        SetEquipmentIndex(isVermilion, index);
        try
        {
            SaveInventory();
        }
        catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
        {
            SetEquipmentIndex(isVermilion, previous);
            Debug.LogError($"装備状態の保存に失敗しました: {exception.Message}", this);
            return false;
        }
        OnEquipmentChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 合成素材2本を完成品1本へ入れ替え、保存後に一度だけUIへ通知する。
    /// 装備番号は入れ替えでずれるため、装備中の武器そのものを覚えておいて、入れ替え後に番号を引き直す。
    /// 素材を装備していたキャラには、完成品が同じキャラ用なら完成品を装備させる。
    /// それで装備できる武器がなくなったキャラには、ほかの武器か、付呪なしの初期武器を装備させる。
    /// </summary>
    public bool TryReplaceWeapons(WeaponInstance first, WeaponInstance second, WeaponInstance result)
    {
        if (first == null || second == null || first == second || result == null ||
            result.weaponTemplate == null || weapons.Contains(result)) return false;
        int firstIndex = weapons.IndexOf(first);
        int secondIndex = weapons.IndexOf(second);
        if (firstIndex < 0 || secondIndex < 0) return false;

        // 合成の保存に失敗した場合に、消費した素材と元の装備状態を復元するための控え。
        var previousWeapons = new List<WeaponInstance>(weapons);
        int previousLiselotteIndex = liselotteEquipmentIndex;
        int previousVermilionIndex = vermilionEquipmentIndex;
        var equippedLiselotte = GetEquippedWeapon(false);
        var equippedVermilion = GetEquippedWeapon(true);

        weapons.RemoveAt(Mathf.Max(firstIndex, secondIndex));
        weapons.RemoveAt(Mathf.Min(firstIndex, secondIndex));
        weapons.Add(result);

        // 装備番号を引き直す。-1になったキャラは、次のEnsureEquipmentValidで装備できる武器に直される。
        liselotteEquipmentIndex = FindEquipmentAfterReplace(equippedLiselotte, false, first, second, result);
        vermilionEquipmentIndex = FindEquipmentAfterReplace(equippedVermilion, true, first, second, result);
        EnsureEquipmentValid();
        try
        {
            SaveInventory();
        }
        catch (Exception exception) when (exception is System.IO.IOException ||
                                          exception is UnauthorizedAccessException)
        {
            weapons.Clear();
            weapons.AddRange(previousWeapons);
            liselotteEquipmentIndex = previousLiselotteIndex;
            vermilionEquipmentIndex = previousVermilionIndex;
            Debug.LogError($"武器合成の保存に失敗しました: {exception.Message}", this);
            return false;
        }
        OnInventoryChanged?.Invoke();
        return true;
    }

    // 合成後の、そのキャラの装備番号。
    // 素材ではない武器を装備していたなら、その武器の番号を引き直す。
    // 素材を装備していた(または装備がなかった)場合は、完成品が同じキャラ用なら完成品、そうでなければ-1(あとで選び直す)。
    private int FindEquipmentAfterReplace(WeaponInstance equipped, bool isVermilion,
        WeaponInstance first, WeaponInstance second, WeaponInstance result)
    {
        if (equipped != null && equipped != first && equipped != second) return weapons.IndexOf(equipped);
        return result.IsLiselotte() != isVermilion ? weapons.IndexOf(result) : -1;
    }


    /// <summary>
    /// indexから参照して中にある武器の情報を取得する
    /// </summary>
    /// <param name="weaponIndex"></param>
    /// <returns></returns>
    public WeaponInstance GetWeapon(int weaponIndex)
    {
        if (weaponIndex < 0 || weaponIndex >= weapons.Count) return null;
        return weapons[weaponIndex];
    }


    /// <summary>
    /// リストそのものを取得する関数
    /// UI側が一覧表示に使う
    /// </summary>
    /// <returns></returns>
    public IReadOnlyList<WeaponInstance> GetAllWeapons()
    {
        return weapons;
    }

    /// <summary>
    /// そのキャラの装備番号(所持一覧の番号)。isVermilion が false ならリーゼロッテ、true ならヴェルミリオン。
    /// </summary>
    public int GetEquipmentIndex(bool isVermilion)
    {
        return isVermilion ? vermilionEquipmentIndex : liselotteEquipmentIndex;
    }

    /// <summary>
    /// そのキャラが装備している武器
    /// </summary>
    public WeaponInstance GetEquippedWeapon(bool isVermilion)
    {
        return GetWeapon(GetEquipmentIndex(isVermilion));
    }

    private void SetEquipmentIndex(bool isVermilion, int index)
    {
        if (isVermilion) vermilionEquipmentIndex = index;
        else liselotteEquipmentIndex = index;
    }

    // その位置の武器を、そのキャラが装備できるか(位置が範囲内で、武器のキャラが合っている)
    private bool CanEquip(int index, bool isVermilion)
    {
        var weapon = GetWeapon(index);
        return weapon != null && weapon.IsLiselotte() != isVermilion;
    }

    /// <summary>
    /// 各キャラの装備番号を、有効な状態にそろえる。
    /// ・範囲外、またはそのキャラが装備できない武器を指している場合は、そのキャラが装備できる最初の武器にする
    /// ・そのキャラが装備できる武器が1本もなければ、付呪なしの初期武器を追加する
    /// 保存とUIへの通知は呼び出し側で行う。
    /// </summary>
    private void EnsureEquipmentValid()
    {
        for (int c = 0; c < 2; c++)
        {
            bool isVermilion = (c == 1);
            if (CanEquip(GetEquipmentIndex(isVermilion), isVermilion)) continue;

            int found = -1;
            for (int i = 0; i < weapons.Count; i++)
            {
                if (CanEquip(i, isVermilion))
                {
                    found = i;
                    break;
                }
            }

            if (found < 0)
            {
                var template = isVermilion ? vermilion : sword_ShieldTemplate;
                if (template == null) continue;
                weapons.Add(new WeaponInstance(template, defaultEnchantmentDB));
                found = weapons.Count - 1;
            }
            SetEquipmentIndex(isVermilion, found);
        }
    }

    // テスト用：ランダム付呪を生成する関数群
    EnchantmentSlot CreateRandomEnchantment()
    {
        // Enum からランダムに1つ選ぶ
        var values = Enum.GetValues(typeof(EnchantmentDataBase.EnchantmentName));
        var name = (EnchantmentDataBase.EnchantmentName)
            values.GetValue(UnityEngine.Random.Range(0, values.Length));

        // Lv1〜Lv10 → enchantLevel 1〜10
        int level = UnityEngine.Random.Range(1, 11);

        return new EnchantmentSlot(name, level);
    }

    // ランダムな付呪枠を1〜3個生成する関数
    EnchantmentSlot[] CreateRandomEnchantments()
    {
        int slotCount = UnityEngine.Random.Range(1, 4); // 1〜3枠

        EnchantmentSlot[] slots = new EnchantmentSlot[slotCount];

        for (int i = 0; i < slotCount; i++)
        {
            slots[i] = CreateRandomEnchantment();
        }

        return slots;
    }

    /// <summary>
    /// セーブ
    /// </summary>
    public void SaveInventory()
    {
        InventorySaveData save = new();
        // 所持一覧と一緒に、キャラごとの装備位置を保存し、再起動後も同じ武器を装備できるようにする。
        int lastIndex = Mathf.Max(0, weapons.Count - 1);
        save.lieselotteEquipmentIndex = Mathf.Clamp(liselotteEquipmentIndex, 0, lastIndex);
        save.vermilionEquipmentIndex = Mathf.Clamp(vermilionEquipmentIndex, 0, lastIndex);
        // 旧バージョンのセーブ形式との互換用(リーゼロッテの装備位置)
        save.equipmentIndex = save.lieselotteEquipmentIndex;

        foreach (var weapon in weapons)
        {
            WeaponSaveData w = new();
            w.weaponName = weapon.weaponTemplate.weaponName;

            foreach (var e in weapon.enchantmentSlots)
            {
                w.enchantments.Add(new EnchantmentSaveData
                {
                    enchantName = e.enchantName,
                    enchantLevel = e.enchantLevel
                });
            }

            save.weapons.Add(w);
            //Debug.Log("セーブ");
        }

        string json = JsonUtility.ToJson(save, true);
        string path = SavePath;
        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            System.IO.File.WriteAllText(temporaryPath, json);
            if (System.IO.File.Exists(path)) System.IO.File.Replace(temporaryPath, path, null);
            else System.IO.File.Move(temporaryPath, path);
        }
        finally
        {
            if (System.IO.File.Exists(temporaryPath)) System.IO.File.Delete(temporaryPath);
        }
    }

    /// <summary>
    /// ロード
    /// </summary>
    public void LoadInventory()
    {
        if (!System.IO.File.Exists(SavePath)) return;

        string json = System.IO.File.ReadAllText(SavePath);
        InventorySaveData save = JsonUtility.FromJson<InventorySaveData>(json);

        weapons.Clear();

        foreach (var w in save.weapons)
        {
            WeaponTemplate template = GetTemplateByID(w.weaponName);
            if (template == null) continue;

            var instance = new WeaponInstance(template, defaultEnchantmentDB);

            var slots = new List<EnchantmentSlot>();
            foreach (var e in w.enchantments)
            {
                slots.Add(EnchantmentSlot.CreateWithExtendedLevel(e.enchantName, e.enchantLevel));
            }

            instance.SetEnchantments(slots.ToArray());
            weapons.Add(instance);
        }
        // キャラごとの装備番号を読み込む。
        // 新しい項目のない旧セーブ(装備番号が1つだけ)は、その番号の武器を、その武器のキャラの装備として引き継ぐ。
        int loadedLiselotte = save.lieselotteEquipmentIndex;
        int loadedVermilion = save.vermilionEquipmentIndex;
        if (loadedLiselotte < 0 && loadedVermilion < 0)
        {
            var oldEquipped = GetWeapon(save.equipmentIndex);
            if (oldEquipped != null && oldEquipped.IsLiselotte()) loadedLiselotte = save.equipmentIndex;
            else if (oldEquipped != null) loadedVermilion = save.equipmentIndex;
        }
        liselotteEquipmentIndex = loadedLiselotte;
        vermilionEquipmentIndex = loadedVermilion;
        // 範囲外・未設定・そのキャラに合わない武器を指していれば、装備できる武器に直す(なければ初期武器を追加する)
        EnsureEquipmentValid();
        Debug.Log("ロード");
    }

    /// <summary>セーブから復元できる武器テンプレートを登録順に返す。</summary>
    public IEnumerable<WeaponTemplate> GetRegisteredWeaponTemplates()
    {
        if (sword_ShieldTemplate != null) yield return sword_ShieldTemplate;
        if (greatswordTemplate != null) yield return greatswordTemplate;
        if (rapierTemplate != null) yield return rapierTemplate;
        if (vermilion != null) yield return vermilion;
        if (vermilionBerserker != null) yield return vermilionBerserker;
        if (vermilionFighter != null) yield return vermilionFighter;
    }

    internal WeaponTemplate GetTemplateByID(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var template in GetRegisteredWeaponTemplates())
            if (template.weaponName == id) return template;
        return null;
    }

    /// <summary>
    /// 武器の削除
    /// </summary>
    public void ClearAllWeapons()
    {
        weapons.Clear();
        liselotteEquipmentIndex = 0;
        vermilionEquipmentIndex = 0;
        SaveInventory();
        OnInventoryChanged?.Invoke();
    }
}
